using Android.App;
using Android.OS;
using Fili.Peguwire.Common;

namespace Fili.Peguwire.Android;

/// <summary>
/// Whether the app is on screen, from Android's activity lifecycle, which calls on its main looper at
/// once (unlike work posted to Avalonia's UI thread, held while the app is out of sight): on screen while
/// any of its activities is started.
/// </summary>
public sealed class AndroidAppVisibility : Java.Lang.Object, Application.IActivityLifecycleCallbacks, IAppVisibility
{
    int _started;

    public event Action<bool>? Changed;

    public void OnActivityStarted(Activity activity)
    {
        if (++_started == 1)
            Changed?.Invoke(true);
    }

    public void OnActivityStopped(Activity activity)
    {
        if (_started > 0 && --_started == 0)
            Changed?.Invoke(false);
    }

    public void OnActivityCreated(Activity activity, Bundle? savedInstanceState) { }
    public void OnActivityResumed(Activity activity) { }
    public void OnActivityPaused(Activity activity) { }
    public void OnActivitySaveInstanceState(Activity activity, Bundle outState) { }
    public void OnActivityDestroyed(Activity activity) { }
}
