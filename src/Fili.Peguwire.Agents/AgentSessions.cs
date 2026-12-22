namespace Fili.Peguwire.Agents;

/// <summary>Where an agent's command line takes the session to resume.</summary>
public enum ResumeAt
{
    /// <summary>A flag and the id at the end: <c>claude … --resume &lt;id&gt;</c>.</summary>
    End,
    /// <summary>A subcommand right after the program: <c>codex resume &lt;id&gt; …</c>.</summary>
    AfterProgram,
}

/// <summary>
/// One agent's command line, as far as choosing a session and a first prompt go (design 32 §3).
/// </summary>
/// <param name="Agent">Its reporting name, as on label <c>peguwire.agent</c>.</param>
/// <param name="Programs">Program names that run it, compared whole (<c>claude</c>, not <c>claude-code</c>).</param>
/// <param name="Scripts">Names in a script's path that run it under an interpreter, compared whole: its package's folder (<c>node …/claude-code/cli.js</c>) and npm's bin link (<c>node …/bin/gemini</c>, as Linux shows it running).</param>
/// <param name="At">Where the resume goes.</param>
/// <param name="ResumeWord">The flag (<c>--resume</c>, <c>--session</c>) or subcommand (<c>resume</c>) that takes the id.</param>
/// <param name="MaybeValue">Arguments that choose a session and take a value only when one follows (<c>--resume [id]</c>).</param>
/// <param name="WithValue">Arguments that choose a session and always take a value (<c>-s &lt;id&gt;</c>).</param>
/// <param name="Bare">Arguments that choose a session alone (<c>--continue</c>).</param>
/// <param name="PromptFlags">The flags that give the first prompt, the first being the one written; empty: a positional prompt.</param>
/// <param name="Subcommand">A word kept where it stands right after the program (<c>kiro-cli chat</c>); a positional prompt follows it. A resume puts it there when it is missing.</param>
/// <param name="ResumeFlag">A flag a resume writes before <paramref name="ResumeWord"/> and its id (Goose's <c>--resume --session-id &lt;id&gt;</c>).</param>
/// <param name="PromptChecked">Started live with a task through <paramref name="PromptFlags"/>, staying open after it (design 33 §5.1): only then does a template give it one.</param>
public sealed record AgentRow(
    string Agent,
    IReadOnlyList<string> Programs,
    IReadOnlyList<string> Scripts,
    ResumeAt At,
    string ResumeWord,
    IReadOnlyList<string> MaybeValue,
    IReadOnlyList<string> WithValue,
    IReadOnlyList<string> Bare,
    IReadOnlyList<string> PromptFlags,
    string? Subcommand = null,
    string? ResumeFlag = null,
    bool PromptChecked = false)
{
    /// <summary>The prompt is a word on its own (<c>claude "do X"</c>, <c>codex "do X"</c>).</summary>
    public bool PositionalPrompt => PromptFlags.Count == 0;
}

