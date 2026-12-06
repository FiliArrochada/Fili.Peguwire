using System.Collections.Concurrent;
using Android.App;
using Android.Content;
using Android.Content.PM;

namespace Fili.Peguwire.Android;

/// <summary>
/// Hears from Android's installer about an update session (<see cref="ApkUpdateClient"/>). When it needs the
/// person, it opens the installer's own confirmation; any final outcome but success completes the session's
/// wait, as success replaces this process. Not exported: only the app's own pending intent reaches it.
/// </summary>
[BroadcastReceiver(Name = "com.filiarrochada.peguwire.UpdateInstallReceiver", Exported = false)]
public sealed class UpdateInstallReceiver : BroadcastReceiver
{
    static readonly ConcurrentDictionary<int, TaskCompletionSource<(int Status, string? Message)>> Waiting = new();

    /// <summary>Starts waiting for session <paramref name="id"/>'s outcome.</summary>
    internal static Task<(int Status, string? Message)> Expect(int id) =>
        Waiting.GetOrAdd(id, _ => new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;

    internal static void Forget(int id) => Waiting.TryRemove(id, out _);

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent is null)
            return;
        var id = intent.GetIntExtra(PackageInstaller.ExtraSessionId, -1);
        var status = intent.GetIntExtra(PackageInstaller.ExtraStatus, (int)PackageInstallStatus.Failure);
        if (status == (int)PackageInstallStatus.PendingUserAction)
        {
            var confirm = OperatingSystem.IsAndroidVersionAtLeast(33)
                ? (Intent?)intent.GetParcelableExtra(Intent.ExtraIntent, Java.Lang.Class.FromType(typeof(Intent)))
                : (Intent?)intent.GetParcelableExtra(Intent.ExtraIntent);
            if (confirm is not null)
            {
                confirm.AddFlags(ActivityFlags.NewTask);
                context.StartActivity(confirm);
                return;
            }
        }

        if (status == (int)PackageInstallStatus.Success)
            return;
        if (Waiting.TryRemove(id, out var wait))
            wait.TrySetResult((status, intent.GetStringExtra(PackageInstaller.ExtraStatusMessage)));
    }
}
