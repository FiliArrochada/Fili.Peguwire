using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.Settings;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        FontBox.ItemsSource = FontManager.Current.SystemFonts.Select(f => f.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();
        FontBox.PlaceholderText = Common.PlatformDefaults.TerminalFont;
        FontSizeBox.PlaceholderText = Common.PlatformDefaults.TerminalFontSize.ToString(System.Globalization.CultureInfo.CurrentCulture);
        BrowseHc.Click += async (_, _) =>
        {
            if (DataContext is not SettingsViewModel vm)
                return;
            var picked = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "hc executable", AllowMultiple = false });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path)
                vm.HcPath = path;
        };
        // Shortcut boxes record the keys pressed, before the box or the window acts on them.
        AddHandler(KeyDownEvent, OnChordKey, RoutingStrategies.Tunnel);
        // The agents' tab asks each computer's core only once it is opened.
        Pages.SelectionChanged += (_, _) =>
        {
            if (Pages.SelectedItem == AgentsPage && DataContext is SettingsViewModel { AgentSetup: { } agents })
                _ = agents.LoadOnceAsync();
        };
    }

    void OnChordKey(object? sender, KeyEventArgs e)
    {
        if (e.Source is not TextBox { DataContext: ChordRowViewModel row } box || !box.Classes.Contains("chord"))
            return;
        if (e.KeyModifiers == KeyModifiers.None && e.Key is Key.Back or Key.Delete)
        {
            row.Text = "";
            e.Handled = true;
            return;
        }

        if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin
            || !ChordMap.HasCommandModifier(e.KeyModifiers))
            return; // a modifier alone, or plain keys (Tab moves on, Esc and Enter close)
        row.Text = ChordMap.Format(new KeyGesture(e.Key, e.KeyModifiers));
        e.Handled = true;
    }
}
