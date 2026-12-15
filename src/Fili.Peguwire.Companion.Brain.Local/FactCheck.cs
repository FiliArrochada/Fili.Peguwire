using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Fili.Peguwire.Companion.Brain.Local;

/// <summary>What the fact check found: whether the answer may be shown, and the kinds of what it could not trace.</summary>
/// <param name="Offending">Each untraced item's kind ("clock", "number", "name"), never its value: logs and records keep no words.</param>
public sealed record FactVerdict(bool Passed, IReadOnlyList<string> Offending);

/// <summary>
/// BR6's fact check (D55, D56; ADR-0032): every clock time, number and known name in an answer must come from this
/// turn's tool results or the person's own words, before the person sees it. Derived forms count: Unix-ms times as
/// clock times and as minutes, hours or days from now; <c>waitingSeconds</c> as minutes; <c>minutes</c> as hours or
/// days; <c>percentUsed</c> as what is left; any number rounded, floored or ceiled. A small whole number with no unit of time or percent after it may
/// also be a count of the items returned. It does not see number words ("two") or a name no terminal, agent or
/// computer on this device has: those are its stated limits.
/// </summary>
public static partial class FactCheck
{
    [GeneratedRegex(@"\b(\d{1,2})\s?(?:[:h]|\s?heures?\s?)(\d{2})\s*(am|pm|a\.m\.|p\.m\.)?", RegexOptions.IgnoreCase)]
    private static partial Regex ClockPattern();

    [GeneratedRegex(@"(?<![\w.,])(\d+(?:[.,]\d+)?)(?![\w])\s*(%|\w+)?", RegexOptions.IgnoreCase)]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"^\d{2}:\d{2}$")]
    private static partial Regex ClockValue();

    /// <summary>Words after a number that make it an amount of time or a share, never a count of items.</summary>
    static readonly HashSet<string> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        "%", "percent", "por", "pour", "pct",
        "s", "sec", "secs", "second", "seconds", "segundo", "segundos", "seconde", "secondes",
        "min", "mins", "minute", "minutes", "minuto", "minutos",
        "h", "hr", "hrs", "hour", "hours", "hora", "horas", "heure", "heures",
        "day", "days", "dia", "dias", "día", "días", "jour", "jours",
    };

    /// <param name="answer">The brain's words for the person.</param>
    /// <param name="words">The person's own words this turn.</param>
    /// <param name="results">This turn's tool results, as the brain read them.</param>
    /// <param name="vocabulary">Every name a person could see on this device: terminals, agents, computers.</param>
    /// <param name="now">The tools' clock (Unix ms).</param>
    /// <param name="zone">The zone clock times are said in; null: this device's.</param>
    public static FactVerdict Check(string answer, string words, IEnumerable<string> results, IEnumerable<string> vocabulary, long now, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        var numbers = new HashSet<decimal>();
        var clocks = new HashSet<string>(StringComparer.Ordinal);
        var seen = new StringBuilder();
        var counts = 0;
        foreach (var result in results)
        {
            JsonNode? node;
            try
            {
                node = JsonNode.Parse(result);
            }
            catch (JsonException)
            {
                continue; // a result that is not JSON names nothing the answer may repeat
            }
            Collect(node, null, numbers, clocks, seen, now, zone, ref counts);
        }
        foreach (Match m in NumberPattern().Matches(words))
            if (Number(m.Groups[1].Value) is { } n)
                numbers.Add(n);

        var offending = new List<string>();
        foreach (Match m in ClockPattern().Matches(answer))
        {
            var hour = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var half = m.Groups[3].Value.ToLowerInvariant();
            if (half.StartsWith('p') && hour < 12)
                hour += 12;
            if (half.StartsWith('a') && hour == 12)
                hour = 0;
            if (!clocks.Contains($"{hour:00}:{m.Groups[2].Value}"))
                offending.Add("clock");
        }
        foreach (Match m in NumberPattern().Matches(ClockPattern().Replace(answer, " ")))
        {
            if (Number(m.Groups[1].Value) is not { } n || numbers.Any(x => Close(x, n)))
                continue;
            if (n == decimal.Floor(n) && n <= counts && !Units.Contains(m.Groups[2].Value))
                continue; // a count of the items returned
            offending.Add("number");
        }
        var traced = Fold(seen.Append(' ').Append(words).ToString());
        var folded = Fold(answer);
        foreach (var name in vocabulary.Where(v => v.Trim().Length > 0).Select(Fold).Distinct(StringComparer.Ordinal))
            if (Mentions(folded, name) && !Mentions(traced, name))
                offending.Add("name");
        return new FactVerdict(offending.Count == 0, offending);
    }

    static bool Mentions(string text, string name) => Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}_-]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}_-])");

    static bool Close(decimal known, decimal said) =>
        known == said || decimal.Round(known) == said || decimal.Floor(known) == said || decimal.Ceiling(known) == said || decimal.Round(known, 1) == said;

    static decimal? Number(string s) =>
        decimal.TryParse(s.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d) ? d : null;

    /// <summary>A Unix-ms time as a clock time in <paramref name="zone"/>, as <see cref="ClockFields"/> writes it.</summary>
    public static string Clock(long ms, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(ms), zone).ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Lower case without accents, for names.</summary>
    public static string Fold(string s)
    {
        var decomposed = s.Normalize(NormalizationForm.FormD);
        var b = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                b.Append(char.ToLowerInvariant(c));
        return b.ToString();
    }

    static void Collect(JsonNode? node, string? key, HashSet<decimal> numbers, HashSet<string> clocks, StringBuilder seen, long now, TimeZoneInfo zone, ref int counts)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var (k, v) in o)
                    Collect(v, k, numbers, clocks, seen, now, zone, ref counts);
                break;
            case JsonArray a:
                counts = Math.Max(counts, a.Count);
                foreach (var child in a)
                    Collect(child, key, numbers, clocks, seen, now, zone, ref counts);
                break;
            case JsonValue v when v.TryGetValue<string>(out var s):
                seen.Append(' ').Append(s);
                if (ClockValue().IsMatch(s))
                    clocks.Add(s);
                foreach (Match m in NumberPattern().Matches(s))
                    if (Number(m.Groups[1].Value) is { } n)
                        numbers.Add(n);
                break;
            case JsonValue v when v.TryGetValue<decimal>(out var d):
                numbers.Add(d);
                if (d > 1_000_000_000_000m && d < 100_000_000_000_000m)
                {
                    var ms = (long)d;
                    clocks.Add(Clock(ms, zone));
                    var minutes = Math.Abs(ms - now) / 60_000m;
                    foreach (var x in (decimal[])[minutes, minutes / 60, minutes / 1440])
                    {
                        numbers.Add(decimal.Floor(x));
                        numbers.Add(decimal.Round(x));
                        numbers.Add(decimal.Ceiling(x));
                    }
                }
                else if (key == "waitingSeconds")
                {
                    numbers.Add(decimal.Floor(d / 60));
                    numbers.Add(decimal.Round(d / 60));
                }
                else if (key == "minutes")
                {
                    numbers.Add(d / 60);
                    numbers.Add(d / 1440);
                }
                else if (key == "percentUsed")
                {
                    numbers.Add(100 - d); // what is left (S1: "65 % remaining" of 35 % used)
                }
                break;
        }
    }
}
