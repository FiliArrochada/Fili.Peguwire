using System.IO.Pipes;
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
/// says <c>show</c> there and exits, or opens anyway if nothing answers.
/// </summary>
sealed class SingleInstance : IDisposable
{
    const string ShowMessage = "show";

    readonly Mutex? _mutex;
    readonly string _key;
    readonly CancellationTokenSource _stop = new();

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
    public static SingleInstance? Claim(string key, TimeSpan answerWait)
    {
        var mutex = new Mutex(initiallyOwned: false, key, out var first);
        if (first)
            return new SingleInstance(mutex, key);
        mutex.Dispose();
        // Nothing answered (it is closing, or stuck): open anyway rather than leave the person with nothing.
        return TrySayShow(key, answerWait) ? null : new SingleInstance(null, key);
    }

    static bool TrySayShow(string key, TimeSpan wait)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", key, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect((int)wait.TotalMilliseconds);
            // Windows lets a process come to the front only when the one in front allows it: this start,
            // which the person just made, is.
            if (OperatingSystem.IsWindows())
                AllowSetForegroundWindow(AnyProcess);
            client.Write(Encoding.UTF8.GetBytes(ShowMessage + "\n"));
            return true;
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Answers later starts until disposed, calling <paramref name="show"/> (on the pipe's thread) for
    /// each. Started once the UI is up, so show can post to it. Only the first start listens.
    /// </summary>
    public void Listen(Action show)
    {
        if (_mutex is null)
            return;
        _ = Task.Run(async () =>
        {
            var server = NewServer();
            try
            {
                while (!_stop.IsCancellationRequested)
                {
                    await server.WaitForConnectionAsync(_stop.Token);
                    // The next one listens before this one closes: on Linux the pipe is one socket shared by
                    // every server here, and closing the last drops a start already queued on it, which
                    // believes it was heard.
                    var answered = server;
                    server = NewServer();
                    await using (answered)
                    {
                        try
                        {
                            using var reader = new StreamReader(answered, Encoding.UTF8);
                            if (await reader.ReadLineAsync(_stop.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), _stop.Token) == ShowMessage)
                                show();
                        }
                        catch (Exception e) when (e is IOException or TimeoutException)
                        {
                            // One caller gone wrong; wait for the next.
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                await server.DisposeAsync();
            }
        });
    }

    NamedPipeServerStream NewServer() =>
        new(_key, PipeDirection.In, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    public void Dispose()
    {
        _stop.Cancel();
        _mutex?.Dispose();
    }

    const int AnyProcess = -1;

    // DllImport, not LibraryImport: that one needs unsafe code in the whole project.
    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);
}
