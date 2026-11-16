using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Connection;

/// <summary>What a saved connection's command gets in its environment, where a head can run one (the desktop).</summary>
public interface ICommandEnvironment
{
    /// <summary>The variables for <paramref name="connection"/>'s command, or null for none.</summary>
    IReadOnlyDictionary<string, string?>? For(string connection);
}

/// <summary>
/// ssh's questions reach the person through the app (ADR-0016). Each connection's ssh runs with
/// <c>SSH_ASKPASS</c> set to this very executable and <c>SSH_ASKPASS_REQUIRE=force</c>, so every
/// question (a new host key, a password, a key's passphrase) runs it with the question as its argument.
/// That run (<see cref="RunHelper"/>) hands the question over a pipe only this user can open, named in
/// its environment with the connection's token, and prints the answer for ssh. The running app shows
/// the question (<see cref="SshQuestions"/>) and answers. Nothing is kept or logged but the kind of question.
/// </summary>
public sealed class SshAskpass : ICommandEnvironment, IAsyncDisposable
{
    /// <summary>The pipe's name, in the helper's environment.</summary>
    public const string PipeVariable = "PEGUWIRE_ASKPASS";

    /// <summary>Which connection asks, in the helper's environment: a random token per connection.</summary>
    public const string TokenVariable = "PEGUWIRE_ASKPASS_TOKEN";

    const int MaxText = 64 * 1024;

    readonly SshQuestions _questions;
    readonly ILogger _logger;
    readonly string? _helper;
    readonly string _pipe = "peguwire-askpass-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
    readonly Dictionary<string, string> _tokens = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> _connections = new(StringComparer.Ordinal);
    readonly CancellationTokenSource _stop = new();
    readonly object _gate = new();
    Task? _listening;
    int _disposed;

    /// <summary>Answers through <paramref name="questions"/>; the helper is this process's own executable.</summary>
    public SshAskpass(SshQuestions questions, ILogger<SshAskpass> logger)
        : this(questions, logger, Environment.ProcessPath) { }

    internal SshAskpass(SshQuestions questions, ILogger? logger, string? helper)
    {
        _questions = questions;
        _logger = logger ?? NullLogger.Instance;
        _helper = helper;
    }

    /// <summary>The pipe this app listens on (tests).</summary>
    internal string PipeName => _pipe;

    /// <summary>Starts listening on first use: an app with no saved connection opens no pipe.</summary>
    public IReadOnlyDictionary<string, string?>? For(string connection)
    {
        if (_helper is null)
            return null;
        string token;
        lock (_gate)
        {
            if (!_tokens.TryGetValue(connection, out token!))
            {
                token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
                _tokens[connection] = token;
                _connections[token] = connection;
            }

            _listening ??= Task.Run(ListenAsync);
        }

        return new Dictionary<string, string?>
        {
            ["SSH_ASKPASS"] = _helper,
            // Every question goes through the helper, even when a terminal is attached (a window started
            // from one): the app has no way to type into that terminal.
            ["SSH_ASKPASS_REQUIRE"] = "force",
            [PipeVariable] = _pipe,
            [TokenVariable] = token,
        };
    }

