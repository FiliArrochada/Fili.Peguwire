using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>One agent's usage windows: <paramref name="Text"/> short on screen, <paramref name="Spoken"/> with reset times for the tooltip and a screen reader.</summary>
public sealed record QuotaLine(string Text, string Spoken);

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
public sealed partial class AgentsViewModel(TimeProvider? clock = null) : ObservableObject
{
    readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>
    /// The sidebar's usage-limits line (docs/design/22 §J): one per agent whose report carries usage
    /// windows, from its newest report. Hidden while none does. The core says nothing of accounts, so
    /// one line per agent stands for its account.
    /// </summary>
    [ObservableProperty] private IReadOnlyList<QuotaLine> _quotas = [];
    [ObservableProperty] private bool _hasQuotas;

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
        SyncQuotas(all);
    }

    void SyncQuotas(IEnumerable<TerminalItemViewModel> items)
    {
        var quotas = items
            .Select(i => i.Agent)
            .OfType<AgentReport>()
            .Where(r => r.Limits.Any(l => l.Percent is not null))
            .GroupBy(r => r.Agent, StringComparer.Ordinal)
            .Select(g => g.MaxBy(r => (r.At ?? DateTimeOffset.MinValue, r.Seq))!)
            .OrderBy(r => r.Agent, StringComparer.Ordinal)
            .Select(r => new QuotaLine(AgentTexts.QuotaLine(r), AgentTexts.QuotaSpoken(r, _clock)))
            .ToList();
        if (!quotas.SequenceEqual(Quotas))
            Quotas = quotas;
        HasQuotas = quotas.Count > 0;
    }

    /// <summary>Re-says every shown row's age (the window's timer, UI thread).</summary>
    public void RefreshAges()
    {
        foreach (var group in Groups)
            foreach (var item in group.Items)
                item.RefreshAge();
    }
}
