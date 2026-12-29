using System.Globalization;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Briefings;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Fili.Peguwire.Sessions;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Companion;

/// <summary>What BR5 can answer, in the order its buttons show.</summary>
public enum Br5Question
{
    NeedsMe,
    Finished,
    Advice,
    Usage,
    Briefing,
}

/// <summary>
/// BR5 (FR-1, FR-3 as BR5; 16 § 3a): a fixed set of questions answered from code, with no model, in the app's
/// language. Buttons only (D67): a question comes from its button or its spoken label, which are its exact words
/// (<see cref="Label"/>); any other words, typed or a failed brain's, get the list of what BR5 can answer, never a
/// guess. Free wording is a model brain's job. Nothing leaves the device.
/// </summary>
public sealed class Br5Brain(ICompanionData data, Func<long> lastInFront) : IBrain
{
    public const string Kind = "br5";

    public BrainCapabilities Capabilities { get; } = new()
    {
        Kind = Kind,
        Path = new BrainPath(Kind, "this device", LeavesDevice: false),
        Cost = BrainCost.None,
    };

    public static IReadOnlyList<Br5Question> Questions { get; } = Enum.GetValues<Br5Question>();

    public static string Label(Br5Question question) => question switch
    {
        Br5Question.NeedsMe => Tr.Companion_AskNeedsMe,
        Br5Question.Finished => Tr.Companion_AskFinished,
        Br5Question.Advice => Tr.Companion_AskAdvice,
        Br5Question.Usage => Tr.Companion_AskUsage,
        _ => Tr.Companion_AskBriefing,
    };

    /// <summary>The question whose button says exactly <paramref name="words"/> (its <see cref="Label"/>, trimmed); null for any other words.</summary>
    public static Br5Question? Of(string words)
    {
        var trimmed = words.Trim();
        foreach (var question in Questions)
            if (string.Equals(Label(question), trimmed, StringComparison.Ordinal))
                return question;
        return null;
    }

    public async Task<BrainAnswer> TurnAsync(string words, ICompanionTools tools, CompanionTurn turn, CancellationToken cancel)
    {
        var text = Of(words) is { } question ? await AnswerAsync(question, cancel).ConfigureAwait(false) : Unknown();
        return new BrainAnswer(BrainFailure.None, text);
    }

    /// <summary>What BR5 says to words that are not one of its buttons: what it can answer, and that the buttons ask it.</summary>
    public static string Unknown() => string.Join("\n", Questions.Select(q => "• " + Label(q)).Prepend(Tr.Companion_Br5Intro));

    public async Task<string> AnswerAsync(Br5Question question, CancellationToken cancel)
    {
        var briefing = await BriefingBuilder.BuildAsync(data, lastInFront(), cancel).ConfigureAwait(false);
        var lines = question switch
        {
            Br5Question.NeedsMe => Or([.. Waiting(briefing), .. Asking(await data.TerminalsAsync(cancel).ConfigureAwait(false))], Tr.Companion_NobodyWaits),
            Br5Question.Finished => Or([.. Ended(briefing), .. Finished(briefing)], Tr.Companion_NothingFinished),
            Br5Question.Advice => Or(Advice(briefing, await data.TerminalsAsync(cancel).ConfigureAwait(false)), Tr.Companion_NoAdvice),
            Br5Question.Usage => Or(Resets(briefing), Tr.Companion_NoUsage),
            _ => Or([.. Waiting(briefing), .. Ended(briefing), .. Finished(briefing), .. Resets(briefing),
                .. Advice(briefing, await data.TerminalsAsync(cancel).ConfigureAwait(false))], Tr.Companion_BriefingEmpty),
        };
        return string.Join("\n", lines);
    }

    static IEnumerable<string> Or(IReadOnlyCollection<string> lines, string none) => lines.Count > 0 ? lines : [none];

    /// <summary>A terminal as the person named it: their name, its sheep's, the core's, else "terminal n".</summary>
    public static string NameOf(TerminalSnapshot t) =>
        new[] { t.LayoutName, t.SheepName, t.CoreName }.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? Fmt(Tr.Companion_TerminalN, t.Number);

    static string Clock(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

    List<string> Waiting(Briefing b) =>
        [.. b.Waiting.Select(t => Fmt(Tr.Companion_Waits, NameOf(t), Math.Max(0, (data.Now - (t.WaitingSince ?? data.Now)) / 60_000)))];

    /// <summary>
    /// What each terminal's agent asks of the person (look, a command to run, a link), then the mail other agents left
    /// it, by terminal (design 35 §4 item 5, D84): the kind and the count, never a note's, a command's or a message's words.
    /// </summary>
    static List<string> Asking(IReadOnlyList<TerminalSnapshot> terminals)
    {
        var live = terminals.Where(t => !t.Ended).OrderBy(t => t.Number).ToList();
        var asks = live.Select(t => t.Asking switch
        {
            "look" => Fmt(Tr.Ask_Title, NameOf(t)),
            "command" => Fmt(Tr.Ask_CommandTitle, NameOf(t)),
            "question" => Fmt(Tr.Ask_QuestionTitle, NameOf(t)),
            "link" => Fmt(Tr.Companion_AsksLink, NameOf(t)),
            _ => null,
        }).OfType<string>();
        var mail = live.Where(t => t.MailWaiting > 0)
            .Select(t => Fmt(Tr.Agent_AlertLine, NameOf(t), Count(t.MailWaiting, Tr.Mail_WaitingOne, Tr.Mail_WaitingMany)));
        return asks.Concat(mail).ToList();
    }

    static List<string> Ended(Briefing b) => [.. b.Ended.Select(t => Fmt(Tr.Companion_Ended, NameOf(t), TerminalDisplayRules.EndedText(t.EndReason, t.ExitCode)))];

    static List<string> Finished(Briefing b) => [.. b.Finished.Select(h => Fmt(Tr.Companion_Finished, h.Agent!, Clock(h.End)))];

    static List<string> Resets(Briefing b) =>
        [.. b.Resets.Select(r => Fmt(r.Passed ? Tr.Companion_UsageReset : Tr.Companion_UsageFull, r.Agent, r.Limit.Name, Clock(r.Limit.ResetsAt!.Value)))];

    static List<string> Advice(Briefing b, IReadOnlyList<TerminalSnapshot> terminals) =>
        [.. b.Advice.Select(a => Fmt(Tr.Companion_AdviceFor,
            terminals.FirstOrDefault(t => t.Address == a.Terminal) is { } t ? NameOf(t) : a.Terminal,
            a.Kind switch
            {
                AdviceKinds.Fresh => Tr.Compare_AdviceFresh,
                AdviceKinds.Stuck => Tr.Compare_AdviceStuck,
                AdviceKinds.SharedTree => Tr.Compare_AdviceSharedTree,
                _ => a.Kind,
            }))];
}