/// <summary>
/// Every agent whose command line Peguwire edits, one row each (design 32 §3): <i>Start again</i> resumes by
/// it, <i>Start fresh</i> drops what it lists and gives the handoff as the first prompt, and a template gives
/// its task the same way (design 33). The same letter means different things to different agents (Codex's
/// <c>-c</c> is <c>--config</c>), so nothing here applies to an agent without its row.
/// </summary>
public static class AgentSessions
{
    /// <summary>The rows, each seen in the agent's own <c>--help</c> and, for the resume, live (design 32 §5).</summary>
    public static readonly IReadOnlyList<AgentRow> Rows =
    [
        new("claude", ["claude"], ["claude-code", "claude"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume", "-r"], WithValue: ["--session-id"], Bare: ["--continue", "-c"], PromptFlags: [], PromptChecked: true),
        new("copilot", ["copilot"], ["copilot"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume", "-r"], WithValue: [], Bare: ["--continue"], PromptFlags: ["-i", "--interactive"], PromptChecked: true),
        new("gemini", ["gemini"], ["gemini-cli", "gemini"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume", "-r"], WithValue: [], Bare: [], PromptFlags: ["-i", "--prompt-interactive"], PromptChecked: true),
        new("codex", ["codex"], ["codex"], ResumeAt.AfterProgram, "resume",
            MaybeValue: [], WithValue: [], Bare: [], PromptFlags: [], PromptChecked: true),
        new("opencode", ["opencode"], ["opencode", "opencode-ai"], ResumeAt.End, "--session",
            MaybeValue: [], WithValue: ["--session", "-s"], Bare: ["--continue", "-c"], PromptFlags: ["--prompt"], PromptChecked: true),
        // Made from OpenCode: the same flags (kilo --help, 7.8.40) and -s resumed live (2026-12-12).
        new("kilo", ["kilo"], ["kilo", "@kilocode"], ResumeAt.End, "--session",
            MaybeValue: [], WithValue: ["--session", "-s"], Bare: ["--continue", "-c"], PromptFlags: ["--prompt"], PromptChecked: true),
        // Each resumed live by id on 2026-12-12 (design 32 §5); their --help for the rest.
        new("droid", ["droid"], ["droid"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume", "-r"], WithValue: ["--fork"], Bare: ["--last"], PromptFlags: [], PromptChecked: true),
        // --fork-session makes a resume a new session: dropped, so it resumes the one it names.
        new("grok", ["grok"], ["grok"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume"], WithValue: [], Bare: ["--continue", "-c", "--fork-session"], PromptFlags: [], PromptChecked: true),
        new("kimi", ["kimi"], ["kimi", "kimi-code"], ResumeAt.End, "--session",
            MaybeValue: ["--session", "-S", "--resume", "-r"], WithValue: [], Bare: ["--continue", "-c"], PromptFlags: []),
        new("vibe", ["vibe"], ["vibe", "mistral-vibe"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume"], WithValue: [], Bare: ["--continue", "-c"], PromptFlags: [], PromptChecked: true),
        new("cursor", ["cursor-agent"], ["cursor-agent"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume"], WithValue: [], Bare: ["--continue"], PromptFlags: [], PromptChecked: true),
        // kiro-cli chat --resume-id <id>; -r takes no id (the folder's latest).
        new("kiro", ["kiro-cli"], ["kiro-cli"], ResumeAt.End, "--resume-id",
            MaybeValue: [], WithValue: ["--resume-id"], Bare: ["--resume", "-r", "--resume-picker"], PromptFlags: [], Subcommand: "chat", PromptChecked: true),
        // pi --session <id> resumed live (1.9.1, 2026-12-12); -r opens a picker.
        new("pi", ["pi"], ["pi-coding-agent", "pi"], ResumeAt.End, "--session",
            MaybeValue: [], WithValue: ["--session", "--session-id", "--fork"], Bare: ["--continue", "-c", "--resume", "-r"], PromptFlags: [], PromptChecked: true),
        // junie --session-id <id> resumed live (26.12.1, 2026-12-12); --resume alone takes the latest and
        // --fork-session copies the session into a new one, so both go.
        new("junie", ["junie"], ["junie"], ResumeAt.End, "--session-id",
            MaybeValue: [], WithValue: ["--session-id"], Bare: ["--resume", "--fork-session"], PromptFlags: []),
        // hermes --resume <id> resumed live (1.0.2, 2026-12-12), as it says at exit; its process is a python -c
        // launcher, so it is recorded by the terminal's own command.
        new("hermes", ["hermes"], [], ResumeAt.End, "--resume",
            MaybeValue: ["--continue", "-c"], WithValue: ["--resume", "-r"], Bare: [], PromptFlags: []),
        // cline --id <rootSessionId> resumed live (3.0.76, 2026-12-12); it runs as node …/bin/cline. Its -c is
        // --cwd, not a session. A first prompt is positional, as far as its --help says (not run).
        new("cline", ["cline"], ["cline"], ResumeAt.End, "--id",
            MaybeValue: [], WithValue: ["--id"], Bare: [], PromptFlags: []),
        // reasonix --resume <id> resumed live (2.61.0, 2026-12-12); it runs as node …/bin/reasonix. A bare -r
        // opens a picker.
        new("reasonix", ["reasonix"], ["reasonix"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume", "-r"], WithValue: [], Bare: ["--continue", "-c"], PromptFlags: []),
        // agy --conversation <id> resumed live (1.5.29, 2026-12-12), and agy prints it at exit; --resume and
        // -r are its aliases. It reports as antigravity.
        new("antigravity", ["agy"], [], ResumeAt.End, "--conversation",
            MaybeValue: [], WithValue: ["--conversation", "--resume", "-r"], Bare: ["--continue", "-c"], PromptFlags: ["-i", "--prompt-interactive"], PromptChecked: true),
        // openhands --resume <id> resumed live (1.16.0, 2026-12-12); it runs as python …/bin/openhands, a script.
        new("openhands", ["openhands"], ["openhands"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume"], WithValue: [], Bare: ["--last"], PromptFlags: ["-t", "--task"], PromptChecked: true),
        // goose session --resume --session-id <id> resumed live (1.63.0, 2026-12-12); --session-id alone is refused.
        new("goose", ["goose"], [], ResumeAt.End, "--session-id",
            MaybeValue: [], WithValue: ["--session-id", "--name", "-n", "--path"], Bare: ["--resume", "-r", "--fork"], PromptFlags: [],
            Subcommand: "session", ResumeFlag: "--resume"),
        // --resume <id> resumed live (0.29, 2026-12-12); -p is one-shot, so only -i starts a session with a prompt.
        new("qwen", ["qwen"], ["qwen", "qwen-code"], ResumeAt.End, "--resume",
            MaybeValue: ["--resume", "-r"], WithValue: [], Bare: ["--continue", "-c"], PromptFlags: ["-i", "--prompt-interactive"], PromptChecked: true),
    ];

    /// <summary>The row of the agent <paramref name="argv"/> runs, by its program's name or its script's folder.</summary>
    public static AgentRow? Of(IReadOnlyList<string> argv)
    {
        if (argv.Count == 0)
            return null;
        var name = ProgramName(argv[0]).ToLowerInvariant();
        return Rows.FirstOrDefault(r => r.Programs.Contains(name))
            ?? Rows.FirstOrDefault(r => r.Scripts.Count > 0 && argv.Skip(1)
                .Any(a => a.Split('/', '\\').Any(part => r.Scripts.Contains(part.ToLowerInvariant()))));
    }

    /// <summary>
    /// True when the agent recorded (<paramref name="recorded"/>) is the terminal's own program
    /// (<paramref name="terminal"/>, what the core started: <c>hc run codex</c>; a Linux core names the agent
    /// itself) rather than a command typed into its shell. Starting it again then runs it directly and types
    /// nothing: typed, the agent would get its own name as a message. The same agent counts too
    /// (<see cref="Of"/>): the core names <c>gemini</c>, its process is <c>node …/bin/gemini</c>.
    /// </summary>
    public static bool RunsItself(IReadOnlyList<string> terminal, IReadOnlyList<string>? recorded) =>
        recorded is { Count: > 0 } && terminal.Count > 0
        && (string.Equals(ProgramName(terminal[0]), ProgramName(recorded[0]), StringComparison.OrdinalIgnoreCase)
            || Of(terminal) is { } agent && agent == Of(recorded));

    /// <summary>
    /// True when an agent ran but no session it can resume was recorded: it reported
    /// (<paramref name="reported"/>, OSC 7501) with nothing recorded, or what was recorded
    /// (<paramref name="recorded"/>) names no session (<see cref="ResumedIn"/>; an agent with no resume of its
    /// own names none). Started again it would begin a new session, never the one that ended; and
    /// <c>--continue</c> opens the wrong one when two share a folder (owner, 2026-12-11). A program no agent
    /// reported in starts again as it was. The app's <i>Start again</i> and <c>peguwire again</c> both refuse by it.
    /// </summary>
    public static bool ResumesNothing(IReadOnlyList<string>? recorded, bool reported) =>
        recorded is { Count: > 0 } ? ResumedIn(recorded) is null : reported;

    /// <summary>
    /// The program's name without folder or extension, from a path of either kind of computer, read on
    /// either (<c>C:\x\pwsh.exe</c> and <c>/usr/bin/bash</c> give <c>pwsh</c> and <c>bash</c>; a name that
    /// is only an extension, <c>.bashrc</c>, stays as it is).
    /// </summary>
    public static string ProgramName(string path)
    {
        var name = path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
        return name.LastIndexOf('.') is > 0 and var dot ? name[..dot] : name;
    }

    /// <summary>
    /// How many words of <paramref name="argv"/> run the agent: its program (1), or an interpreter up to
    /// and with the script (<c>node …/bin/pi</c>: 2). What follows is the agent's own arguments.
    /// </summary>
    static int Head(AgentRow row, IReadOnlyList<string> argv)
    {
        if (row.Programs.Contains(ProgramName(argv[0]).ToLowerInvariant()))
            return 1;
        for (var i = 1; i < argv.Count; i++)
            if (argv[i].Split('/', '\\').Any(part => row.Scripts.Contains(part.ToLowerInvariant())))
                return i + 1;
        return 1;
    }

    /// <summary>The row of a reporting agent, by its name on the label.</summary>
    public static AgentRow? ForAgent(string? agent) => Rows.FirstOrDefault(r => r.Agent == agent);

    /// <summary>The session <paramref name="argv"/> resumes, when it is one its agent's resume takes.</summary>
    public static string? ResumedIn(IReadOnlyList<string> argv)
    {
        if (Of(argv) is not { } row)
            return null;
        string? id = null;
        var head = Head(row, argv);
        if (row.At == ResumeAt.AfterProgram)
            id = argv.Count > head + 1 && argv[head] == row.ResumeWord ? argv[head + 1] : null;
        else
            for (var i = argv.Count - 1; i >= head && id is null; i--)
            {
                var a = argv[i];
                if (Chooses(row, a) && !row.Bare.Contains(a) && i + 1 < argv.Count)
                    id = argv[i + 1];
                else if (a.IndexOf('=') is > 0 and var eq && Chooses(row, a[..eq]))
                    id = a[(eq + 1)..];
            }
        return SessionIds.Resumable(row.Agent, id) ? id : null;
    }

    /// <summary>
    /// <paramref name="argv"/> resuming session <paramref name="id"/>: whatever chose a session gives way to its
    /// agent's resume, and its starting prompt is dropped, so the session does not get it twice. Null when
    /// the program has no row or the id is not one its resume takes: then nothing is resumed.
    /// </summary>
    public static IReadOnlyList<string>? Resuming(IReadOnlyList<string> argv, string id)
    {
        if (Of(argv) is not { } row || !SessionIds.Resumable(row.Agent, id))
            return null;
        var result = Without(row, argv, prompt: true);
        if (row.At == ResumeAt.AfterProgram)
        {
            var head = Head(row, argv);
            result.Insert(head, row.ResumeWord);
            result.Insert(head + 1, id);
        }
        else
        {
            // goose alone starts a session too, but resumes only as goose session.
            var head = Head(row, argv);
            if (row.Subcommand is { } sub && (result.Count <= head || result[head] != sub))
                result.Insert(head, sub);
            if (row.ResumeFlag is { } flag)
                result.Add(flag);
            result.Add(row.ResumeWord);
            result.Add(id);
        }
        return result;
    }

    /// <summary>
    /// <paramref name="argv"/> starting a new session: what would bring the old one back is dropped, and so is
    /// its starting prompt (a new one follows). A program without a row loses only the arguments every
    /// known agent reads the same way.
    /// </summary>
    public static IReadOnlyList<string> Fresh(IReadOnlyList<string> argv) =>
        Of(argv) is { } row ? Without(row, argv, prompt: true) : Unknown(argv);

    /// <summary>
    /// <paramref name="argv"/> with <paramref name="prompt"/> as the agent's first prompt in an interactive
    /// session, its own way (each proved live, design 33 §5.1); null for a program without a row.
    /// </summary>
    public static IReadOnlyList<string>? WithFirstPrompt(IReadOnlyList<string> argv, string prompt)
    {
        if (Of(argv) is not { } row)
            return null;
        var result = argv.ToList();
        if (!row.PositionalPrompt)
            result.Add(row.PromptFlags[0]);
        result.Add(prompt);
        return result;
    }

    static bool Chooses(AgentRow row, string a) => row.MaybeValue.Contains(a) || row.WithValue.Contains(a) || row.Bare.Contains(a);

    static List<string> Without(AgentRow row, IReadOnlyList<string> argv, bool prompt)
    {
        // The program, or an interpreter and its script, stay as they are.
        var first = Head(row, argv);
        var result = argv.Take(first).ToList();
        var start = first;
        // Codex's resume [<id>|--last] right after the program.
        if (row.At == ResumeAt.AfterProgram && argv.Count > first && argv[first] == row.ResumeWord)
            start = argv.Count > first + 1 && (argv[first + 1] == "--last" || !argv[first + 1].StartsWith('-')) ? first + 2 : first + 1;
        // Kiro's chat stays where it is.
        if (row.Subcommand is { } sub && argv.Count > first && argv[first] == sub)
        {
            result.Add(sub);
            start = first + 1;
        }
        var head = result.Count;
        for (var i = start; i < argv.Count; i++)
        {
            var a = argv[i];
            var eq = a.IndexOf('=');
            var name = eq > 0 ? a[..eq] : a;
            if (eq > 0 && (Chooses(row, name) || (prompt && row.PromptFlags.Contains(name))))
                continue;
            if (row.Bare.Contains(a))
                continue;
            if (row.WithValue.Contains(a) || (prompt && row.PromptFlags.Contains(a)))
            {
                i++;
                continue;
            }
            if (row.MaybeValue.Contains(a))
            {
                if (i + 1 < argv.Count && !argv[i + 1].StartsWith('-'))
                    i++;
                continue;
            }
            result.Add(a);
        }

        // A positional prompt is dropped only when it is all that follows the program (claude "do X"):
        // further along, telling a prompt from an option's value needs every option (owner, 2026-11-30).
        if (prompt && row.PositionalPrompt && result.Count == head + 1 && !result[head].StartsWith('-'))
            result.RemoveAt(head);
        return result;
    }

    /// <summary>The arguments every known agent reads as choosing a session: <c>--resume [id]</c>, <c>-r [id]</c>, <c>--resume=</c>, <c>--continue</c>.</summary>
    static List<string> Unknown(IReadOnlyList<string> argv)
    {
        var fresh = new List<string>();
        for (var i = 0; i < argv.Count; i++)
        {
            var a = argv[i];
            if (i > 0 && a is "--resume" or "-r")
            {
                if (i + 1 < argv.Count && !argv[i + 1].StartsWith('-'))
                    i++;
                continue;
            }
            if (i > 0 && (a is "--continue" || a.StartsWith("--resume=", StringComparison.Ordinal)))
                continue;
            fresh.Add(a);
        }
        return fresh;
    }
}
