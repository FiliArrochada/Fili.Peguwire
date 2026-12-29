using Fili.Peguwire.Agents;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using static Fili.Peguwire.Common.ShellCommand;

namespace Fili.Peguwire.Shell;

/// <summary>
/// What each reporting agent runs, kept in its computer's layout (<see cref="WorkspaceDocument.Programs"/>)
/// for <i>Start again</i>, and what that is read from: a terminal's own command, the core's foreground or, on
/// this computer, the programs under its shell. Fed by each computer's syncs (<see cref="Remember"/>); it
/// only writes what changed. UI thread.
/// </summary>
/// <param name="processes">This computer's processes, where they can be read; null elsewhere.</param>
/// <param name="access">Whether this device is a computer with a core of its own.</param>
public sealed class AgentPrograms(ILocalProcesses? processes, CoreAccess access)
{
    /// <summary>Each terminal's last report seen, so only a fresh one records what runs.</summary>
    readonly Dictionary<(Machine, string), TerminalStatus?> _lastReport = [];

    /// <summary>The conversation each terminal's Claude was last seen in, by when that Claude started.</summary>
    readonly Dictionary<(Machine, string), (DateTimeOffset Started, string Id)> _claudeSeen = [];

    /// <summary>When each terminal of this computer was last looked at for what runs in it.</summary>
    readonly Dictionary<(Machine, string), DateTimeOffset> _lastLook = [];

