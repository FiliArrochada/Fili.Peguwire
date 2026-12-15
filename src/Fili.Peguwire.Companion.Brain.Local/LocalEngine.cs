using System.Diagnostics;
using Fili.Peguwire.Companion.Brain.OpenAi;

namespace Fili.Peguwire.Companion.Brain.Local;

/// <summary>The engine BR6 talks to: started on first use, reached through a socket, ended with the app (NFR-8).</summary>
public interface ILocalEngine : IDisposable
{
    /// <summary>The socket of an engine running <paramref name="model"/>, started if need be; null when it cannot run.</summary>
    Task<string?> EnsureAsync(string model, CancellationToken cancel);
}

/// <summary>Where the engine is and how it runs.</summary>
public sealed record EngineOptions
{
    /// <summary>llama.cpp's <c>llama-server</c> (on Android, the copy in the APK's native library folder).</summary>
    public required string Executable { get; init; }

    /// <summary>The folder of its libraries, given to it as <c>LD_LIBRARY_PATH</c> on Linux and Android; null: beside it.</summary>
    public string? Libraries { get; init; }

    /// <summary>A user-only folder for the socket (the companion's own).</summary>
    public required string Folder { get; init; }

    public int Threads { get; init; } = Math.Clamp(Environment.ProcessorCount / 2, 2, 6);

    /// <summary>The context, in tokens: a turn's tools, results and answer fit in it (S1: about 2,300 in a tool turn).</summary>
    public int Context { get; init; } = 8192;

    /// <summary>The longest wait for the engine to load the model and answer its health check.</summary>
    public TimeSpan StartLimit { get; init; } = TimeSpan.FromMinutes(2);
}

/// <summary>
/// <c>llama-server</c> as a child process (ADR-0032), listening only on a Unix socket in a user-only folder, never on
/// a port. One at a time; a model change or an engine that ended starts it again. Its output is read and dropped:
/// nothing it prints is logged or kept.
/// </summary>
public sealed class ProcessEngine(EngineOptions options) : ILocalEngine
{
    readonly SemaphoreSlim _gate = new(1, 1);
    Process? _process;
    IDisposable? _job;
    string? _model;
    int _hooked;

    public string Socket => Path.Combine(options.Folder, "engine.sock");

    /// <summary>The running engine's process id, for a measurement or a log line; null when none runs.</summary>
    public int? ProcessId => _process is { HasExited: false } p ? p.Id : null;

    public async Task<string?> EnsureAsync(string model, CancellationToken cancel)
    {
        await _gate.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            if (_process is { HasExited: false } && _model == model && await HealthyAsync(cancel).ConfigureAwait(false))
                return Socket;
            Stop();
            if (!File.Exists(options.Executable) || !File.Exists(model))
                return null;
            DeleteSocket(); // a killed engine leaves its socket file behind
            var start = new ProcessStartInfo(options.Executable)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                CreateNoWindow = true,
                WorkingDirectory = options.Folder,
            };
            foreach (var arg in (string[])["-m", model, "--host", Socket, "-c", $"{options.Context}", "-t", $"{options.Threads}",
                "--parallel", "1", "--jinja", "--reasoning-budget", "0", "--no-webui"])
                start.ArgumentList.Add(arg);
            if (!OperatingSystem.IsWindows())
                start.Environment["LD_LIBRARY_PATH"] = options.Libraries ?? Path.GetDirectoryName(options.Executable)!;
            var process = Process.Start(start);
            if (process is null)
                return null;
            process.OutputDataReceived += static (_, _) => { };
            process.ErrorDataReceived += static (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            if (OperatingSystem.IsWindows())
                _job = EngineJob.Hold(process); // ends it even if the app is killed
            if (Interlocked.Exchange(ref _hooked, 1) == 0)
                AppDomain.CurrentDomain.ProcessExit += (_, _) => Dispose(); // and on a normal exit everywhere
            (_process, _model) = (process, model);

            var clock = Stopwatch.StartNew();
            while (clock.Elapsed < options.StartLimit && !process.HasExited)
            {
                if (await HealthyAsync(cancel).ConfigureAwait(false))
                    return Socket;
                await Task.Delay(250, cancel).ConfigureAwait(false);
            }
            Stop();
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    async Task<bool> HealthyAsync(CancellationToken cancel)
    {
        if (!File.Exists(Socket))
            return false;
        try
        {
            using var http = ModelTransport.OverSocket(Socket);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            limit.CancelAfter(TimeSpan.FromSeconds(5));
            using var reply = await http.GetAsync(new Uri(ModelTransport.SocketAddress, "/health"), limit.Token).ConfigureAwait(false);
            return reply.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or System.Net.Sockets.SocketException or OperationCanceledException && !cancel.IsCancellationRequested)
        {
            return false;
        }
    }

    void Stop()
    {
        if (_process is { } p)
        {
            try
            {
                if (!p.HasExited)
                    p.Kill(entireProcessTree: true);
                p.WaitForExit(5000);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // ended meanwhile
            }
            p.Dispose();
        }
        _job?.Dispose();
        (_process, _job, _model) = (null, null, null);
        DeleteSocket();
    }

    void DeleteSocket()
    {
        try
        {
            File.Delete(Socket);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // a socket still held: the next start fails its health check and says so
        }
    }

    public void Dispose()
    {
        _gate.Wait();
        try
        {
            Stop();
        }
        finally
        {
            _gate.Release();
        }
    }
}
