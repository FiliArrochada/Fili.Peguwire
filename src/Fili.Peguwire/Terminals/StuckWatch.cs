namespace Fili.Peguwire.Terminals;

/// <summary>
/// Tells when an agent comes to look stuck (design 27, D28: <see cref="TerminalItemViewModel.MayBeStuck"/>),
/// each time it is seen happening, as <see cref="SharedTreeWatch"/> does: what was so at the first look,
/// opening the app or a computer coming back, is not announced. One already announced is not again until
/// it stops looking so (its turn ended, or a new one began) and comes to again.
/// </summary>
public sealed class StuckWatch
{
    HashSet<string>? _stuck;

    /// <summary>The terminals (key, title) that came to look stuck since the last call; none at the first.</summary>
    public IReadOnlyList<(string Key, string Title)> Started(IEnumerable<(string Key, string Title)> stuck)
    {
        var now = stuck.ToList();
        var seen = _stuck;
        _stuck = now.Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        return seen is null ? [] : [.. now.Where(s => !seen.Contains(s.Key))];
    }
}
