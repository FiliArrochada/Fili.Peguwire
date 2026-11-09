using CommunityToolkit.Mvvm.ComponentModel;

namespace Fili.Peguwire.Shell;

/// <summary>One tab in the strip of the current workspace.</summary>
public sealed partial class TabViewModel(string id) : ObservableObject
{
    /// <summary>The tab's id in the layout document.</summary>
    public string Id { get; } = id;

    [ObservableProperty] private string _title = "";

    /// <summary>What its panes need (P7): only <i>needs you</i> and unread are counted. Empty: nothing.</summary>
    [ObservableProperty] private string _badge = "";

    [ObservableProperty] private bool _hasBadge;
}
