using System.Runtime.InteropServices;

namespace Fili.Peguwire.Shell;

/// <summary>
/// Clipboard calls that may fail. Windows lets one program at a time open the clipboard, and inside a
/// Remote Desktop session its clipboard sync (rdpclip) holds it often; Avalonia then throws
/// <see cref="TimeoutException"/> ("Timeout opening clipboard."), which from a click handler ends the
/// app. A failed call is tried again a few times, then reported as false for the caller to say so.
/// </summary>
public static class ClipboardAttempts
{
    /// <summary>How many times a clipboard call is made before giving up.</summary>
    internal const int Attempts = 3;

    /// <summary>The pause between attempts.</summary>
    internal static TimeSpan Pause { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Runs <paramref name="call"/>; false when the clipboard stayed busy every time.</summary>
    public static async Task<bool> TryAsync(Func<Task> call)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await call();
                return true;
            }
            catch (Exception e) when (IsBusy(e))
            {
                if (attempt == Attempts)
                    return false;
                await Task.Delay(Pause);
            }
        }
    }

    /// <summary>Runs <paramref name="call"/>; its result, or <paramref name="busy"/> when the clipboard stayed busy every time.</summary>
    public static async Task<T> TryAsync<T>(Func<Task<T>> call, T busy)
    {
        var result = busy;
        return await TryAsync(async () => result = await call()) ? result : busy;
    }

    /// <summary>
    /// A clipboard that could not be opened or written: Avalonia's timeout, or a Win32/COM failure
    /// (<see cref="ExternalException"/> covers both).
    /// </summary>
    internal static bool IsBusy(Exception e) => e is TimeoutException or ExternalException;
}
