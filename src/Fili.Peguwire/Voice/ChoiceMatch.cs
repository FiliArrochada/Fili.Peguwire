using System.Globalization;
using System.Text;

namespace Fili.Peguwire.Voice;

/// <summary>
/// A recogniser that takes no list of words (Android's) hears free text; this turns it into one of the fixed choices
/// or nothing (docs/design/29-companion/07: constrained recognition). Only a whole result that is a choice counts,
/// compared without case, accents or punctuation: "don't stop" is not "stop", and "yes, start it" is not "yes". The
/// results are tried best first, each only when its confidence is at the floor or the engine gave none.
/// </summary>
public static class ChoiceMatch
{
    /// <param name="confidences">
    /// Per result, 0–1; missing, or negative (Android's "not given"), means not given. All zero means not given too:
    /// some recognisers fill the array with zeros rather than leave it out, which would otherwise refuse every result.
    /// </param>
    public static string? Pick(IReadOnlyList<string> results, IReadOnlyList<float>? confidences, IReadOnlyList<string> choices, float floor)
    {
        if (confidences is not null && confidences.All(c => c == 0f))
            confidences = null;
        var folded = choices.Select(c => (Choice: c, Key: Fold(c))).Where(c => c.Key.Length > 0).ToList();
        for (var i = 0; i < results.Count; i++)
        {
            var confidence = confidences is not null && i < confidences.Count ? confidences[i] : -1f;
            if (confidence >= 0 && confidence < floor)
                continue;
            var heard = Fold(results[i]);
            if (folded.FirstOrDefault(c => c.Key == heard) is { Choice: not null } match)
                return match.Choice;
        }
        return null;
    }

    /// <summary>
    /// The choice in a recogniser's one result that gives no confidence (Whisper's). As <see cref="Pick"/>, and a
    /// phrase of three words or more may also be one letter off ("utilização em reposições" is "Utilização e
    /// reposições"; owner, 2026-12-16), when it is near exactly one choice. A short word must be exact: one letter
    /// there is another word.
    /// </summary>
    public static string? PickNear(string result, IReadOnlyList<string> choices)
    {
        if (Pick([result], null, choices, 0) is { } exact)
            return exact;
        var heard = Fold(result);
        var near = choices.Where(c => Fold(c) is var key && key.Count(x => x == ' ') >= 2 && OneLetterApart(key, heard)).Take(2).ToList();
        return near.Count == 1 ? near[0] : null;
    }

    /// <summary>One letter added, dropped or changed, and no more.</summary>
    static bool OneLetterApart(string a, string b)
    {
        if (a.Length > b.Length)
            (a, b) = (b, a);
        if (b.Length - a.Length > 1)
            return false;
        var i = 0;
        while (i < a.Length && a[i] == b[i])
            i++;
        return a.Length == b.Length ? string.CompareOrdinal(a, i + 1, b, i + 1, b.Length) == 0 : string.CompareOrdinal(a, i, b, i + 1, b.Length) == 0;
    }

    /// <summary>
    /// Why <see cref="Pick"/> took none of <paramref name="results"/>, for the log: a kind, never the words. The
    /// nearest miss wins: a choice heard below the floor, then a choice inside a longer result, then other words.
    /// </summary>
    public static NoChoice Why(IReadOnlyList<string> results, IReadOnlyList<float>? confidences, IReadOnlyList<string> choices, float floor)
    {
        if (results.Count == 0)
            return NoChoice.NoResults;
        if (confidences is not null && confidences.All(c => c == 0f))
            confidences = null;
        var keys = choices.Select(Fold).Where(k => k.Length > 0).ToList();
        var why = NoChoice.OtherWords;
        for (var i = 0; i < results.Count; i++)
        {
            var heard = Fold(results[i]);
            if (keys.Contains(heard))
                return NoChoice.BelowFloor; // a choice, so Pick refused it only for its confidence
            if (keys.Any(k => $" {heard} ".Contains($" {k} ", StringComparison.Ordinal)))
                why = NoChoice.InLongerPhrase;
        }
        return why;
    }

    /// <summary>Lower case, accents dropped, anything but letters and digits as single spaces, trimmed.</summary>
    internal static string Fold(string text)
    {
        var sb = new StringBuilder(text.Length);
        var space = false;
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            if (char.IsLetterOrDigit(c))
            {
                if (space && sb.Length > 0)
                    sb.Append(' ');
                sb.Append(char.ToLowerInvariant(c));
                space = false;
            }
            else
                space = true;
        }
        return sb.ToString();
    }
}

/// <summary>Why a listen's results held no choice (<see cref="ChoiceMatch.Why"/>).</summary>
public enum NoChoice
{
    /// <summary>The recogniser gave no result at all.</summary>
    NoResults,

    /// <summary>A result was a choice, but less sure than the floor.</summary>
    BelowFloor,

    /// <summary>A choice was said inside more words ("stop" in "don't stop"), which never counts.</summary>
    InLongerPhrase,

    /// <summary>Words that are no choice.</summary>
    OtherWords,
}
