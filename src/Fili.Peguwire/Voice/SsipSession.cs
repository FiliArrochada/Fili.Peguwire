using System.Text;

namespace Fili.Peguwire.Voice;

/// <summary>
/// One connection to speech-dispatcher in its own protocol (SSIP), over a stream the head opens (its Unix
/// socket). The text goes on the socket, never on a command line; <see cref="SpeakAsync"/>'s cancellation
/// sends <c>CANCEL self</c>, which stops this connection's messages only: <c>spd-say -S</c> would silence
/// every client, a screen reader's included, and ending an <c>spd-say</c> process leaves its line playing
/// (seen on the Linux VM, 2026-12-08).
/// </summary>
public sealed class SsipSession(Stream stream) : IAsyncDisposable
{
    readonly StreamReader _reader = new(stream, new UTF8Encoding(false), false, 1024, leaveOpen: true);
    readonly SemaphoreSlim _write = new(1, 1);

    /// <summary>How long the end of a stopped line is waited for.</summary>
    internal static TimeSpan StopGrace { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>The longest one line is waited for.</summary>
    internal static TimeSpan LineLimit { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>An SSIP reply: its code and its lines' text.</summary>
    public sealed record Reply(int Code, IReadOnlyList<string> Lines)
    {
        public bool Ok => Code is >= 200 and < 300;
    }

    /// <summary>Names this client, as speech-dispatcher lists it (<c>user:peguwire:speech</c>).</summary>
    public async Task HelloAsync(CancellationToken cancel)
    {
        Expect(await CommandAsync("SET self CLIENT_NAME user:peguwire:speech", cancel).ConfigureAwait(false));
        Expect(await CommandAsync("SET self NOTIFICATION all on", cancel).ConfigureAwait(false));
    }

    /// <summary>The languages of the output module's voices (<c>LIST SYNTHESIS_VOICES</c>), each once.</summary>
    public async Task<IReadOnlyList<string>> LanguagesAsync(CancellationToken cancel)
    {
        var reply = Expect(await CommandAsync("LIST SYNTHESIS_VOICES", cancel).ConfigureAwait(false));
        // Each line but the last: name, language, variant, separated by tabs.
        return [.. reply.Lines.Take(reply.Lines.Count - 1).Select(l => l.Split('\t')).Where(p => p.Length >= 2).Select(p => p[1])
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// Says <paramref name="text"/> in <paramref name="language"/> and completes when speech-dispatcher
    /// reports it ended or was cancelled, or the connection closed. Cancelling sends <c>CANCEL self</c>.
    /// </summary>
    public async Task SpeakAsync(string text, string language, CancellationToken cancel)
    {
        Expect(await CommandAsync("SET self LANGUAGE " + Word(language), cancel).ConfigureAwait(false));
        if ((await CommandAsync("SPEAK", cancel).ConfigureAwait(false)).Code != 230)
            throw new IOException("speech-dispatcher refused SPEAK");
        // From SPEAK's 230 on, nothing is cancelled half way: a message cut off, or its id never read, would leave
        // the stream out of step and the line playing. A stop meanwhile is sent once the id is known (below).
        await WriteAsync(Body(text), CancellationToken.None).ConfigureAwait(false);
        var queued = await ReadReplyAsync(CancellationToken.None).ConfigureAwait(false);
        while (queued is { Code: >= 700 })
            queued = await ReadReplyAsync(CancellationToken.None).ConfigureAwait(false);
        if (queued is not { Code: 225, Lines.Count: > 0 })
            throw new IOException("speech-dispatcher did not queue the message");
        var id = queued.Lines[0];
        // From here the line is speaking: a cancel (one already made included: Register then runs at once) stops
        // this connection's messages, and the loop reads on until the daemon says so, for StopGrace after a stop
        // and LineLimit in all, so a daemon that never reports the end cannot hold the speaker for the run.
        using var giveUp = new CancellationTokenSource(LineLimit);
        await using var stop = cancel.Register(() =>
        {
            _ = CancelSelfAsync();
            try { giveUp.CancelAfter(StopGrace); } catch (ObjectDisposedException) { }
        });
        try
        {
            while (await ReadReplyAsync(giveUp.Token).ConfigureAwait(false) is { } reply)
            {
                // 702 END, 703 CANCELED: the first line is the message's id.
                if (reply.Code is 702 or 703 && reply.Lines.Count > 0 && reply.Lines[0] == id)
                    return;
            }
        }
        catch (OperationCanceledException) when (giveUp.IsCancellationRequested)
        {
            // No end reported in time: the session is closed after this, which is all that is left to do.
        }
    }

    async Task CancelSelfAsync()
    {
        try
        {
            await WriteAsync("CANCEL self\r\n", CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            // Closed already: nothing is speaking on it.
        }
    }

    /// <summary>The message as SSIP carries it: CRLF lines, a line starting with a dot doubled, ended by a lone dot.</summary>
    internal static string Body(string text)
    {
        var lines = text.Replace("\r", "", StringComparison.Ordinal).Split('\n').Select(l => l.StartsWith('.') ? "." + l : l);
        return string.Join("\r\n", lines) + "\r\n.\r\n";
    }

    /// <summary>A language as one word: letters, digits, dashes and underscores only, so it cannot end the command early.</summary>
    static string Word(string language) =>
        language.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') && language.Length is > 0 and < 36 ? language : throw new ArgumentException("not a language name", nameof(language));

    async Task<Reply> CommandAsync(string command, CancellationToken cancel)
    {
        await WriteAsync(command + "\r\n", cancel).ConfigureAwait(false);
        // Events (7xx) may arrive before the reply: skip them.
        while (true)
        {
            var reply = await ReadReplyAsync(cancel).ConfigureAwait(false) ?? throw new IOException("speech-dispatcher closed the connection");
            if (reply.Code < 700)
                return reply;
        }
    }

    async Task WriteAsync(string text, CancellationToken cancel)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        await _write.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(bytes, cancel).ConfigureAwait(false);
            await stream.FlushAsync(cancel).ConfigureAwait(false);
        }
        finally
        {
            _write.Release();
        }
    }

    /// <summary>One reply: lines <c>NNN-text</c> then a last <c>NNN text</c>; null when the connection closed.</summary>
    async Task<Reply?> ReadReplyAsync(CancellationToken cancel)
    {
        var lines = new List<string>();
        while (await _reader.ReadLineAsync(cancel).ConfigureAwait(false) is { } line)
        {
            if (line.Length < 4 || !int.TryParse(line.AsSpan(0, 3), out var code))
                throw new IOException("speech-dispatcher sent a line SSIP does not have");
            lines.Add(line[4..]);
            if (line[3] == ' ')
                return new Reply(code, lines);
        }
        return null;
    }

    static Reply Expect(Reply? reply) => reply is { Ok: true } ? reply : throw new IOException($"speech-dispatcher answered {reply?.Code}");

    public async ValueTask DisposeAsync()
    {
        try
        {
            await WriteAsync("QUIT\r\n", CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
        }
        _reader.Dispose();
        _write.Dispose();
        await stream.DisposeAsync().ConfigureAwait(false);
    }
}
