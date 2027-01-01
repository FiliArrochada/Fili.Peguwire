using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// One computer's Board page (design 38 §5), read-only: each live agent with its state and its own task line, the
/// lead's lanes and queues, the next checks, what waits on the person (from the asks, never stored twice), and
/// the grants, framed as the lead's hearsay (§2.1). The agents' words are shown as written, never translated or
/// logged. Nothing here acts on an agent: <see cref="BoardAgentRow.Show"/> only goes to a terminal, as a notice does.
/// </summary>
public sealed partial class BoardViewModel : ObservableObject
{
    readonly Func<BoardDocument> _board;
    readonly Func<LeasesDocument> _leases;
    readonly Func<IReadOnlyList<TerminalItemViewModel>> _terminals;
    readonly TimeProvider _clock;
    readonly Func<TerminalItemViewModel, Task> _show;

    /// <param name="computer">The computer's name, for the title.</param>
    /// <param name="board">The board as last read (<see cref="BoardStore.Document"/>).</param>
    /// <param name="terminals">That computer's terminal rows, for names, states and asks.</param>
    /// <param name="show">Goes to a terminal, by the usual rules.</param>
    /// <param name="leases">The leases as last read (<see cref="LeasesStore.Document"/>), shown read-only (design 39 §2).</param>
    public BoardViewModel(string computer, Func<BoardDocument> board, Func<IReadOnlyList<TerminalItemViewModel>> terminals, TimeProvider clock,
        Func<TerminalItemViewModel, Task> show, Func<LeasesDocument>? leases = null)
    {
        Title = Fmt(Tr.Board_Title, computer);
        _board = board;
        _leases = leases ?? (() => LeasesDocument.Empty);
        _terminals = terminals;
        _clock = clock;
        _show = show;
        Refresh();
    }

    public string Title { get; }

    [ObservableProperty] private IReadOnlyList<BoardAgentRow> _agents = [];
    [ObservableProperty] private IReadOnlyList<BoardLaneRow> _lanes = [];
    [ObservableProperty] private IReadOnlyList<BoardCheckRow> _checks = [];
    [ObservableProperty] private IReadOnlyList<BoardWaitRow> _waits = [];
    [ObservableProperty] private IReadOnlyList<BoardGrantRow> _grants = [];
    [ObservableProperty] private IReadOnlyList<BoardLeaseRow> _leaseRows = [];

    /// <summary>"Lanes and checks written 15:04 by lead"; null while the lead has written nothing.</summary>
    [ObservableProperty] private string? _written;

    public bool HasLanes => Lanes.Count > 0;
    public bool HasChecks => Checks.Count > 0;
    public bool HasWaits => Waits.Count > 0;
    public bool HasGrants => Grants.Count > 0;
    public bool HasLeases => LeaseRows.Count > 0;
    public bool HasWritten => Written is not null;

