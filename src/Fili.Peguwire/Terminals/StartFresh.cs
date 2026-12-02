using System.Globalization;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// *Start fresh with handoff* (docs/design/22 D11, D19, spike S4), after the person confirmed: the agent
/// is asked, by one request typed as the person would, to write a handoff into a new file in its own
/// folder; once that turn ended and the file is there, the same agent starts fresh in a new terminal
/// in that folder and is asked to read it. Peguwire never reads, copies or keeps the handoff's text
/// (D7), and the old terminal is left as it is: nothing ends (ADR-0009).
/// </summary>
public static partial class StartFresh
{
    /// <summary>How long the agent may take to write its handoff before nothing is started.</summary>
    public static readonly TimeSpan WriteLimit = TimeSpan.FromMinutes(15);

    /// <summary>How long the fresh agent may take to come up before the person is asked to point it at the file.</summary>
    public static readonly TimeSpan StartLimit = TimeSpan.FromSeconds(90);

    /// <summary>
    /// How long after a fresh agent first says it is up before the read request is typed: OpenCode says so
    /// as it loads, before its input box takes keys, and a request typed then is lost (measured on the
    /// Linux test VM, 2026-11-30: typed at once lost, 2 s later taken).
    /// </summary>
    public static readonly TimeSpan ReadySettle = TimeSpan.FromSeconds(3);

    /// <summary>What came of it: the new terminal (null: none started), and what to tell the person.</summary>
    public sealed record Outcome(string? Started, string Message, bool Failed);

    /// <summary>
    /// Offered for a live terminal whose agent reports (so its turn's end is known) and that neither works
    /// nor waits for the person: a request typed then would land in the middle of something.
    /// </summary>
    public static bool Offered(TerminalItemViewModel item) =>
        item.HasAgent && !item.IsEnded && item.State is not (TerminalDisplayState.Working or TerminalDisplayState.NeedsYou);

    /// <summary>
    /// A new name each time (<c>.peguwire/handoff-20261129-231500.md</c>, the computer's local time), so a
    /// file there afterwards was written for this request; nothing of the person's is ever overwritten
    /// or deleted.
    /// </summary>
    public static string FileName(DateTimeOffset now) =>
        ".peguwire/handoff-" + now.ToLocalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".md";

    /// <summary>
    /// The agent's command without what would bring its old conversation back: <c>--resume &lt;id&gt;</c>,
    /// <c>-r &lt;id&gt;</c>, <c>--resume=&lt;id&gt;</c>, <c>--continue</c>, <c>-c</c> (Claude, Gemini) and
    /// Codex's <c>resume [&lt;id&gt;|--last]</c> right after the program.
    /// </summary>
    public static IReadOnlyList<string> FreshArgv(IReadOnlyList<string> argv)
    {
        var fresh = new List<string>();
        for (var i = 0; i < argv.Count; i++)
        {
            var a = argv[i];
            if (i == 1 && a == "resume")
            {
                if (i + 1 < argv.Count && (argv[i + 1] == "--last" || !argv[i + 1].StartsWith('-')))
                    i++;
                continue;
            }
            if (i > 0 && a is "--resume" or "-r")
            {
                if (i + 1 < argv.Count && !argv[i + 1].StartsWith('-'))
                    i++;
                continue;
            }
            if (i > 0 && (a is "--continue" or "-c" || a.StartsWith("--resume=", StringComparison.Ordinal)))
                continue;
            fresh.Add(a);
        }
        return fresh;
    }

