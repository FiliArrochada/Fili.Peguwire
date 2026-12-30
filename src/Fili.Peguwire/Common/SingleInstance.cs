using System.IO.Pipes;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Fili.Peguwire.Common;

/// <summary>
/// One desktop app per person and settings file: starting Peguwire again (the shortcut clicked twice,
/// the installer starting it) brings the open window forward instead of a second app on the same
/// cores. Only a plain start takes part: <c>--profile</c>, <c>--local</c> and <c>--session</c> open a
/// core in a window of its own on purpose. The first start makes a named mutex (the one atomic "who is
/// first", so two quick clicks never both win) and answers a pipe, current user only; a later start
/// says <c>show</c> there and exits, or opens anyway if nothing answers. A start from a notification's
/// link (<see cref="NotificationLink"/>) says <c>show &lt;link&gt;</c>, so the app opens what it names.
/// </summary>
sealed class SingleInstance : IDisposable
{
    const string ShowMessage = "show";

    readonly Mutex? _mutex;
    readonly string _key;
    readonly CancellationTokenSource _stop = new();
    NamedPipeServerStream? _listening;

    SingleInstance(Mutex? mutex, string key)
    {
        _mutex = mutex;
        _key = key;
    }

    /// <summary>The name of both the mutex and the pipe: this person, this session, this settings file.</summary>
    public static string KeyFor(string settingsFile, string user, int session, bool windows)
    {
        var path = Path.GetFullPath(settingsFile);
        if (windows)
            path = path.ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{user}|{session}|{path}"));
        return "peguwire-app-" + Convert.ToHexStringLower(hash)[..24];
    }

    /// <summary>
    /// This start's claim, kept for the run; or null when the running app was told to come forward and
    /// this start should exit.
    /// </summary>
    /// <param name="link">The notification's link this start came from (<see cref="NotificationLink"/>), passed on; anything else is not.</param>
    public static SingleInstance? Claim(string key, TimeSpan answerWait, string? link = null)
    {
        var mutex = new Mutex(initiallyOwned: false, key, out var first);
        if (first)
            return new SingleInstance(mutex, key);
        mutex.Dispose();
        // Nothing answered (it is closing, or stuck): open anyway rather than leave the person with nothing.
        return TrySayShow(key, answerWait, Message(link)) ? null : new SingleInstance(null, key);
    }

    /// <summary><c>show</c>, or <c>show &lt;link&gt;</c> for a notification's link (one line: such a link never holds a line break).</summary>
    internal static string Message(string? link) => NotificationLink.TryRead(link, out _) ? $"{ShowMessage} {link}" : ShowMessage;

    /// <summary>The notification link a message passed on, or null (a plain start, or anything that is not such a link).</summary>
    internal static string? LinkIn(string message) =>
        message.StartsWith(ShowMessage + " ", StringComparison.Ordinal) && message[(ShowMessage.Length + 1)..] is var link
        && NotificationLink.TryRead(link, out _) ? link : null;

    static bool TrySayShow(string key, TimeSpan wait, string message)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", key, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect((int)wait.TotalMilliseconds);
            // Windows lets a process come to the front only when the one in front allows it: this start,
            // which the person just made, is.
            if (OperatingSystem.IsWindows())
                AllowSetForegroundWindow(AnyProcess);
            client.Write(Encoding.UTF8.GetBytes(message + "\n"));
            return true;
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Answers later starts until disposed, calling <paramref name="show"/> (on the pipe's thread) for
    /// each, with the notification link it came from or null. Started once the UI is up, so show can post
    /// to it. Only the first start listens.
    /// </summary>
    public void Listen(Action<string?> show)
    {
        if (_mutex is null)
            return;
        // Listening before this returns, and accepting on a thread of its own: a pipe made later on the thread
        // pool was missing for seconds while the pool was busy, and a start that waits 5 s for it opened a
        // second app.
        var server = NewServer();
        Volatile.Write(ref _listening, server);
        new Thread(() => Accept(server, show)) { IsBackground = true, Name = "Peguwire single instance" }.Start();
    }

    void Accept(NamedPipeServerStream server, Action<string?> show)
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                server.WaitForConnection();
                // The next one listens before this one is read: on Linux the pipe is one socket shared by
                // every server here, and closing the last drops a start already queued on it, which
                // believes it was heard.
                var answered = server;
                server = NewServer();
                Volatile.Write(ref _listening, server);
                if (_stop.IsCancellationRequested)
                    server.Dispose();   // Dispose ran between the two writes and missed this one
                _ = HearAsync(answered, show);
            }
        }
        catch (Exception e) when (e is ObjectDisposedException or IOException or OperationCanceledException or SocketException)
        {
            // Disposed: no more starts are heard. On Linux the pipe is a socket, and its wait ends in a
            // SocketException (ECANCELED), which is no IOException: uncaught on this thread, it ended the app.
        }
        finally
        {
            server.Dispose();
        }
    }

    async Task HearAsync(NamedPipeServerStream answered, Action<string?> show)
    {
        await using (answered)
        {
            try
            {
                using var reader = new StreamReader(answered, Encoding.UTF8);
                var line = await reader.ReadLineAsync(_stop.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), _stop.Token);
                if (line is not null && (line == ShowMessage || line.StartsWith(ShowMessage + " ", StringComparison.Ordinal)))
                    show(LinkIn(line));
            }
            catch (Exception e) when (e is IOException or TimeoutException or OperationCanceledException or SocketException)
            {
                // One caller gone wrong (on Linux a reset socket), or the app closing; the next is heard all the same.
            }
        }
    }

    NamedPipeServerStream NewServer() =>
        new(_key, PipeDirection.In, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    public void Dispose()
    {
        _stop.Cancel();
        Volatile.Read(ref _listening)?.Dispose();   // ends the wait for a connection
        _mutex?.Dispose();
    }

    const int AnyProcess = -1;

    // DllImport, not LibraryImport: that one needs unsafe code in the whole project.
    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);
}
