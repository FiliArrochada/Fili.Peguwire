using System.Globalization;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Voice;

/// <summary>
/// What the app says aloud, made in code only (docs/design/29-companion/07, FR-30): an alert's kind and a
/// name, never the core's name for a terminal and never an agent's words; and the rule that keeps the app's
/// own speech from setting off the spoken stop.
/// </summary>
public static class SpokenWords
{
    /// <summary>
    /// A terminal's name as it may be spoken: the name the person gave it in Peguwire, else "terminal 7"
    /// from its address. Never the core's name or title, which a program may set.
    /// </summary>
    public static string Name(string? givenName, string address)
    {
        if (givenName is { Length: > 0 })
            return givenName;
        var n = TerminalDisplayRules.Number(address);
        return n == long.MaxValue ? Tr.Speech_ATerminal : Fmt(Tr.Speech_Terminal, n.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>One alert as spoken: "terminal 7 needs you." The template's words and the spoken name only.</summary>
    public static string Line(AgentAlert alert) => alert.Kind switch
    {
        AgentAlertKind.NeedsYou => Fmt(Tr.Speech_NeedsYou, alert.Spoken ?? Tr.Speech_ATerminal),
        _ => Fmt(Tr.Speech_LimitReset, alert.Spoken ?? Tr.Speech_ATerminal),
    };

    /// <summary>
    /// A proposal's read-back (07, D21, D33): the terminal by its spoken name, the proposal's exact text, and
    /// what happens next, which is never Enter: nothing is typed (16 § Record). The dialog shows the same.
    /// </summary>
    public static string ReadBack(Companion.Proposals.ProposalPlan plan, string? spokenName) => plan switch
    {
        Companion.Proposals.AnswerPlan answer => Fmt(Tr.Speech_ReadBackAnswer, spokenName ?? Tr.Speech_ATerminal, answer.Text),
        Companion.Proposals.StartPlan start => Fmt(Tr.Speech_ReadBackStart, start.CommandLine),
        _ => Tr.Speech_ReadBackOther,
    };

    /// <summary>
    /// Whether a spoken stop heard now counts. Not while the app itself is saying a line holding the stop
    /// word (a terminal the person named "stop"): an echo of that line would be heard as the command (the
    /// phase 5 spike: English heard its own "stop" at 0.98). Any other time it counts; the chord and the
    /// button always do.
    /// </summary>
    public static bool StopCounts(string? speaking, string stopWord) => speaking is null || !HasWord(speaking, stopWord);

    /// <summary><paramref name="word"/> as a whole word of <paramref name="text"/>, case and accents ignored.</summary>
    public static bool HasWord(string text, string word)
    {
        var compare = CultureInfo.InvariantCulture.CompareInfo;
        const CompareOptions loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        var start = -1;
        for (var i = 0; i <= text.Length; i++)
        {
            var letter = i < text.Length && char.IsLetterOrDigit(text[i]);
            if (letter && start < 0)
                start = i;
            else if (!letter && start >= 0)
            {
                if (compare.Compare(text.AsSpan(start, i - start), word.AsSpan(), loose) == 0)
                    return true;
                start = -1;
            }
        }
        return false;
    }
}
