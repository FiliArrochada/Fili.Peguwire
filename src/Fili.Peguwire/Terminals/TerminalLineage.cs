using HerdrNet.Model;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// Which terminal started which (docs/design/22 MVP+1): Herdr Core records a terminal started from
/// another through <c>hc run</c> with that one's address as <c>parent</c>. Only what the core says,
/// never a guess from names, folders or processes. Pure, so a test can feed it terminals.
/// </summary>
public static class TerminalLineage
{
    /// <summary>One terminal's place: the terminal that started it, if listed, and those it started, by number.</summary>
    public sealed record Place(string? Parent, IReadOnlyList<string> Children);

    /// <summary>
    /// Every listed terminal that has a listed parent or children, by address. A parent the list does
    /// not hold (removed, or on a core this list does not show) is left out: nothing to name.
    /// </summary>
    public static IReadOnlyDictionary<string, Place> Of(IReadOnlyDictionary<string, Terminal> terminals)
    {
        var parents = new Dictionary<string, string>();
        foreach (var (address, terminal) in terminals)
        {
            if (ParentOf(address, terminal.Parent, terminals) is { } parent)
                parents[address] = parent;
        }
        var children = parents
            .GroupBy(p => p.Value, p => p.Key)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.OrderBy(TerminalDisplayRules.Number).ThenBy(a => a, StringComparer.Ordinal)]);
        var places = new Dictionary<string, Place>();
        foreach (var address in parents.Keys.Concat(children.Keys).Distinct())
            places[address] = new(parents.GetValueOrDefault(address), children.GetValueOrDefault(address) ?? []);
        return places;
    }

    /// <summary>
    /// The listed address <paramref name="parent"/> names. The core gives it as its own address
    /// (<c>t1</c>); a terminal listed as another machine's (<c>vm/t7</c>) has its parent on that machine.
    /// </summary>
    static string? ParentOf(string address, string? parent, IReadOnlyDictionary<string, Terminal> terminals)
    {
        if (parent is not { Length: > 0 })
            return null;
        // On that machine first: a bare t1 there is never this computer's t1.
        var slash = address.LastIndexOf('/');
        var found = slash > 0 && !parent.Contains('/') ? address[..(slash + 1)] + parent : parent;
        return found != address && terminals.ContainsKey(found) ? found : null;
    }
}
