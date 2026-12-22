using System.Text;

namespace Fili.Peguwire.Companion;

/// <summary>How a piece of an answer is set: bold, italic, code, or a mix of the first two.</summary>
[Flags]
public enum AnswerStyle
{
    None = 0,
    Bold = 1,
    Italic = 2,
    Code = 4,
}

/// <summary>A run of an answer's text in one style.</summary>
public sealed record AnswerSpan(string Text, AnswerStyle Style);

/// <summary>One line of an answer: a list item's marker and depth (none for a plain line), then its spans.</summary>
public sealed record AnswerLine(string? Marker, int Depth, IReadOnlyList<AnswerSpan> Spans)
{
    /// <summary>The line as read aloud and copied: its marker, then its words, with no Markdown mark.</summary>
    public string Plain => (Marker is null ? "" : new string(' ', Depth * 2) + Marker + " ") + string.Concat(Spans.Select(s => s.Text));
}

/// <summary>
/// The small Markdown subset a brain's answer is shown with (owner, D97): bold, italics, inline code and lists. Anything
/// else stays as written, a link's text and address included, which is never made something that opens. A mark with
/// no partner is text. Pure, so the panel and the tests read the same answer.
/// </summary>
public static class AnswerMarkdown
{
    /// <summary>The deepest list level shown indented; a deeper item stays at this depth.</summary>
    public const int MaxDepth = 4;

    public static IReadOnlyList<AnswerLine> Parse(string? text) =>
        (text ?? "").Replace("\r\n", "\n").Split('\n').Select(Line).ToList();

    /// <summary>The whole answer without marks: what a screen reader says.</summary>
    public static string Plain(string? text) => string.Join("\n", Parse(text).Select(l => l.Plain));

    static AnswerLine Line(string raw)
    {
        var spaces = raw.Length - raw.TrimStart(' ').Length;
        var rest = raw[spaces..];
        if (rest.Length >= 2 && rest[0] is '-' or '*' or '+' && rest[1] == ' ')
            return new AnswerLine("•", Math.Min(spaces / 2, MaxDepth), Inline(rest[2..]));
        var digits = 0;
        while (digits < rest.Length && digits < 3 && char.IsAsciiDigit(rest[digits]))
            digits++;
        if (digits > 0 && rest.Length > digits + 1 && rest[digits] is '.' or ')' && rest[digits + 1] == ' ')
            return new AnswerLine(rest[..(digits + 1)], Math.Min(spaces / 2, MaxDepth), Inline(rest[(digits + 2)..]));
        return new AnswerLine(null, 0, Inline(raw));
    }

    /// <summary>A line's spans; neighbours in the same style are one span.</summary>
    public static IReadOnlyList<AnswerSpan> Inline(string text)
    {
        var spans = new List<AnswerSpan>();
        Read(text, AnswerStyle.None, spans);
        var merged = new List<AnswerSpan>();
        foreach (var span in spans.Where(s => s.Text.Length > 0))
        {
            if (merged.Count > 0 && merged[^1].Style == span.Style)
                merged[^1] = merged[^1] with { Text = merged[^1].Text + span.Text };
            else
                merged.Add(span);
        }
        return merged;
    }

    static void Read(string s, AnswerStyle style, List<AnswerSpan> into)
    {
        var plain = new StringBuilder();
        void Flush()
        {
            if (plain.Length > 0)
                into.Add(new AnswerSpan(plain.ToString(), style));
            plain.Clear();
        }

        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '\\' && i + 1 < s.Length && s[i + 1] is '*' or '_' or '`' or '\\')
            {
                plain.Append(s[++i]);
                continue;
            }
            if (c == '`' && s.IndexOf('`', i + 1) is var close and > 0 && close > i + 1)
            {
                Flush();
                into.Add(new AnswerSpan(s[(i + 1)..close], style | AnswerStyle.Code));
                i = close;
                continue;
            }
            if (c is '*' or '_')
            {
                var mark = i + 1 < s.Length && s[i + 1] == c ? new string(c, 2) : c.ToString();
                var adds = mark.Length == 2 ? AnswerStyle.Bold : AnswerStyle.Italic;
                if (Closing(s, i, mark) is { } end)
                {
                    Flush();
                    Read(s[(i + mark.Length)..end], style | adds, into);
                    i = end + mark.Length - 1;
                    continue;
                }
            }
            plain.Append(c);
        }
        Flush();
    }

    /// <summary>
    /// Where <paramref name="mark"/> opened at <paramref name="at"/> closes, or null: the text between is not empty and
    /// neither starts nor ends with a space; an underscore only opens and closes beside a non-letter, so snake_case
    /// stays as written.
    /// </summary>
    static int? Closing(string s, int at, string mark)
    {
        var start = at + mark.Length;
        if (start >= s.Length || s[start] == ' ')
            return null;
        if (mark[0] == '_' && at > 0 && char.IsLetterOrDigit(s[at - 1]))
            return null;
        for (var end = s.IndexOf(mark, start + 1, StringComparison.Ordinal); end > 0; end = s.IndexOf(mark, end + 1, StringComparison.Ordinal))
        {
            // A single mark is not half of a double one.
            if (mark.Length == 1 && ((end + 1 < s.Length && s[end + 1] == mark[0]) || s[end - 1] == mark[0]))
                continue;
            if (s[end - 1] == ' ')
                continue;
            if (mark[0] == '_' && end + mark.Length < s.Length && char.IsLetterOrDigit(s[end + mark.Length]))
                continue;
            return end;
        }
        return null;
    }
}
