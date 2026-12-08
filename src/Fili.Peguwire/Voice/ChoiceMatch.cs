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
