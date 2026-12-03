namespace Fili.Peguwire.Terminals;

/// <summary>
/// Live agents whose edits land in the same working tree (design 26, D27): on one computer, two or more
/// reporting the same <see cref="AgentReport.Workplace"/>. Their edits can overwrite each other; nothing
/// here says they did (nothing records which files an agent touched).
/// </summary>
public static class SharedTrees
{
    /// <summary>One live agent: its key (unique across computers), title, agent, computer, where it works and whether it works now.</summary>
    public sealed record Member(string Key, string Title, string Agent, string Computer, string Workplace, bool Working);

    /// <summary>Whom a member shares its working tree with, and whether it and one of them are working at once.</summary>
    public sealed record Share(IReadOnlyList<Member> Others, bool BothWorking);

    /// <summary>Every member that shares its working tree, by key; one alone in its tree is not listed.</summary>
    public static IReadOnlyDictionary<string, Share> Of(IEnumerable<Member> members)
    {
        var shares = new Dictionary<string, Share>();
        foreach (var group in members.GroupBy(m => (m.Computer, m.Workplace)).Where(g => g.Count() > 1))
            foreach (var m in group)
            {
                var others = group.Where(o => o.Key != m.Key).OrderBy(o => o.Title, StringComparer.CurrentCulture).ToList();
                shares[m.Key] = new Share(others, m.Working && others.Any(o => o.Working));
            }
        return shares;
    }

    /// <summary>The members of <paramref name="item"/>'s list, or none: only a live terminal whose agent said where it works.</summary>
    public static Member? MemberOf(TerminalItemViewModel item, string computer) =>
        item is { IsEnded: false, Agent: { Workplace: { } where } agent }
            ? new Member($"{computer}/{item.Address}", item.Title, agent.Agent, computer, where, item.State == TerminalDisplayState.Working)
            : null;
}

/// <summary>
/// Tells when agents in one working tree start working at once, each time it is seen happening (as
/// <see cref="AgentAlertWatch"/> does): what was so at the first look, opening the app or a computer
/// coming back, is not announced. A group already announced is not again until it stops and starts.
/// </summary>
public sealed class SharedTreeWatch
{
    HashSet<string>? _working;

    /// <summary>Groups (two or more, by title) that began working at once since the last call; none at the first.</summary>
    public IReadOnlyList<IReadOnlyList<SharedTrees.Member>> Started(IEnumerable<SharedTrees.Member> members)
    {
        var groups = members.Where(m => m.Working).GroupBy(m => (m.Computer, m.Workplace)).Where(g => g.Count() > 1)
            .Select(g => g.OrderBy(m => m.Title, StringComparer.CurrentCulture).ToList()).ToList();
        var now = groups.Select(g => string.Join("|", g.Select(m => m.Key).Order(StringComparer.Ordinal))).ToHashSet();
        var seen = _working;
        _working = now;
        if (seen is null)
            return [];
        return [.. groups.Where(g => !seen.Contains(string.Join("|", g.Select(m => m.Key).Order(StringComparer.Ordinal))))];
    }
}
