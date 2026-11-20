using Android.App;
using Android.Content;
using Android.Content.PM;
using Avalonia.Android;

namespace Fili.Peguwire.Android;

/// <summary>
/// Hosts the shared view. In Avalonia 12 the application, not the activity, builds the app. A
/// pairing link (<c>peguwire-pair:</c>, from the camera app's QR scan) opens here; Avalonia hands it to
/// the app as an activation, which fills in the pairing dialog. One activity: a link reuses it.
/// </summary>
[Activity(
    Label = "Peguwire",
    // Adaptive on Android 8.0+, a plain image before (build/icon.cs writes both).
    Icon = "@mipmap/ic_launcher",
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

    protected override void OnDestroy()
    {
        if (Current == this)
            Current = null;
        base.OnDestroy();
    }
}
