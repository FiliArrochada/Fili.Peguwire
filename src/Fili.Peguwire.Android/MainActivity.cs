using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Avalonia.Android;

namespace Fili.Peguwire.Android;

/// <summary>
/// Hosts the shared view. In Avalonia 12 the application, not the activity, builds the app. A
/// pairing link (<c>peguwire-pair:</c>, from the camera app's QR scan) opens here; Avalonia hands it to
/// the app as an activation, which fills in the pairing dialog. One activity: a link reuses it.
/// </summary>
[Activity(
    Label = "Peguwire",
    // Adaptive on Android 8.0+, a plain image before.
    Icon = "@mipmap/fili_icon",
    Theme = "@style/MyTheme.NoActionBar",
    MainLauncher = true,
    Exported = true,
    LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode | ConfigChanges.Density)]
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable], DataScheme = Transport.PairingLink.Scheme)]
public sealed class MainActivity : AvaloniaMainActivity
{
    /// <summary>The activity on screen, for what needs one (<see cref="AndroidSoftKeyboard"/>); null when none is.</summary>
    internal static MainActivity? Current { get; private set; }

    protected override void OnResume()
    {
        base.OnResume();
        Current = this;
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        AskForNotifications();
    }

    /// <summary>
    /// Android 13 and later show notifications only with the person's permission: asked once at start
    /// while notifications are on in Settings (they are unless turned off, D15). Android itself stops
    /// asking after the person says no twice; turning them on again then goes through Android's settings.
    /// </summary>
    void AskForNotifications()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33)
            || CheckSelfPermission(global::Android.Manifest.Permission.PostNotifications) == Permission.Granted
            || App.HeadServices?.GetService(typeof(Settings.SettingsStore)) is not Settings.SettingsStore settings
            || !settings.Current.NotificationsOn(onByDefault: true))
            return;
        RequestPermissions([global::Android.Manifest.Permission.PostNotifications], 1);
    }

    const int AskCode = 2;
    static TaskCompletionSource<bool>? _asking;

    /// <summary>
    /// Asks the person for <paramref name="permission"/> through the activity on screen (the microphone, at the first
    /// press to talk); false when refused, or when no activity is on screen to ask from.
    /// </summary>
    internal static Task<bool> AskAsync(string permission, CancellationToken cancel)
    {
        var asking = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var activity = Current;
        if (activity is null)
            return Task.FromResult(false);
        Interlocked.Exchange(ref _asking, asking)?.TrySetResult(false);
        activity.RunOnUiThread(() => activity.RequestPermissions([permission], AskCode));
        return asking.Task.WaitAsync(cancel);
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == AskCode)
            Interlocked.Exchange(ref _asking, null)?.TrySetResult(grantResults.Length > 0 && grantResults[0] == Permission.Granted);
    }

    protected override void OnDestroy()
    {
        if (Current == this)
            Current = null;
        base.OnDestroy();
    }
}
