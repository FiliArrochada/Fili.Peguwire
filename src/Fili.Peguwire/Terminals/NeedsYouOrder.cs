namespace Fili.Peguwire.Terminals;

/// <summary>
/// The order in which terminals that need the person are taken: the one that has waited longest first.
/// The Pasture's sheepdog sits by the first (design 23 §D) and <i>Next needing you</i> visits them in this
/// order, so the two always agree.
/// </summary>
public static class NeedsYouOrder
{
    /// <summary>
    /// The items that need the person, longest wait first. A wait of unknown length counts as the shortest
    /// (it is not known to be long); ties keep the order given (the sidebar's), so nothing hops.
    /// </summary>
    public static IReadOnlyList<T> LongestWaitFirst<T>(IEnumerable<T> items, Func<T, TerminalItemViewModel> item) =>
        [.. items.Where(i => item(i).State == TerminalDisplayState.NeedsYou)
            .OrderBy(i => item(i).StateSince ?? DateTimeOffset.MaxValue)];

    /// <inheritdoc cref="LongestWaitFirst{T}(IEnumerable{T}, Func{T, TerminalItemViewModel})"/>
    public static IReadOnlyList<TerminalItemViewModel> LongestWaitFirst(IEnumerable<TerminalItemViewModel> items) =>
        LongestWaitFirst(items, i => i);
}
