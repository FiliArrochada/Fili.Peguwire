using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>A question the window asks before it acts: its title and the words under it.</summary>
public sealed record Question(string Title, string Body);

/// <summary>
/// What the window's confirmations say (P13, ADR-0009): which program ends and where, which paste is held
/// back and why, what *Start fresh* writes. The view only lays them out and gives back the answer.
/// </summary>
public static class Questions
{
    /// <summary>*End*: the program running there (its own name, else the row's detail) and the folder it is in, when known.</summary>
    public static Question End(TerminalItemViewModel terminal)
    {
        var program = terminal.Terminal.Foreground?.Name is { Length: > 0 } fg ? fg : terminal.Detail;
        var where = terminal.Terminal.Cwd is { Length: > 0 } cwd ? Fmt(Tr.End_Where, cwd) : "";
        return new Question(Fmt(Tr.End_Title, terminal.Address, terminal.Title), Fmt(Tr.End_Body, program, where));
    }

    /// <summary>
    /// After a restart (design 36 §5): every terminal it ended, one line each, the reason in place of the name
    /// for one that cannot resume (<paramref name="why"/>, <see cref="TerminalLifecycle.NotResumable"/>).
    /// </summary>
    public static Question Rebooted(IReadOnlyList<TerminalItemViewModel> ended, Func<TerminalItemViewModel, string?> why) =>
        new(Fmt(Tr.Rebooted_Title, ended.Count(t => why(t) is null)),
            Tr.Rebooted_Body + "\n\n" + string.Join("\n", ended.Select(t => "• " + (why(t) ?? t.Title))));

    /// <summary>*Remove from list*: the record of an ended terminal goes.</summary>
    public static Question Remove(TerminalItemViewModel terminal) =>
        new(Fmt(Tr.Remove_Title, terminal.Address, terminal.Title), Tr.Remove_Body);

    /// <summary>A paste held back: several lines the program could run one by one, else a large one.</summary>
    public static Question Paste(string address, int lines, int characters) =>
        lines > 1
            ? new Question(Fmt(Tr.Paste_Lines, lines, address), Tr.Paste_NotBracketed)
            : new Question(Fmt(Tr.Paste_Chars, characters, address), Tr.Paste_Large);

    /// <summary>Why *Start fresh* cannot be asked for <paramref name="terminal"/> with <paramref name="plan"/>: what runs there is not known, or it cannot be typed safely; null when it can.</summary>
    public static string? StartFreshRefused(TerminalItemViewModel terminal, Terminals.StartFresh.Plan? plan) =>
        plan is null ? Fmt(Tr.Handoff_NotKnown, terminal.Title)
        : plan.Unsafe ? Fmt(Tr.Notice_UnsafeCommand, terminal.Title)
        : null;

    /// <summary>*Start fresh with handoff*: the file it asks for, after the saving it was opened from, when known.</summary>
    public static Question Handoff(TerminalItemViewModel terminal, Terminals.StartFresh.Plan plan)
    {
        var body = Fmt(Tr.Handoff_Body, terminal.Title, plan.File);
        if (terminal.FreshSaving is { Length: > 0 } saving)
            body = $"{saving}\n\n{body}";
        return new Question(Fmt(Tr.Handoff_Title, terminal.Title), body);
    }
}
