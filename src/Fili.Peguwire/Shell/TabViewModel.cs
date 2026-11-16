using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Shell;

/// <summary>One tab in the strip of the current workspace.</summary>
public sealed partial class TabViewModel(string id) : ObservableObject
{
    /// <summary>The tab's id in the layout document.</summary>
    public string Id { get; } = id;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    private string _title = "";

    /// <summary>What its panes need (P7) in words: only <i>needs you</i> and unread are counted. Empty: nothing.
    /// The tab shows it as pictures and numbers; the words are their tooltip and in the tab's accessible name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    private string _badge = "";

    [ObservableProperty] private bool _hasBadge;

    /// <summary>Panes that need a person, and unread ones: the numbers beside the badge's pictures.</summary>
    [ObservableProperty] private int _needsYouCount;
    [ObservableProperty] private int _unreadCount;

    /// <summary>What a screen reader says for the tab: its title, then the badge in words.</summary>
    public string AccessibleName => Badge.Length > 0 ? $"{Title}, {Badge}" : Title;

    /// <summary>The badge's colour: needs you when any pane does, otherwise done (unread turns).</summary>
    [ObservableProperty] private TerminalDisplayState _badgeState;
}
