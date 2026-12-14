using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Android;

/// <summary>
/// <i>Keep running in the background</i> (docs/design/22 step 4, D15): a foreground service, so Android
/// neither stops nor freezes the app while it is out of sight, and its connection to the computer
/// stays open for notifications. It does nothing itself; the app works as before. Android shows its
/// ongoing notice for as long as it runs. Declared in the manifest by this name (a special-use
/// foreground service must say what it is for there).
/// </summary>
[Register("com.filiarrochada.peguwire.KeepRunningService")]
public sealed class KeepRunningService : Service
{
    /// <summary>The ongoing notice's id; agents' notifications never take it (<see cref="AndroidNotifications.Id"/>).</summary>
    internal const int NotificationId = 1;

    public override IBinder? OnBind(Intent? intent) => null;

    /// <summary>A computer's line is lost and waits for the person (22d #23): the notice says so. Set by <see cref="AndroidNotifications"/>.</summary>
    internal static volatile bool Lost;

    /// <summary>The ongoing notice, saying what is so now: watching, or a line lost.</summary>
    internal static Notification Notice(Context context) =>
        AndroidNotifications.Builder(context, AndroidNotifications.BackgroundChannel)
            .SetSmallIcon(Resource.Drawable.ic_notification)!
            .SetContentTitle("Peguwire")! // the wordmark, never translated
            .SetContentText(Lost ? Tr.Agent_BackgroundLost : Tr.Agent_BackgroundText)!
            .SetOngoing(true)!
            .SetOnlyAlertOnce(true)!
            .SetContentIntent(AndroidNotifications.OpenApp(context))!
            .Build()!;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        AndroidNotifications.EnsureChannels(this);
        var notice = Notice(this);
        if (OperatingSystem.IsAndroidVersionAtLeast(34))
            StartForeground(NotificationId, notice, ForegroundService.TypeSpecialUse);
        else
            StartForeground(NotificationId, notice);
        // Not restarted on its own after Android ends the app: without the app there is nothing to keep.
        return StartCommandResult.NotSticky;
    }
}