    async Task ListenAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            var server = new NamedPipeServerStream(_pipe, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await server.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
            {
                await server.DisposeAsync().ConfigureAwait(false);
                return;
            }
            catch (IOException e)
            {
                _logger.LogWarning("The ssh question pipe failed: {Error}", e.Message);
                await server.DisposeAsync().ConfigureAwait(false);
                continue;
            }

            _ = Task.Run(() => AnswerAsync(server));
        }
    }

    async Task AnswerAsync(NamedPipeServerStream pipe)
    {
        await using var owned = pipe;
        using var gone = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        try
        {
            var token = await ReadTextAsync(pipe, gone.Token).ConfigureAwait(false);
            var prompt = await ReadTextAsync(pipe, gone.Token).ConfigureAwait(false);
            string? connection;
            lock (_gate)
                _connections.TryGetValue(token, out connection);
            if (connection is null)
            {
                _logger.LogWarning("An ssh question came with no known connection; declined");
                await WriteAnswerAsync(pipe, null, gone.Token).ConfigureAwait(false);
                return;
            }

            // The helper sends nothing more: a read that ends means ssh (and the helper) went away, and the
            // dialog closes with it.
            _ = WatchAsync(pipe, gone);
            var question = new SshQuestion(connection, prompt);
            _logger.LogInformation("ssh asks for {Connection}: {Kind}", connection, question.Kind);
            var answer = await _questions.AskAsync(question, gone.Token).ConfigureAwait(false);
            _logger.LogInformation("ssh's question for {Connection}: {Outcome}", connection,
                gone.IsCancellationRequested ? "ssh went away" : answer is null ? "declined" : "answered");
            if (!gone.IsCancellationRequested)
                await WriteAnswerAsync(pipe, answer, gone.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException or InvalidDataException)
        {
        }
    }

    static async Task WatchAsync(Stream pipe, CancellationTokenSource gone)
    {
        try
        {
            var one = new byte[1];
            await pipe.ReadAsync(one, gone.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }

        try
        {
            gone.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>True in a run ssh started as its askpass: the app then only asks and exits.</summary>
    public static bool IsHelperRun => Environment.GetEnvironmentVariable(PipeVariable) is { Length: > 0 };

    /// <summary>
    /// The helper's whole run: asks the app <paramref name="args"/> (ssh's question), prints the answer
    /// and a newline on stdout for ssh, and exits 0; exits 1 when declined or when the app cannot be
    /// reached, which ssh takes as no answer.
    /// </summary>
    public static int RunHelper(string[] args)
    {
        var pipe = Environment.GetEnvironmentVariable(PipeVariable) ?? "";
        var token = Environment.GetEnvironmentVariable(TokenVariable) ?? "";
        // ssh can end while the question is open (the attempt timed out, the app closed it): killing ssh
        // does not end this run, so it watches ssh and gives up with it, which closes the dialog.
        using var stop = new CancellationTokenSource();
        _ = ParentProcess.WhenGoneAsync(stop.Token).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully)
            {
                try { stop.Cancel(); } catch (ObjectDisposedException) { }
            }
        }, TaskScheduler.Default);
        string? answer;
        try
        {
            answer = RequestAsync(pipe, token, string.Join(' ', args), stop.Token).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException or InvalidDataException or OperationCanceledException)
        {
            return 1;
        }
        finally
        {
            stop.Cancel();
        }

        if (answer is null)
            return 1;
        using var stdout = Console.OpenStandardOutput();
        stdout.Write(new UTF8Encoding(false).GetBytes(answer + "\n"));
        stdout.Flush();
        return 0;
    }

    /// <summary>Hands one question to the app listening on <paramref name="pipeName"/> and waits for the answer (null: declined).</summary>
    internal static async Task<string?> RequestAsync(string pipeName, string token, string prompt, CancellationToken cancellationToken)
    {
        await using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(5000, cancellationToken).ConfigureAwait(false);
        await WriteTextAsync(pipe, token, cancellationToken).ConfigureAwait(false);
        await WriteTextAsync(pipe, prompt, cancellationToken).ConfigureAwait(false);
        await pipe.FlushAsync(cancellationToken).ConfigureAwait(false);
        var ok = new byte[1];
        if (await pipe.ReadAsync(ok, cancellationToken).ConfigureAwait(false) == 0 || ok[0] != 1)
            return null;
        return await ReadTextAsync(pipe, cancellationToken).ConfigureAwait(false);
    }

    static async Task WriteAnswerAsync(Stream pipe, string? answer, CancellationToken cancellationToken)
    {
        await pipe.WriteAsync(new[] { (byte)(answer is null ? 0 : 1) }, cancellationToken).ConfigureAwait(false);
        if (answer is not null)
            await WriteTextAsync(pipe, answer, cancellationToken).ConfigureAwait(false);
        await pipe.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    static async Task WriteTextAsync(Stream stream, string text, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        if (bytes.Length > MaxText)
            throw new InvalidDataException("Text too long for the ssh question pipe.");
        await stream.WriteAsync(BitConverter.GetBytes(bytes.Length), cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
    }

    static async Task<string> ReadTextAsync(Stream stream, CancellationToken cancellationToken)
    {
        var size = new byte[4];
        await stream.ReadExactlyAsync(size, cancellationToken).ConfigureAwait(false);
        var length = BitConverter.ToInt32(size);
        if (length is < 0 or > MaxText)
            throw new InvalidDataException("Bad length on the ssh question pipe.");
        var bytes = new byte[length];
        await stream.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
        return Encoding.UTF8.GetString(bytes);
    }

    /// <summary>
    /// Stops listening. Safe to call twice: the desktop's container disposes this once as itself and
    /// once as the <see cref="ICommandEnvironment"/> it also is, and a second cancel on the disposed
    /// source threw on every close.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        await _stop.CancelAsync();
        if (_listening is { } listening)
            await listening.ConfigureAwait(false);
        _stop.Dispose();
    }
}
