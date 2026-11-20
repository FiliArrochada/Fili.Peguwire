using Android.Content;
using Android.Views;
using Android.Views.InputMethods;
using Fili.Peguwire.Common;

namespace Fili.Peguwire.Android;

/// <summary>
/// Shows the keyboard again for the focused view (Avalonia's, which holds the terminal's input
/// connection). Through the window's insets controller from Android 11, which shows it even after the
/// person hid it; through the input method manager before.
/// </summary>
internal sealed class AndroidSoftKeyboard : ISoftKeyboard
{
    public void Show()
    {
        if (MainActivity.Current is not { } activity || activity.Window is not { } window)
            return;
        var view = activity.CurrentFocus ?? window.DecorView;
        if (OperatingSystem.IsAndroidVersionAtLeast(30) && window.InsetsController is { } insets)
        {
            insets.Show(WindowInsets.Type.Ime());
            return;
        }

        (activity.GetSystemService(Context.InputMethodService) as InputMethodManager)?.ShowSoftInput(view, ShowFlags.Implicit);
    }
}
