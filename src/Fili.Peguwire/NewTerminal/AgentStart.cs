using System.Globalization;
using Fili.Peguwire.AgentSetup;
using Fili.Peguwire.Agents;
using Fili.Peguwire.Common;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.NewTerminal;

/// <summary>
/// A built-in agent template (design 33 §4.1): one per row of <see cref="AgentSessions"/>, stored nowhere.
/// <paramref name="Setup"/> is the agent as Settings › Agents knows it, which says whether a computer has it.
/// </summary>
public sealed record AgentTemplate(AgentRow Row, SetupAgent Setup)
{
    /// <summary>The agent's own name (a product name, the same in every language).</summary>
    public string Title => AgentSetupRowViewModel.TitleOf(Setup);

    /// <summary>
    /// What starts it, before the person's options: its program, and the word some take first (<c>kiro-cli
    /// chat</c>, <c>goose session</c>), where a positional prompt follows.
    /// </summary>
    public IReadOnlyList<string> Head => Row.Subcommand is { } sub ? [Row.Programs[0], sub] : [Row.Programs[0]];

    /// <summary>Whether it is given a task as it starts: only where that was proved live (<see cref="AgentRow.PromptChecked"/>).</summary>
    public bool TakesTask => Row.PromptChecked;
}

/// <summary>A file written into the terminal's folder before it starts: the person's own words, never read back.</summary>
/// <param name="Path">Relative to the folder, with forward slashes (every agent reads them on every system).</param>
public sealed record TaskFile(string Path, string Text);

/// <summary>What starting an agent from its template does: the line its computer's shell runs, and the task file first.</summary>
public sealed record AgentStartPlan(string Line, TaskFile? File);

/// <summary>
/// Builds what a built-in agent template runs (design 33 §4.2, §4.3). The program and the task are quoted for
/// the shell the core runs a line in (<c>sh -c</c>; on Windows <c>%COMSPEC% /d /s /c</c>) by
/// <see cref="Common.ShellCommand.CommandLine"/>; the options follow as the person typed them, in their own
/// dialog. A task that cannot go on the line (several lines, a character that shell would read, a line past
/// Windows' limit) is written to <see cref="FileName"/> in the folder, and the agent is asked to read it.
/// </summary>
public static class AgentStart
{
    /// <summary>The longest line sent: cmd takes 8,191 characters, kept clear of.</summary>
    public const int MaxLine = 8000;

    /// <summary>Every built-in template, in the table's order.</summary>
    public static IReadOnlyList<AgentTemplate> All { get; } = AgentSessions.Rows
        .Select(r => Enum.TryParse<SetupAgent>(r.Agent, ignoreCase: true, out var setup) ? new AgentTemplate(r, setup) : null)
        .OfType<AgentTemplate>()
        .ToList();

    /// <summary>
    /// A new name each time (<c>.peguwire/task-20261212-174500.md</c>, the computer's local time), so nothing of
    /// the person's is written over.
    /// </summary>
    public static string FileName(DateTimeOffset now) =>
        ".peguwire/task-" + now.ToLocalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".md";

    /// <summary>
    /// The plan for <paramref name="template"/> with the person's <paramref name="options"/> and <paramref name="task"/>
    /// on a computer whose shell is Windows' when <paramref name="windows"/>; or why there is none.
    /// <paramref name="hasFolder"/>: a folder was chosen, which a task file needs (the core's own default
    /// folder for a file and for a terminal need not be the same).
    /// </summary>
    public static (AgentStartPlan? Plan, string? Error) Plan(AgentTemplate template, string options, string task,
        bool windows, bool hasFolder, DateTimeOffset now)
    {
        var shell = windows ? "cmd" : "sh";
        var opts = options.Trim();
        if (opts.Any(char.IsControl))
            return (null, Tr.NewTerminal_AgentOptionsOneLine);
        var head = Common.ShellCommand.CommandLine(template.Head, shell)!;
        var start = opts.Length > 0 ? head + " " + opts : head;

        var words = task.Trim();
        if (words.Length == 0)
            return (new AgentStartPlan(start, null), null);
        if (!template.TakesTask)
            return (null, Fmt(Tr.NewTerminal_AgentNoTask, template.Title));

        // On the line when its shell takes it as plain text, else in a file the agent is asked to read.
        if (Prompt(template, words, shell) is { } inline && start.Length + 1 + inline.Length <= MaxLine)
            return (new AgentStartPlan(start + " " + inline, null), null);
        if (!hasFolder)
            return (null, Tr.NewTerminal_AgentNeedsFolder);
        var file = FileName(now);
        var read = Prompt(template, Fmt(Tr.NewTerminal_ReadTask, file), shell)!;
        return (new AgentStartPlan(start + " " + read, new TaskFile(file, words + "\n")), null);
    }

    /// <summary>The task as the agent's starting prompt, quoted for <paramref name="shell"/>; null when it cannot be.</summary>
    static string? Prompt(AgentTemplate template, string task, string shell)
    {
        // A line break would end the line there, whatever the shell; one starting with - would be read as an option.
        if (task.Contains('\n') || task.Contains('\r') || task.StartsWith('-'))
            return null;
        IReadOnlyList<string> argv = template.Row.PositionalPrompt ? [task] : [template.Row.PromptFlags[0], task];
        return Common.ShellCommand.CommandLine(argv, shell);
    }
}
