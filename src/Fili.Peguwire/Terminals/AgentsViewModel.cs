using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Common;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// An agent's account near or at its usage limit (design 22 D21 step 4), as the status bar says it:
/// <paramref name="Text"/> short ("claude 5h 84% · 1h12m left", "claude limited · until 15:00"),
/// <paramref name="Spoken"/> every window and the sessions a fresh start would shrink, for its tooltip
/// and a screen reader; <paramref name="Row"/> the terminal whose report it comes from, whose details a
/// click opens. Two are the same when they say the same.
/// </summary>
public sealed record UsageWarning(string Text, string Spoken, bool Limited, TerminalItemViewModel Row)
{
    public bool Near => !Limited;

    public bool Equals(UsageWarning? other) => other is not null && Text == other.Text && Spoken == other.Spoken && Limited == other.Limited;

    public override int GetHashCode() => HashCode.Combine(Text, Spoken, Limited);
}

/// <summary>A share's colour band (<see cref="AgentTexts.Band"/>): green, yellow, red.</summary>
public enum QuotaBand { Low, Mid, High }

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
    /// The status bar's usage warnings (design 22 D21 step 4): one per agent whose account is at
    /// <see cref="AgentTexts.HighAt"/>% of a window or stopped on a limit, from its newest report;
    /// nothing at all otherwise (owner, 2026-11-30: a line always on was clutter). The core says nothing
    /// of accounts, so one per agent stands for its account. Every window stays in Agent details.
    /// </summary>
    [ObservableProperty] private IReadOnlyList<UsageWarning> _warnings = [];

    /// <summary>Where a long window's day of pace is kept (design 34); null: the window's average, as before.</summary>
    public UsagePace? Pace { get; set; }
    [ObservableProperty] private bool _hasWarnings;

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
        _last = all;
        SyncWarnings(all);
    }

    /// <summary>The rows of the last sync: the timer says the warnings' time left again from them.</summary>
    IReadOnlyList<TerminalItemViewModel> _last = [];

    void SyncWarnings(IReadOnlyList<TerminalItemViewModel> items)
    {
        var warnings = items
            .Where(i => i.Agent is { } r && r.Limits.Count > 0)
            .GroupBy(i => i.Agent!.Agent, StringComparer.Ordinal)
            .Select(g => g.MaxBy(i => (i.Agent!.At ?? DateTimeOffset.MinValue, i.Agent!.Seq))!)
            .OrderBy(i => i.Agent!.Agent, StringComparer.Ordinal)
            .Select(i =>
            {
                // The sessions of that agent offering a fresh start, the most re-read first: where the quota goes.
                var fresh = items.Where(o => o.HasFreshCue && o.Agent!.Agent == i.Agent!.Agent)
                    .OrderByDescending(o => o.Agent!.ContextUsed ?? 0).Select(o => o.Title).ToList();
                var agent = i.Agent!.Agent;
                Pace?.Saw(i.Agent!);
                return AgentTexts.UsageWarning(i.Agent!, _clock, fresh, Pace is { } pace ? (l, at) => pace.DayAgo(agent, l, at) : null) is { } w
                    ? new UsageWarning(w.Text, w.Spoken, w.Limited, i) : null;
            })
            .OfType<UsageWarning>()
            .ToList();
        if (!warnings.SequenceEqual(Warnings))
            Warnings = warnings;
        HasWarnings = warnings.Count > 0;
    }

    /// <summary>Re-says every shown row's age and the warnings' time left (the window's timer, UI thread).</summary>
    public void RefreshAges()
    {
        foreach (var group in Groups)
            foreach (var item in group.Items)
                item.RefreshAge();
        SyncWarnings(_last);
    }
}