    /// <summary>How often an agent with no fresh report is looked at again (this computer's terminals only).</summary>
    internal TimeSpan RecheckEvery { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Writes under way, so a burst of reports writes once.</summary>
    readonly HashSet<(Machine, string)> _programWrites = [];

    /// <summary>
    /// Notes what each reporting agent runs, in its computer's layout (<see cref="WorkspaceDocument.Programs"/>),
    /// for <i>Start again</i>: at a fresh report (OSC 7501), the foreground command when it is the app that
    /// reported. Only at a fresh report: an agent that quit leaves its last one behind, and the shell's next
    /// command must not be taken for it. On this computer, where the processes under the shell are read,
    /// also every <see cref="RecheckEvery"/> at a sync, when the agent is found running there. Written only
    /// when it changed.
    /// </summary>
    public void Remember(Machine machine)
    {
        Forget(machine, machine.Terminals.Items.Select(i => i.Address).ToHashSet(StringComparer.Ordinal));
        foreach (var item in machine.Terminals.Items)
        {
            var key = (machine, item.Address);
            var report = item.Terminal.Status;
            // A Claude's own hooks say which conversation it is in (AgentReport.Session, design 22 D22): a new
            // one (a new Claude, /clear) is news even when its state did not change.
            var reported = ReportedConversation(item.Agent);
            var fresh = report is not null && (!_lastReport.TryGetValue(key, out var last) || last != report
                || (reported is not null && reported != _lastSession.GetValueOrDefault(key)));
            _lastReport[key] = report;
            _lastSession[key] = reported;
            // Only this computer's own core runs its terminals here: a process number elsewhere means nothing.
            var onDevice = machine.Key == Machine.LocalKey && access.OnComputer && !item.Address.Contains('/');
            // Here the processes say what runs, so an agent that reports nothing new (a Claude sitting idle)
            // is looked at again now and then: what it runs, or its conversation, may be known only now.
            var now = DateTimeOffset.UtcNow;
            var recheck = !fresh && onDevice && report is not null
                && (!_lastLook.TryGetValue(key, out var looked) || now - looked >= RecheckEvery);
            if (!(fresh || recheck) || machine.Store.IsReadOnly)
                continue;
            if (onDevice)
                _lastLook[key] = now;
            if (Of(item.Terminal, onDevice ? processes : null, out var agentStarted) is not { } program
                // Looked at again, only an agent seen running counts, never the reporting app's name alone.
                || (recheck && agentStarted is null))
                continue;
            var known = machine.Store.Document.Programs?.GetValueOrDefault(item.Address);
            // Read here from the processes first (Claude); else the session the agent itself reported, which is
            // all another computer's agent has. Only when the program recorded runs that agent (AgentSessions).
            // A command line that names a session itself (started with --resume, then /clear) gives way to the
            // reported one, unless the processes said it (agentStarted: read here, as fresh as a report).
            if ((AgentSessions.ResumedIn(program.Argv) is not { } named || named != reported && agentStarted is null)
                && reported is not null
                && AgentSessions.Of(program.Argv)?.Agent == item.Agent!.Agent
                && AgentSessions.Resuming(program.Argv, reported) is { } resuming)
                program = program with { Argv = resuming };
            var seen = AgentSessions.ResumedIn(program.Argv);
            if (seen is not null && agentStarted is { } started)
                _claudeSeen[key] = (started, seen);
            // An agent whose session was not seen this time keeps the one seen before, but only the same
            // agent: one started since (a new session) must not inherit the last one's. Read here, that is
            // the same process; from a core's report alone, the same program.
            if (seen is null && known is not null && AgentSessions.ResumedIn(known.Argv) is { } before
                && ProgramName(known.Argv[0]) == ProgramName(program.Argv[0])
                && (agentStarted is null || _claudeSeen.GetValueOrDefault(key) == (agentStarted.Value, before))
                && AgentSessions.Resuming(program.Argv, before) is { } kept)
                program = program with { Argv = kept };
            if (known is not null && known.Argv.SequenceEqual(program.Argv) && known.Cwd == program.Cwd)
                continue;
            if (_programWrites.Add(key))
                _ = WriteProgramAsync(machine, item.Address, program);
        }
    }

    /// <summary>Each terminal's Claude conversation last reported, so a new one records what runs again.</summary>
    readonly Dictionary<(Machine, string), string?> _lastSession = [];

    /// <summary>
    /// Drops what was kept about <paramref name="machine"/>'s terminals no longer listed: a core reuses addresses,
    /// so a new terminal must not look like the one that left, and nothing grows with every terminal ever seen.
    /// </summary>
    internal int Kept => _lastReport.Count + _lastSession.Count + _lastLook.Count + _claudeSeen.Count;

    void Forget(Machine machine, HashSet<string> listed)
    {
        bool Gone((Machine Machine, string Address) key) => key.Machine == machine && !listed.Contains(key.Address);
        foreach (var key in _lastReport.Keys.Where(Gone).ToList())
            _lastReport.Remove(key);
        foreach (var key in _lastSession.Keys.Where(Gone).ToList())
            _lastSession.Remove(key);
        foreach (var key in _lastLook.Keys.Where(Gone).ToList())
            _lastLook.Remove(key);
        foreach (var key in _claudeSeen.Keys.Where(Gone).ToList())
            _claudeSeen.Remove(key);
    }

    /// <summary>
    /// The session an agent reported it is in, when its resume takes that id (<see cref="SessionIds"/>):
    /// Claude, Copilot, Gemini and Codex by GUID, OpenCode by its <c>ses_</c> id, each resume seen live
    /// (design 32 §5). Null otherwise.
    /// </summary>
    public static string? ReportedConversation(AgentReport? agent) =>
        agent is { Agent: { } name, Session: { } id } && SessionIds.Resumable(name, id)
        // Gemini saves a session only once a model call has answered: before that its id resumes nothing
        // (Invalid session identifier, exit 42; seen live 2026-12-12). An answer leaves its model on the label.
        && (name != "gemini" || agent.Model is not null || agent.ContextUsed is > 0) ? id : null;

    async Task WriteProgramAsync(Machine machine, string address, TerminalProgram program)
    {
        try
        {
            await machine.Store.UpdateAsync(d => d.WithProgram(address, program));
        }
        finally
        {
            _programWrites.Remove((machine, address));
        }
    }

    /// <summary>
    /// The foreground command of a live terminal when it is the agent that reported: its name, or for a
    /// script run by an interpreter (<c>node …/claude-code/cli.js</c>) its arguments, name the reporting
    /// app (letters and digits compared, so <c>claude.exe</c> is <c>claude</c> and <c>claude-code</c> holds it).
    /// When the core names only the shell (Windows), the agent under it on this computer
    /// (<paramref name="local"/>), else the app's name. Null for anything else.
    /// </summary>
    public static TerminalProgram? Of(Terminal terminal, ILocalProcesses? local = null) => Of(terminal, local, out _);

    /// <inheritdoc cref="Of(Terminal, ILocalProcesses?)"/>
    /// <param name="agentStarted">When the agent found on this computer started (which Claude this is); null when not read here.</param>
    public static TerminalProgram? Of(Terminal terminal, ILocalProcesses? local, out DateTimeOffset? agentStarted) =>
        Of(terminal, local, out agentStarted, out _);

    /// <summary>
    /// Whether the agent that reported is seen running as a process in <paramref name="terminal"/>: the core's
    /// foreground, or on this computer a program under the shell (<paramref name="local"/>). The reporting app's
    /// name alone is not: any program can report (design 29, an answer's check at confirmation).
    /// </summary>
    public static bool Runs(Terminal terminal, ILocalProcesses? local) =>
        Of(terminal, local, out _, out var seen) is not null && seen;

    static TerminalProgram? Of(Terminal terminal, ILocalProcesses? local, out DateTimeOffset? agentStarted, out bool seen)
    {
        agentStarted = null;
        seen = true;
        // A name shorter than three letters only as a known agent's own (Pi's pi), and then matched whole:
        // inside other names it would be found everywhere (api, pip).
        if (!terminal.IsLive || terminal.Status?.App is not { } app || Plain(app) is not { } named
            || named.Length < 3 && AgentSessions.ForAgent(named) is null)
            return null;
        // The terminal's own program is the agent (hc run -- codex …): the command it was started with, not
        // the process under it, which npm's codex makes a vendored binary whose path every update changes
        // (seen live, 2026-12-12). Only when the core names it (Linux); on Windows it is the shell. Also when
        // it is that very process: Kimi renames itself kimi-code, and Qwen is node …/bin/qwen in a thread
        // called MainThread, neither of them a command; and when the core names no foreground at all, as
        // for Cursor's, whose process it may not read (seen live, 2026-12-12): then in the terminal's folder.
        if (terminal.Argv.Count > 0
            && (ByName(ProgramName(terminal.Argv[0]), terminal.Argv) || AgentSessions.Of(terminal.Argv) is not null && ByScript(terminal.Argv)))
            return Program(terminal.Argv, terminal.Foreground?.Cwd ?? terminal.Cwd);
        if (terminal.Foreground is not { Argv.Count: > 0 } foreground)
            return null;
        if (foreground.Pid != terminal.Pid)
            return ByName(foreground.Name, foreground.Argv) || ByScript(foreground.Argv) ? Program(foreground.Argv, foreground.Cwd) : null;
        // The terminal's own program is the agent (hc run -- claude …): its own command line, never the
        // reporting app's name (Claude's is claude-code, which is no command; seen live 2026-11-30).
        if (ByName(foreground.Name, foreground.Argv) || ByScript(foreground.Argv))
            return Program(foreground.Argv, foreground.Cwd);

        // On Windows the core reports the shell as the foreground whatever runs in it (no process groups;
        // seen with Herdr Core 0.1.21), and the shell's folder as of its last prompt. On this computer the
        // programs under the shell say what runs and where (cd path; claude): the agent by name first,
        // then by a script it runs. A Claude is recorded resuming the conversation it is in, which
        // claude --resume picked from its list does not say (ClaudeSessions).
        var under = terminal.Pid is { } shellPid ? local?.Under(shellPid, foreground.Name) ?? [] : [];
        if ((under.FirstOrDefault(p => ByName(p.Name, p.Argv)) ?? under.FirstOrDefault(p => ByScript(p.Argv))) is { } agent)
        {
            agentStarted = agent.Started;
            // The file a Claude keeps about itself says, idle or not; else the newest program it started.
            var id = named.Contains("claude") ? local!.ClaudeConversation(agent) ?? ClaudeSessions.Of(under, agent) : null;
            return Program(id is not null ? AgentSessions.Resuming(agent.Argv, id) ?? agent.Argv : agent.Argv, agent.Cwd);
        }
        // Elsewhere, the reporting app's own name is the command, in the shell's folder at its last
        // prompt. Only a name that is a command.
        seen = false;
        return app.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.') ? Program([app], foreground.Cwd) : null;

        bool ByName(string name, IReadOnlyList<string> argv)
        {
            var plain = Plain(ProgramName(name.Length > 0 ? name : argv.FirstOrDefault() ?? ""));
            return plain == named || plain.Length >= 3 && named.Length >= 3 && (plain.Contains(named) || named.Contains(plain))
                // A program its row names, whatever the agent calls itself (agy reports as antigravity).
                || AgentSessions.ForAgent(named) is { } row && row.Programs.Any(p => Plain(p) == plain);
        }

        // A script run by an interpreter (node …/claude-code/cli.js) names the app in its arguments.
        bool ByScript(IReadOnlyList<string> argv) => named.Length >= 3 && argv.Skip(1).Any(a => Plain(a).Contains(named));

        static TerminalProgram? Program(IReadOnlyList<string> argv, string? cwd) =>
            argv.Count > 0 ? new TerminalProgram { Argv = argv, Cwd = cwd is { Length: > 0 } ? cwd : null } : null;

        static string Plain(string s) => new([.. s.ToLowerInvariant().Where(char.IsLetterOrDigit)]);
    }
}
