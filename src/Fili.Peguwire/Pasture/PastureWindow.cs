using System.ComponentModel;
using Avalonia.Controls;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// The Pasture in a window of its own (docs/design/20, D2), to keep beside the work: on a second
/// screen or a corner of this one. Its title says how many need the shepherd, so a taskbar shows it
/// too. Closing it ends nothing; it only stops watching.
/// </summary>
public sealed class PastureWindow : Window
{
    readonly PastureViewModel _pasture;

    /// <summary><paramref name="open"/> opens a sheep's terminal in the main window and brings that forward.</summary>
    public PastureWindow(PastureViewModel pasture, Action<TerminalItemViewModel> open)
    {
        _pasture = pasture;
        Width = 720;
        Height = 480;
        MinWidth = 240;
        MinHeight = 200;
        Content = new PastureView(pasture, open);
        UpdateTitle();
        pasture.PropertyChanged += OnPastureChanged;
        Closed += (_, _) => pasture.PropertyChanged -= OnPastureChanged;
    }

    void OnPastureChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PastureViewModel.NeedsYouCount))
            UpdateTitle();
    }

    void UpdateTitle() => Title = _pasture.NeedsYouCount > 0
        ? $"{Tr.Pasture_Title} — {Count(_pasture.NeedsYouCount, Tr.Summary_NeedYouOne, Tr.Summary_NeedYouMany)}"
        : Tr.Pasture_Title;
}
