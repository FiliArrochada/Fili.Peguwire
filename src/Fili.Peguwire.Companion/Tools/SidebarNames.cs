using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Fili.Peguwire.Companion.Tools;

/// <summary>
/// The names the sidebar shows, which a brain never sees (FR-30: the core's name may be an agent's), matched to the
/// names it does (D77). <see cref="Named"/> tells a brain which terminal the person's own words name, using only the
/// words the person typed; <see cref="Shown"/> puts the sidebar's name beside "terminal n" in an answer, on screen only.
/// </summary>
public static class SidebarNames
{
    /// <summary>The shortest name matched in the person's words: shorter ones are ordinary words too often.</summary>
    public const int Shortest = 3;

    /// <summary>The most lines <see cref="Named"/> gives.</summary>
    public const int Most = 5;

    /// <summary>
    /// The name the sidebar shows for <paramref name="t"/> (the person's layout name, else the core's), when it differs
    /// from what a brain sees (<see cref="SafeText.NameOf"/>) and passes the character rule; null otherwise.
    /// </summary>
    public static string? Seen(TerminalSnapshot t)
    {
        var shown = (t.LayoutName is { Length: > 0 } layout ? layout : t.CoreName)?.Normalize(NormalizationForm.FormC).Trim();
        if (shown is not { Length: > 0 } || shown.Length > SafeText.NameCap || !SafeText.Passes(shown))
            return null;
        return string.Equals(shown, SafeText.NameOf(t), StringComparison.Ordinal) ? null : shown;
    }

    /// <summary>
    /// One line for each sidebar name the person's <paramref name="words"/> hold as a whole word (any case), saying what a
    /// brain calls that terminal. The quoted name is the person's own typing, never the sidebar's text.
    /// </summary>
    public static IReadOnlyList<string> Named(string words, IReadOnlyList<TerminalSnapshot> terminals)
    {
        var lines = new List<string>();
        var computers = terminals.Select(t => t.Computer).Distinct(StringComparer.Ordinal).Count();
        foreach (var group in terminals.Select(t => (Terminal: t, Seen: Seen(t)))
                     .Where(x => x.Seen is { Length: >= Shortest })
                     .GroupBy(x => x.Seen!, StringComparer.OrdinalIgnoreCase))
        {
            if (lines.Count == Most)
                break;
            if (WholeWord(group.Key).Match(words) is not { Success: true } match)
                continue;
            var named = group.Select(x => Called(x.Terminal, computers > 1)).ToList();
            lines.Add(named.Count == 1
                ? $"\"{match.Value}\" is {named[0]}."
                : $"\"{match.Value}\" names several terminals: {string.Join("; ", named)}.");
        }
        return lines;
    }

    static string Called(TerminalSnapshot t, bool computerToo) =>
        $"{SafeText.NameOf(t)} (terminal id {t.Address}{(computerToo ? $", computer {t.Computer}" : "")})";

    static Regex WholeWord(string name) =>
        new($@"(?<![\p{{L}}\p{{N}}_-]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}_-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly Regex Numbered = new(@"(?<![\p{L}\p{N}_-])([Tt]erminal) (\d{1,9})(?![\p{L}\p{N}_-])", RegexOptions.CultureInvariant);

    /// <summary>
    /// <paramref name="answer"/> with the sidebar's name before each "terminal n" that names exactly one terminal with a
    /// sidebar name of its own ("build-watch (terminal 35)"): for the person's eyes, never sent or stored.
    /// </summary>
    public static string Shown(string answer, IReadOnlyList<TerminalSnapshot> terminals)
    {
        if (answer.Length == 0 || terminals.Count == 0)
            return answer;
        return Numbered.Replace(answer, m =>
        {
            var number = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            var matching = terminals.Where(t => t.Number == number).Take(2).ToList();
            if (matching is not [var only] || Seen(only) is not { } seen || SafeText.NameOf(only) != $"terminal {number}")
                return m.Value;
            var before = answer[Math.Max(0, m.Index - seen.Length - 4)..m.Index];
            return before.Contains(seen, StringComparison.OrdinalIgnoreCase) ? m.Value : $"{seen} ({m.Value})";
        });
    }
}
