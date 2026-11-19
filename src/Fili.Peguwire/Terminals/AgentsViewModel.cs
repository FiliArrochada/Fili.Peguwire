using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>One state's group in the sidebar's agents section: its rows and a header with the count.</summary>
public sealed partial class AgentGroupViewModel(TerminalDisplayState state) : ObservableObject
{
    /// <summary>"Needs you", "Working", "Done" or "Idle".</summary>
    public string Title => State switch
    {
        TerminalDisplayState.NeedsYou => Tr.Agents_NeedsYou,
        TerminalDisplayState.Working => Tr.Agents_Working,
        TerminalDisplayState.Done => Tr.Agents_Done,
        _ => Tr.Agents_Idle,
    };

    /// <summary>The state every row here is in (colours the header).</summary>
    public TerminalDisplayState State { get; } = state;

    /// <summary>Its terminals, in list order.</summary>
    public ObservableCollection<TerminalItemViewModel> Items { get; } = [];

    /// <summary>"Needs you 2": the header's tooltip and accessible name; the header shows the state's picture and <see cref="Count"/>.</summary>
    [ObservableProperty] private string _header = "";
    [ObservableProperty] private int _count;
    [ObservableProperty] private bool _hasItems;

    /// <summary>The title and header again in the language now in use (<see cref="Title"/> is read once by its binding).</summary>
    public void RefreshLanguage()
    {
        OnPropertyChanged(nameof(Title));
        Header = $"{Title} {Count}";
    }
}

/// <summary>
/// The sidebar's agents section: every live terminal whose program reported a status (OSC 7501),
/// grouped by what it needs from a person: needs you, working, done, idle. A terminal with no status
/// is not an agent and is not here (ADR-0007). Rows are the list's own view models.
/// </summary>
public sealed partial class AgentsViewModel : ObservableObject
{
    /// <summary>The groups, most urgent first; empty ones hide.</summary>
    public IReadOnlyList<AgentGroupViewModel> Groups { get; } =
    [
        new(TerminalDisplayState.NeedsYou),
        new(TerminalDisplayState.Working),
        new(TerminalDisplayState.Done),
        new(TerminalDisplayState.Idle),
    ];

    /// <summary>True when any program reported a status: the section shows only then.</summary>
    [ObservableProperty] private bool _hasAny;

    /// <summary>Regroups <paramref name="items"/> (already in list order). UI thread.</summary>
    public void Sync(IEnumerable<TerminalItemViewModel> items)
    {
        var all = items.ToList();
        foreach (var group in Groups)
        {
            var wanted = all.Where(i => i.State == group.State).ToList();
            group.Items.SyncTo(wanted);
            group.Header = $"{group.Title} {wanted.Count}";
            group.Count = wanted.Count;
            group.HasItems = wanted.Count > 0;
        }
        HasAny = Groups.Any(g => g.HasItems);
    }

    /// <summary>Re-says every shown row's age (the window's timer, UI thread).</summary>
    public void RefreshAges()
    {
        foreach (var group in Groups)
            foreach (var item in group.Items)
                item.RefreshAge();
    }
}
