using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// One queue item on a farm's field (design 40 §4): its id, lane and words as the agents wrote them, its state as read
/// now, who it was given to (by name), and the ids it still waits on.
/// </summary>
public sealed record WorkPlot(int Id, string Lane, string Text, BoardItemState State, string? GivenTo, IReadOnlyList<int> WaitsOn)
{
    /// <summary>Its state in words, as the card, the tooltip and a screen reader say it.</summary>
    public string StateText => State switch
    {
        BoardItemState.Given => Fmt(Tr.Board_GivenTo, GivenTo ?? ""),
        BoardItemState.Blocked => WaitsOn.Count > 0 ? Fmt(Tr.Pasture_WorkWaits, string.Join(", ", WaitsOn.Select(w => $"#{w}"))) : Tr.Pasture_WorkBlocked,
        _ => Tr.Pasture_WorkReady,
    };

    /// <summary>What a new agent started on it is given as its task: the item framed by its place on the board.</summary>
    public string Task => Fmt(Tr.Pasture_WorkTask, Id, Lane, Text);
}

/// <summary>A lane on a farm's field: its name, its items in queue order, and how many it has had done.</summary>
public sealed record WorkLane(string Name, IReadOnlyList<WorkPlot> Plots, int Done);

/// <summary>
/// The work a farm's field shows (design 40, D125): the lead's queue on that computer's board, read only. Pure, so the
/// view draws it and tests check it without Avalonia. A sheep's state never comes from here (ADR-0007).
/// </summary>
public static class PastureWork
{
    /// <summary>
    /// The lanes with something to show (an item, or items done), each item's state and waits from the board, and who it
    /// was given to by name (<paramref name="nameOf"/>: an address or a role, as the Board page resolves it).
    /// </summary>
    public static IReadOnlyList<WorkLane> Of(BoardDocument board, Func<string, string> nameOf)
    {
        var numbered = board.Numbered();
        return numbered.Lanes
            .Where(l => l.Queue.Count > 0 || l.Done > 0)
            .Select(l => new WorkLane(l.Name, l.Queue.Select(i => new WorkPlot(i.Id, l.Name, i.Text, numbered.StateOf(i),
                i.GivenTo is { } to ? nameOf(to) : null, numbered.WaitsOn(i))).ToList(), l.Done))
            .ToList();
    }

    /// <summary>
    /// The field shows only while the farm has a flock (D125: "Only with a flock"): the person's view of the work is
    /// beside the agents doing it, never a list of its own.
    /// </summary>
    public static IReadOnlyList<WorkLane> Shown(BoardDocument board, bool hasSheep, Func<string, string> nameOf) =>
        hasSheep ? Of(board, nameOf) : [];

    /// <summary>
    /// A name for <paramref name="who"/> among <paramref name="items"/>: the terminal's title when it is an address, the live
    /// holder's title when it is a role, else as written.
    /// </summary>
    public static string NameIn(IReadOnlyList<TerminalItemViewModel> items, string who) =>
        items.FirstOrDefault(i => i.Address == who)?.Title
        ?? items.FirstOrDefault(i => !i.IsEnded && i.Role == who)?.Title
        ?? who;

    /// <summary>The folder a new agent on the work starts in: the lead's, when it is live and known; else null.</summary>
    public static string? LeadFolder(IReadOnlyList<TerminalItemViewModel> items) =>
        TerminalRoles.Holder(items, BoardDocument.LeadRole, i => i.Terminal.Labels, i => !i.IsEnded, i => i.Address)?.Terminal.Cwd is { Length: > 0 } cwd ? cwd : null;
}
