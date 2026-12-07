using System.Globalization;
using System.Text;

namespace Fili.Peguwire.Companion.Tools;

/// <summary>
/// The character rule (FR-30, FR-6): letters, marks, digits, punctuation, symbols and ordinary spaces
/// only, normalised (NFC). No control, escape, format (zero-width, bidirectional, tag), private-use or
/// unassigned characters, no line break, so no bracketed-paste end either (it starts with ESC).
/// </summary>
public static class SafeText
{
    /// <summary>The most characters a name in a tool result keeps (FR-30, provisional).</summary>
    public const int NameCap = 64;

    /// <summary>True when every character of <paramref name="text"/> passes the rule.</summary>
    public static bool Passes(string text)
    {
        for (var i = 0; i < text.Length;)
        {
            if (!Rune.TryGetRuneAt(text, i, out var rune))
                return false; // a lone surrogate
            if (!Allowed(Rune.GetUnicodeCategory(rune), rune))
                return false;
            i += rune.Utf16SequenceLength;
        }
        return true;
    }

    static bool Allowed(UnicodeCategory c, Rune r) => c switch
    {
        UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter => true,
        UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark => true,
        UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber => true,
        UnicodeCategory.ConnectorPunctuation or UnicodeCategory.DashPunctuation or UnicodeCategory.OpenPunctuation
            or UnicodeCategory.ClosePunctuation or UnicodeCategory.InitialQuotePunctuation
            or UnicodeCategory.FinalQuotePunctuation or UnicodeCategory.OtherPunctuation => true,
        UnicodeCategory.MathSymbol or UnicodeCategory.CurrencySymbol or UnicodeCategory.ModifierSymbol
            or UnicodeCategory.OtherSymbol => true,
        // Ordinary spaces only: U+0020 and the no-break spaces French punctuation uses.
        UnicodeCategory.SpaceSeparator => r.Value is 0x20 or 0xA0 or 0x202F,
        _ => false, // Control, Format, LineSeparator, ParagraphSeparator, Surrogate, PrivateUse, OtherNotAssigned
    };

    /// <summary>
    /// The name a brain sees for a terminal (FR-30): the person's layout name, else the sheep's name they
    /// gave, else "terminal n". Never the core's name. A name failing the rule is skipped for the next; the
    /// one used is normalised and cut to <see cref="NameCap"/> characters at a whole text element.
    /// </summary>
    public static string NameOf(TerminalSnapshot t)
    {
        foreach (var candidate in new[] { t.LayoutName, t.SheepName })
            if (Clean(candidate) is { } name)
                return name;
        return $"terminal {t.Number}";
    }

    static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var normal = text.Normalize(NormalizationForm.FormC).Trim();
        if (normal.Length == 0 || !Passes(normal))
            return null;
        return Cap(normal, NameCap);
    }

    /// <summary><paramref name="text"/> cut to at most <paramref name="max"/> UTF-16 units, never inside a text element.</summary>
    public static string Cap(string text, int max)
    {
        if (text.Length <= max)
            return text;
        var e = StringInfo.GetTextElementEnumerator(text);
        var end = 0;
        while (e.MoveNext() && e.ElementIndex + ((string)e.Current).Length <= max)
            end = e.ElementIndex + ((string)e.Current).Length;
        return text[..end];
    }
}
