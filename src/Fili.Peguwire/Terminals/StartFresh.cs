using System.Globalization;
using Fili.Peguwire.Agents;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// *Start fresh with handoff* (docs/design/22 D11, D19, spike S4), after the person confirmed: the agent
/// is asked, by one request typed as the person would, to write a handoff into a new file in its own
/// folder; once that turn ended and the file is there, the same agent starts fresh in a new terminal
/// in that folder and is asked to read it. Peguwire never reads, copies or keeps the handoff's text
/// (D7). This only runs it; the caller puts the fresh terminal in the old one's place and ends the old
/// one, and only once the fresh agent is <see cref="Outcome.Ready"/> (owner, 2026-12-04; the person's
/// confirmation says so, ADR-0009).
/// </summary>
public static class StartFresh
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

    /// <summary>
    /// What came of it: the new terminal (null: none started), and what to tell the person. <paramref name="Ready"/>:
    /// the fresh agent runs and was given the handoff (its first prompt, or the read request once it was up),
    /// the only outcome after which the old terminal may be ended.
    /// </summary>
    public sealed record Outcome(string? Started, string Message, bool Failed, bool Ready = false);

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
    /// session it replaces in <see cref="Origins.FromVariable"/> (design 22d), which the agent's reporter keeps in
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
            Env = Replaces(AgentReport.Of(from)) is { } replaced ? new Dictionary<string, string> { [Origins.FromVariable] = replaced } : null,
            Keep = from.Keep ? true : null,
            On = slash > 0 ? from.Address[..slash] : null,
        };
    }

    /// <summary>
    /// The session <paramref name="report"/> names, as <see cref="Origins.FromVariable"/> carries it
    /// (<see cref="SessionRef"/>); null unless both are plain ids. Herdr Core adds the variable to the
    /// terminal's environment, which the agent typed into its shell inherits (proved 2026-12-02 on a scratch core).
    /// </summary>
    internal static string? Replaces(AgentReport? report) => SessionRef.Format(report?.Agent, report?.Session);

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
    /// Everything *Start fresh* will type and run, settled before the person is asked (design 22d step 4):
    /// the confirmation shows it word for word (<see cref="Shown"/>) and <see cref="RunAsync(ITerminalActions, Terminal, string, Plan, Action{string}?, CancellationToken, Func{TimeSpan, CancellationToken, Task}?)"/>
    /// does exactly that, so what was confirmed is what happens, even if the layout document changes meanwhile.
    /// </summary>
    /// <param name="File">The handoff file, in the agent's folder.</param>
    /// <param name="Request">Typed into the agent: write the handoff there.</param>
    /// <param name="Cwd">The agent's folder.</param>
    /// <param name="Command">The fresh agent's command line, its first prompt included where it takes one.</param>
    /// <param name="Line">What is typed into the new terminal's shell to start it; null when the command is the terminal's own program.</param>
    /// <param name="Typed">The agent was typed into a shell, so it is typed into the new one too.</param>
    /// <param name="ReadLater">Typed into the fresh agent once it is up, for one that takes no first prompt.</param>
    public sealed record Plan(string File, string Request, string? Cwd, IReadOnlyList<string> Command, string? Line, bool Typed, string? ReadLater)
    {
        /// <summary>The command must be typed into a shell that would read part of it as more than text: nothing is done.</summary>
        public bool Unsafe => Typed && Line is null;
    }

    /// <summary>
    /// The plan for <paramref name="from"/>: <paramref name="program"/> is what its agent ran, typed into its
    /// shell (<see cref="WorkspaceDocument.Programs"/>); null when the terminal's own program is the agent.
    /// Null when what runs there is not known.
    /// </summary>
    public static Plan? PlanFor(Terminal from, TerminalProgram? program, DateTimeOffset now)
    {
        var agent = program is { Argv.Count: > 0 } ? program.Argv : from.Argv;
        if (agent.Count == 0)
            return null;
        var file = FileName(now);
        // Its shell again with the agent typed in, as Start again does; or the agent itself as the program.
        // Typed only into a shell: an agent that was the terminal's own program is started as the program.
        // The request to read is the fresh agent's first prompt where its command line takes one.
        var read = Fmt(Tr.Handoff_Read, file);
        var withPrompt = WithFirstPrompt(FreshArgv(agent), read);
        var command = withPrompt ?? FreshArgv(agent);
        var typed = program is { Argv.Count: > 0 } && !Shell.MainViewModel.RunsItself(from, program);
        return new Plan(file, Fmt(Tr.Handoff_Request, file), program?.Cwd is { Length: > 0 } where ? where : from.Cwd, command,
            typed ? Shell.MainViewModel.CommandLine(command, from.Argv.FirstOrDefault()) : null, typed, withPrompt is null ? read : null);
    }

    /// <summary>
    /// What the confirmation shows of <paramref name="plan"/>: each text it types and the command it starts,
    /// as they will be, each after a caption saying where it goes. Kept apart so the dialog can set the
    /// literal text off from its own words.
    /// </summary>
    public static IReadOnlyList<(string Caption, string Text)> Shown(Plan plan, string title)
    {
        // A command run as the program has no shell to quote for: shown as a POSIX shell would read it.
        var start = plan.Typed
            ? (Tr.Handoff_TypesCommand, plan.Line ?? "")
            : (Tr.Handoff_RunsCommand, Shell.MainViewModel.CommandLine(plan.Command, "sh") ?? string.Join(' ', plan.Command));
        List<(string, string)> shown = [(Fmt(Tr.Handoff_TypesFirst, title), plan.Request), start];
        if (plan.ReadLater is { } read)
            shown.Add((Tr.Handoff_TypesRead, read));
        return shown;
    }

    /// <summary>
    /// Plans and runs it at once (<see cref="PlanFor"/>), for a caller that showed nothing first.
    /// </summary>
    public static Task<Outcome> RunAsync(ITerminalActions actions, Terminal from, string title, TerminalProgram? program,
        DateTimeOffset now, Action<string>? progress = null, CancellationToken cancellationToken = default,
        Func<TimeSpan, CancellationToken, Task>? delay = null) =>
        PlanFor(from, program, now) is { } plan
            ? RunAsync(actions, from, title, plan, progress, cancellationToken, delay)
            : Task.FromResult(new Outcome(null, Fmt(Tr.Handoff_NotKnown, title), true));

    /// <summary>
    /// Runs <paramref name="plan"/> for <paramref name="from"/>, titled <paramref name="title"/> in messages;
    /// <paramref name="progress"/> hears what it waits for. A plan that cannot be typed safely does nothing.
    /// </summary>
    public static async Task<Outcome> RunAsync(ITerminalActions actions, Terminal from, string title, Plan plan,
        Action<string>? progress = null, CancellationToken cancellationToken = default,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        delay ??= Task.Delay;
        if (plan.Unsafe)
            return new(null, Fmt(Tr.Notice_UnsafeCommand, title), true);
        var (file, cwd) = (plan.File, plan.Cwd);
        var slash = from.Address.IndexOf('/');
        var on = slash > 0 ? from.Address[..slash] : null;

        progress?.Invoke(Fmt(Tr.Handoff_Asking, title));
        var (ended, error) = await actions.SendAndWaitAsync(from.Address, plan.Request, WriteLimit, cancellationToken).ConfigureAwait(false);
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

        var (started, runError) = await actions.RunAsync(RunOptions(from, cwd ?? "", plan.Typed ? null : plan.Command)).ConfigureAwait(false);
        if (started is null)
            return new(null, runError ?? Tr.Notice_NotStarted, true);
        if (plan.Line is { } line && await actions.SendAsync(started, line) is { } sendError)
            return new(started, sendError, true);
        if (plan.ReadLater is not { } read)
            return new(started, Fmt(Tr.Handoff_Started, started), false, Ready: true);

        // Another program takes no first prompt: the request to read goes in once the agent is up and
        // ready, a short while after it says so (ReadySettle). A bare shell would run it as a
        // command, and one asking something first (a folder's trust) is the person's to answer.
        if (await actions.WaitNotWorkingAsync(started, StartLimit, cancellationToken).ConfigureAwait(false) is not ("idle" or "done"))
            return new(started, Fmt(Tr.Handoff_ReadByHand, started, file), false);
        await delay(ReadySettle, cancellationToken).ConfigureAwait(false);
        if (await actions.SendAsync(started, read) is { } readError)
            return new(started, readError, true);
        return new(started, Fmt(Tr.Handoff_Started, started), false, Ready: true);
    }
}
