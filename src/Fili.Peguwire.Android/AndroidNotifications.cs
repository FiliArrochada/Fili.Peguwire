using System.Security.Cryptography;
using System.Text;
using Android.App;
using Android.Content;
using Fili.Peguwire.Common;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

// Asking to be left out of battery optimisation (KeepRunning): declared here, beside its only use.
[assembly: UsesPermission(global::Android.Manifest.Permission.RequestIgnoreBatteryOptimizations)]

namespace Fili.Peguwire.Android;

/// <summary>
/// Android's notifications (docs/design/22 step 4, D15): on unless the person turns them off, in a
/// channel of their own (<see cref="AgentsChannel"/>) that the person can also silence in Android's
/// settings. Android 13 and later ask for permission first (<see cref="MainActivity"/>); without it,
/// or with the app's notifications off, nothing is shown. <see cref="KeepRunning"/> starts
/// <see cref="KeepRunningService"/>, which keeps the app and its connection alive while out of sight.
/// </summary>
public sealed class AndroidNotifications(Context context, ILogger<AndroidNotifications> log) : ISystemNotifications
{
    /// <summary>Agents that need the person, usage limits that reset. Frozen once published: Android keeps the person's choices by it.</summary>
    internal const string AgentsChannel = "agents";

    /// <summary>The ongoing notice while the app keeps running in the background. Frozen once published.</summary>
    internal const string BackgroundChannel = "background";

    bool _logged;

    public bool OnByDefault => true;

    public bool CanKeepRunning => true;

    /// <summary>Android shows none of Peguwire's notifications: its permission refused (13 and later) or the app's notifications off.</summary>
    public bool Blocked
    {
        get
        {
            try
            {
                return !NotificationManager.FromContext(context)!.AreNotificationsEnabled();
            }
            catch (Java.Lang.Exception)
            {
                return false;
            }
        }
    }

    /// <summary>Android's page for Peguwire's notifications (8 and later; before, the app's details page).</summary>
    public void OpenSystemSettings()
    {
        try
        {
            var open = OperatingSystem.IsAndroidVersionAtLeast(26)
                ? new Intent(global::Android.Provider.Settings.ActionAppNotificationSettings)
                    .PutExtra(global::Android.Provider.Settings.ExtraAppPackage, context.PackageName)!
                : new Intent(global::Android.Provider.Settings.ActionApplicationDetailsSettings,
                    global::Android.Net.Uri.Parse("package:" + context.PackageName));
            open.AddFlags(ActivityFlags.NewTask);
            context.StartActivity(open);
        }
        catch (Java.Lang.Exception e)
        {
            log.LogWarning("Android's notification settings did not open: {Error}", e.GetType().Name);
        }
    }

    public void Show(string key, string title, string body, string? open)
    {
        try
        {
            var manager = NotificationManager.FromContext(context)!;
            if (!manager.AreNotificationsEnabled())
                return;
            EnsureChannels(context);
            var notification = Builder(context, AgentsChannel)
                .SetSmallIcon(Resource.Drawable.ic_notification)!
                .SetContentTitle(title)!
                .SetContentText(body)!
                .SetStyle(new Notification.BigTextStyle().BigText(body))!
                .SetAutoCancel(true)!
                .SetContentIntent(OpenNotified(context, Id(key), open))!
                .Build();
            manager.Notify(Id(key), notification);
        }
        catch (Java.Lang.Exception e)
        {
            if (!_logged)
                log.LogWarning("System notifications unavailable: {Error}", e.Message);
            _logged = true;
        }
    }

    /// <summary>Takes back the notification for <paramref name="key"/> (its id: <see cref="Id"/>); nothing when it is gone already (design 22d step 5).</summary>
    public void Withdraw(string key)
    {
        try
        {
            NotificationManager.FromContext(context)!.Cancel(Id(key));
        }
        catch (Java.Lang.Exception e)
        {
            log.LogDebug("Notification not withdrawn: {Error}", e.Message);
        }
    }

    /// <summary>What the last call asked for; null before the first (the app's start).</summary>
    bool? _keptRunning;