    /// <summary>Reads the board and the terminals again: on a board change, and when the terminals change.</summary>
    public void Refresh()
    {
        var board = _board();
        var items = _terminals();
        var live = items.Where(i => !i.IsEnded).ToList();
        var now = _clock.GetUtcNow().ToUnixTimeMilliseconds();
        string When(long at) => AgentTexts.When(DateTimeOffset.FromUnixTimeMilliseconds(at), _clock);
        TerminalItemViewModel? HolderOf(string role) => live.FirstOrDefault(i => i.Role == role);

        // A role or an address, as mail's "to": the live terminal's name, or why no one is there.
        string Holder(string? who) => who switch
        {
            null => Tr.Board_NoOne,
            _ when items.FirstOrDefault(i => i.Address == who) is { } at => at.IsEnded ? Fmt(Tr.Board_HolderEnded, at.Title) : at.Title,
            _ when HolderOf(who) is { } held => Fmt(Tr.Board_RoleHeldBy, who, held.Title),
            _ => Fmt(Tr.Board_RoleUnheld, who),
        };
        string NameOf(string who) =>
            items.FirstOrDefault(i => i.Address == who)?.Title ?? HolderOf(who)?.Title ?? who;

        Agents = live.Select(i => new BoardAgentRow(i, board.Tasks.GetValueOrDefault(i.Address)?.Text, _show)).ToList();
        // Each item with its id, and blocked or what it waits on beside its queued or given (design 40 §2); each lane's done count.
        var numbered = board.Numbered();
        string Blocking(BoardItem item) => numbered.WaitsOn(item) is { Count: > 0 } waits
            ? " · " + Fmt(Tr.Pasture_WorkWaits, string.Join(", ", waits.Select(w => $"#{w}")))
            : item.Blocked ? " · " + Tr.Pasture_WorkBlocked : "";
        Lanes = numbered.Lanes.Select(l => new BoardLaneRow(l.Name,
            Holder(l.Holder) + (l.Done > 0 ? " · " + Fmt(Tr.Pasture_WorkDone, l.Done) : ""),
            l.Queue.Select((item, n) => new BoardItemRow(n + 1, $"#{item.Id} {item.Text}",
                (item.GivenTo is { } to ? Fmt(Tr.Board_GivenTo, NameOf(to))
                : item.For is { } f ? Fmt(Tr.Board_QueuedFor, NameOf(f))
                : Tr.Board_Queued) + Blocking(item))).ToList())).ToList();
        Checks = board.Schedule.OrderBy(c => c.Due)
            .Select(c => new BoardCheckRow(c.Text, c.Due <= now ? Tr.Board_DueNow : Fmt(Tr.Board_DueAt, When(c.Due)), c.Due <= now)).ToList();
        Waits = live.Select(i => (Item: i, Text: i.AskWaiting switch
            {
                "look" => Fmt(Tr.Ask_Title, i.Title),
                "command" => Fmt(Tr.Ask_CommandTitle, i.Title),
                "question" => Fmt(Tr.Ask_QuestionTitle, i.Title),
                "link" => Fmt(Tr.Companion_AsksLink, i.Title),
                _ => null,
            }))
            .Where(w => w.Text is not null).Select(w => new BoardWaitRow(w.Item, w.Text!, _show)).ToList();
        // An ended grant is shown dimmed for a day, then left out until the next write drops it (§2.1).
        Grants = board.Grants.Where(g => now - g.Until < (long)BoardDocument.EndedGrantKept.TotalMilliseconds)
            .Select(g => new BoardGrantRow(Holder(g.To), g.Words, g.Until <= now ? Fmt(Tr.Board_GrantEnded, When(g.Until)) : Fmt(Tr.Board_GrantUntil, When(g.Until)), g.Until <= now))
            .ToList();
        Written = board.By is { } by ? Fmt(Tr.Board_Written, When(board.At), NameOf(by)) : null;
        // Leases (design 39 §2): a holder that ended still holds until its time (C18), and is said to have ended;
        // a waiter that ended is left out, as the next write drops it.
        var leases = _leases();
        LeaseRows = leases.Leases.OrderBy(l => l.Key, StringComparer.Ordinal).Select(l =>
        {
            var holder = leases.HolderOf(l.Key, now) is not { } h ? Tr.Board_LeaseFree
                : items.FirstOrDefault(i => i.Address == h) is { IsEnded: false } at ? Fmt(Tr.Board_LeaseHeld, at.Title, When(l.Value.Until))
                : Fmt(Tr.Board_LeaseHeldEnded, items.FirstOrDefault(i => i.Address == h)?.Title ?? h, When(l.Value.Until));
            var waiting = l.Value.Queue.Select(w => live.FirstOrDefault(i => i.Address == w.Who)?.Title).OfType<string>().ToList();
            return new BoardLeaseRow(l.Key, holder, waiting.Count == 0 ? null : Fmt(Tr.Board_LeaseWaiting, string.Join(", ", waiting)));
        }).ToList();
        OnPropertyChanged(nameof(HasLeases));
        OnPropertyChanged(nameof(HasLanes));
        OnPropertyChanged(nameof(HasChecks));
        OnPropertyChanged(nameof(HasWaits));
        OnPropertyChanged(nameof(HasGrants));
        OnPropertyChanged(nameof(HasWritten));
    }
}

/// <summary>A live agent: its row (for the state picture), its name and its own task line.</summary>
public sealed class BoardAgentRow(TerminalItemViewModel item, string? task, Func<TerminalItemViewModel, Task> show)
{
    public TerminalItemViewModel Item { get; } = item;
    public string Name => Item.Title;
    public bool HasTask { get; } = task is not null;
    public string Task { get; } = task ?? Tr.Board_NoTask;
    /// <summary>The Show button's tooltip and spoken name: whose terminal it shows.</summary>
    public string ShowName => Fmt(Tr.Board_ShowAgent, Item.Title);
    public IAsyncRelayCommand Show { get; } = new AsyncRelayCommand(() => show(item));
}

public sealed record BoardLaneRow(string Name, string Holder, IReadOnlyList<BoardItemRow> Items);

public sealed record BoardItemRow(int Number, string Text, string State);

public sealed record BoardCheckRow(string Text, string Due, bool IsDue);

/// <summary>Something an agent asks of the person, with a way to its terminal.</summary>
public sealed class BoardWaitRow(TerminalItemViewModel item, string text, Func<TerminalItemViewModel, Task> show)
{
    public string Text { get; } = text;
    /// <summary>The Show button's tooltip and spoken name: whose terminal it shows.</summary>
    public string ShowName => Fmt(Tr.Board_ShowAgent, item.Title);
    public IAsyncRelayCommand Show { get; } = new AsyncRelayCommand(() => show(item));
}

/// <summary>A grant as the lead wrote it: to whom, the person's words as the lead heard them, until when.</summary>
public sealed record BoardGrantRow(string To, string Words, string Until, bool Ended);

/// <summary>A lease: its name as the agents chose it, who holds it until when (or free), and who waits, in order.</summary>
public sealed record BoardLeaseRow(string Name, string Holder, string? Waiting)
{
    public bool HasWaiting => Waiting is not null;
}