    /// <summary>
    /// The new terminal: <paramref name="from"/>'s own program (its shell, when the agent was typed into
    /// one) in <paramref name="cwd"/> on its machine, in its workspace. No name (the old one still holds
    /// it), and no other label: its sheep, pin and reports belong to the old terminal. It carries the
    /// session it replaces in <see cref="FromVariable"/> (design 22d), which the agent's reporter keeps in
    /// the history, so a fresh start can be weighed against the session before it.
    /// </summary>
    public static TerminalRunOptions RunOptions(Terminal from, string cwd, IReadOnlyList<string>? argv = null)
    {
        var slash = from.Address.IndexOf('/');
        var workspace = from.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel);
        return new TerminalRunOptions
        {
            Argv = argv ?? (from.Argv.Count > 0 ? from.Argv : null),
            Cwd = cwd.Length > 0 ? cwd : null,
            Labels = workspace is { Length: > 0 } ? new Dictionary<string, string> { [WorkspaceDocument.WorkspaceLabel] = workspace } : null,
            Env = Replaces(AgentReport.Of(from)) is { } replaced ? new Dictionary<string, string> { [FromVariable] = replaced } : null,
            Keep = from.Keep ? true : null,
            On = slash > 0 ? from.Address[..slash] : null,
        };
    }

    /// <summary>
    /// The variable naming the session a fresh start replaces, <c>&lt;agent&gt;:&lt;session&gt;</c>; read by the
    /// reporter (the same name there), and frozen once published. Herdr Core adds it to the terminal's
    /// environment, which the agent typed into its shell inherits (proved 2026-12-02 on a scratch core).
    /// </summary>
    public const string FromVariable = "PEGUWIRE_FROM";

    /// <summary>The session <paramref name="report"/> names, as <see cref="FromVariable"/> carries it; null unless both are plain ids.</summary>
    internal static string? Replaces(AgentReport? report) =>
        report is { Agent: { } agent, Session: { } session } && PlainId().IsMatch(agent) && PlainId().IsMatch(session)
            ? $"{agent}:{session}"
            : null;

    [System.Text.RegularExpressions.GeneratedRegex("^[A-Za-z0-9._@+-]{1,128}$")]
    private static partial System.Text.RegularExpressions.Regex PlainId();

    /// <summary>
    /// <paramref name="argv"/> with <paramref name="prompt"/> as the agent's first prompt in an interactive
    /// session, where its command line takes one: <c>claude …</c> and <c>codex …</c> as their last argument,
    /// <c>copilot -i</c>, <c>gemini -i</c>, <c>qwen -i</c>, <c>opencode --prompt</c> (each seen in its help,
    /// 2026-11-30). The agent asks its own questions first (a folder's trust, a sign-in) and runs the prompt
    /// once the person has answered: nothing is typed into a question (seen: Copilot says it is idle while
    /// asking whether to trust the folder, and an Enter typed then answered it). Null for any other program.
    /// </summary>
    public static IReadOnlyList<string>? WithFirstPrompt(IReadOnlyList<string> argv, string prompt) =>
        argv.Count == 0 ? null : Shell.MainViewModel.ProgramName(argv[0]).ToLowerInvariant() switch
        {
            "claude" or "codex" => [.. argv, prompt],
            "copilot" or "gemini" or "qwen" => [.. argv, "-i", prompt],
            "opencode" => [.. argv, "--prompt", prompt],
            _ => null,
        };

    /// <summary>
    /// Runs it for <paramref name="from"/>, titled <paramref name="title"/> in messages. <paramref name="program"/>
    /// is what its agent ran, typed into its shell (<see cref="WorkspaceDocument.Programs"/>); null when the
    /// terminal's own program is the agent. <paramref name="progress"/> hears what it waits for.
    /// </summary>
    public static async Task<Outcome> RunAsync(ITerminalActions actions, Terminal from, string title, TerminalProgram? program,
        DateTimeOffset now, Action<string>? progress = null, CancellationToken cancellationToken = default,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        delay ??= Task.Delay;
        var agent = program is { Argv.Count: > 0 } ? program.Argv : from.Argv;
        if (agent.Count == 0)
            return new(null, Fmt(Tr.Handoff_NotKnown, title), true);
        var file = FileName(now);
        var cwd = program?.Cwd is { Length: > 0 } where ? where : from.Cwd;
        var slash = from.Address.IndexOf('/');
        var on = slash > 0 ? from.Address[..slash] : null;

        progress?.Invoke(Fmt(Tr.Handoff_Asking, title));
        var (ended, error) = await actions.SendAndWaitAsync(from.Address, Fmt(Tr.Handoff_Request, file), WriteLimit, cancellationToken).ConfigureAwait(false);
        if (error is not null)
            return new(null, error, true);
        if (!ended)
            return new(null, Fmt(Tr.Handoff_StillWorking, title), true);

        // The agent may decline (S4: a session with nothing done wrote nothing): only the file says.
        switch (await actions.FileExistsAsync(file, cwd, on).ConfigureAwait(false))
        {
            case false:
                return new(null, Fmt(Tr.Handoff_NotWritten, title, file), true);
            case null:
                return new(null, Fmt(Tr.Handoff_CannotCheck, file), true);
        }

        // Its shell again with the agent typed in, as Start again does; or the agent itself as the program.
        // Typed only into a shell: an agent that was the terminal's own program is started as the program.
        // The request to read is the fresh agent's first prompt where its command line takes one.
        var read = Fmt(Tr.Handoff_Read, file);
        var withPrompt = WithFirstPrompt(FreshArgv(agent), read);
        var command = withPrompt ?? FreshArgv(agent);
        var typed = program is { Argv.Count: > 0 } && !Shell.MainViewModel.RunsItself(from, program);
        var (started, runError) = await actions.RunAsync(RunOptions(from, cwd, typed ? null : command)).ConfigureAwait(false);
        if (started is null)
            return new(null, runError ?? Tr.Notice_NotStarted, true);
        if (typed && await actions.SendAsync(started, Shell.MainViewModel.CommandLine(command, from.Argv.FirstOrDefault())) is { } sendError)
            return new(started, sendError, true);
        if (withPrompt is not null)
            return new(started, Fmt(Tr.Handoff_Started, started), false);

        // Another program takes no first prompt: the request to read goes in once the agent is up and
        // ready, a short while after it says so (ReadySettle). A bare shell would run it as a
        // command, and one asking something first (a folder's trust) is the person's to answer.
        if (await actions.WaitNotWorkingAsync(started, StartLimit, cancellationToken).ConfigureAwait(false) is not ("idle" or "done"))
            return new(started, Fmt(Tr.Handoff_ReadByHand, started, file), false);
        await delay(ReadySettle, cancellationToken).ConfigureAwait(false);
        if (await actions.SendAsync(started, read) is { } readError)
            return new(started, readError, true);
        return new(started, Fmt(Tr.Handoff_Started, started), false);
    }
}