    public void KeepRunning(bool on)
    {
        try
        {
            var intent = new Intent(context, typeof(KeepRunningService));
            if (!on)
                context.StopService(intent);
            else if (OperatingSystem.IsAndroidVersionAtLeast(26))
                context.StartForegroundService(intent);
            else
                context.StartService(intent);
            // Turned on just now (not at the app's start): Android's own question to leave Peguwire out of
            // battery optimisation, without which a phone may still hold the app's connection while out of
            // sight, its service notwithstanding (seen on an Honor, Android 17, 2026-11-30). Asked once per
            // turning on; the person may say no.
            if (on && _keptRunning == false)
                AskBatteryExemption();
            _keptRunning = on;
        }
        catch (Java.Lang.Exception e)
        {
            // Android 12+ refuses a foreground start from the background; the next start in front tries again.
            log.LogWarning("Keep running in the background: {Error}", e.Message);
        }
    }

    /// <summary>The ongoing notice's words follow the line (22d #23); re-posted only while the service runs.</summary>
    public void KeepRunningLost(bool lost)
    {
        KeepRunningService.Lost = lost;
        if (_keptRunning != true)
            return; // the service shows the right words when it starts
        try
        {
            NotificationManager.FromContext(context)!.Notify(KeepRunningService.NotificationId, KeepRunningService.Notice(context));
        }
        catch (Java.Lang.Exception e)
        {
            log.LogDebug("Background notice not updated: {Error}", e.Message);
        }
    }

    void AskBatteryExemption()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(23) || context.GetSystemService(Context.PowerService) is not global::Android.OS.PowerManager power
            || power.IsIgnoringBatteryOptimizations(context.PackageName))
            return;
        var ask = new Intent(global::Android.Provider.Settings.ActionRequestIgnoreBatteryOptimizations,
            global::Android.Net.Uri.Parse("package:" + context.PackageName));
        ask.AddFlags(ActivityFlags.NewTask);
        context.StartActivity(ask);
    }

    /// <summary>A notification id for <paramref name="key"/>, the same every time (a newer one replaces it), never <see cref="KeepRunningService.NotificationId"/>.</summary>
    internal static int Id(string key) =>
        (BitConverter.ToInt32(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0) & 0x7FFFFFFF) | 0x100;

    /// <summary>The app's two channels, named in the language now in use (Android 8 and later; before, there are none).</summary>
    internal static void EnsureChannels(Context context)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return;
        var manager = NotificationManager.FromContext(context)!;
        manager.CreateNotificationChannel(new NotificationChannel(AgentsChannel, Tr.Agent_ChannelName, NotificationImportance.High));
        manager.CreateNotificationChannel(new NotificationChannel(BackgroundChannel, Tr.Agent_BackgroundChannel, NotificationImportance.Low));
    }

    internal static Notification.Builder Builder(Context context, string channel) =>
        OperatingSystem.IsAndroidVersionAtLeast(26) ? new Notification.Builder(context, channel) : new Notification.Builder(context);

    /// <summary>
    /// Tapping an agent's notification brings the app back and opens the terminal it named: its
    /// <see cref="NotificationLink"/> as the intent's data, which Avalonia hands the app as an activation
    /// (the way a pairing link arrives). Its own request code (the notification's id), so each
    /// notification keeps its own link.
    /// </summary>
    static PendingIntent OpenNotified(Context context, int id, string? open) =>
        PendingIntent.GetActivity(context, id,
            new Intent(context, typeof(MainActivity)).SetAction(Intent.ActionView)!
                .SetData(global::Android.Net.Uri.Parse(NotificationLink.For(open)))!.AddFlags(ActivityFlags.SingleTop),
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;

    /// <summary>Tapping a notification brings the app back as it was (one activity, reused).</summary>
    internal static PendingIntent OpenApp(Context context) =>
        PendingIntent.GetActivity(context, 0, new Intent(context, typeof(MainActivity)).AddFlags(ActivityFlags.SingleTop),
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
}
