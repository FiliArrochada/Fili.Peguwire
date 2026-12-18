using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Fili.Peguwire.Shell;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Settings;

public partial class SettingsView : UserControl
{
    /// <summary>The box's arrows are the theme's, named "Increase" and "Decrease" in English whatever the language: name them in the person's.</summary>
    internal static void NameArrows(NumericUpDown box)
    {
        foreach (var arrow in box.GetVisualDescendants().OfType<RepeatButton>())
        {
            var name = arrow.Name switch
            {
                "PART_IncreaseButton" => Tr.Settings_FontSizeUp,
                "PART_DecreaseButton" => Tr.Settings_FontSizeDown,
                _ => null,
            };
            if (name is not null)
            {
                Avalonia.Automation.AutomationProperties.SetName(arrow, name);
                ToolTip.SetTip(arrow, name);
            }
        }
    }

    public SettingsView()
    {
        InitializeComponent();
        FontBox.ItemsSource = FontManager.Current.SystemFonts.Select(f => f.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();
        FontBox.PlaceholderText = Common.PlatformDefaults.TerminalFont;
        FontSizeBox.PlaceholderText = Common.PlatformDefaults.TerminalFontSize.ToString(System.Globalization.CultureInfo.CurrentCulture);
        FontSizeBox.Loaded += (_, _) => NameArrows(FontSizeBox);
        BrowseHc.Click += async (_, _) =>
        {
            if (DataContext is not SettingsViewModel vm)
                return;
            var picked = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = Tr.Settings_Hc, AllowMultiple = false });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path)
                vm.HcPath = path;
        };
        OpenLogFolder.Click += async (_, _) =>
        {
            if (DataContext is not SettingsViewModel { Log: { } log })
                return;
            var opened = false;
            try
            {
                opened = TopLevel.GetTopLevel(this)?.Launcher is { } launcher
                         && await launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(log.Folder));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
            }

            Say(opened ? null : Fmt(Tr.Settings_OpenLogFailed, log.Folder));
        };
        CopyDiagnostics.Click += async (_, _) =>
        {
            if (DataContext is not SettingsViewModel { Diagnostics: { } diagnostics })
                return;
            Say(await Pairing.PairingDialogs.CopyTextAsync(CopyDiagnostics, diagnostics()) ? null : Tr.Pair_CopyFailed);
        };
        // Shortcut boxes record the keys pressed, before the box or the window acts on them.
        AddHandler(KeyDownEvent, OnChordKey, RoutingStrategies.Tunnel);
        // The agents' tab asks each computer's core only once it is opened.
        Pages.SelectionChanged += (_, _) =>
        {
            if (Pages.SelectedItem == AgentsPage && DataContext is SettingsViewModel { AgentSetup: { } agents })
                _ = agents.LoadOnceAsync();
        };
        DataContextChanged += (_, _) =>
        {
            if (DataContext is SettingsViewModel { AtCompanion: true, HasCompanion: true })
                Pages.SelectedItem = CompanionPage;
        };
    }

    /// <summary>What went wrong with a log button, said under them (and by a screen reader); null hides it.</summary>
    void Say(string? text)
    {
        LogStatus.Text = text ?? "";
        LogStatus.IsVisible = text is not null;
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
