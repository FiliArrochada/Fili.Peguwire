namespace Fili.Peguwire.Agents;

/// <summary>
/// What Peguwire knows of one agent, in one place (design patterns P2): its command line
/// (<see cref="Session"/>, design 32 §3), the session ids its resume takes (<see cref="SessionId"/>), what its
/// reporter counts, and the identity colour comparisons give it. Its name is the reporting name on label
/// <c>peguwire.agent</c>.
/// </summary>
/// <param name="Session">How its command line chooses a session and takes a first prompt.</param>
/// <param name="SessionId">Whether an id is one its resume takes: only the exact shape the agent makes (seen live), never anything that starts with <c>-</c>.</param>
/// <param name="CountsCompactions">Its reporter counts compactions: elsewhere the history's 0 means "not counted", never "none".</param>
/// <param name="CountsLimits">Its reporter says when a usage limit stopped a turn.</param>
/// <param name="Accent">Its identity colour in comparisons, an index into the app's identity palette; null: one taken from its name.</param>
public sealed record AgentKind(AgentRow Session, Func<string, bool> SessionId, bool CountsCompactions = false, bool CountsLimits = false, int? Accent = null)
{
    /// <summary>Its reporting name, as on label <c>peguwire.agent</c>.</summary>
    public string Name => Session.Agent;
}

/// <summary>
/// Every agent Peguwire knows, one <see cref="AgentKind"/> each: adding an agent is a row here, and what reads
/// agents by name reads this (<see cref="AgentSessions"/>, <see cref="SessionIds"/>, the app's statistics and
/// comparisons). The command lines were each seen in the agent's own <c>--help</c> and, for the resume, live
/// (design 32 §5).
/// </summary>
public static class AgentKinds
{
    public static readonly IReadOnlyList<AgentKind> All =
    [
        new(new("claude", ["claude"], ["claude-code", "claude"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume", "-r"], WithValue: ["--session-id"], Bare: ["--continue", "-c"], PromptFlags: [], PromptChecked: true),
            SessionIds.Dashed, CountsCompactions: true, CountsLimits: true, Accent: 5),
        new(new("copilot", ["copilot"], ["copilot"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume", "-r"], WithValue: [], Bare: ["--continue"], PromptFlags: ["-i", "--interactive"], PromptChecked: true),
            SessionIds.Dashed, CountsCompactions: true, Accent: 1),
        // Gemini has no compaction hook (and its PreCompress fires every turn, so it is never counted).
        new(new("gemini", ["gemini"], ["gemini-cli", "gemini"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume", "-r"], WithValue: [], Bare: [], PromptFlags: ["-i", "--prompt-interactive"], PromptChecked: true),
            SessionIds.Dashed, Accent: 4),
        new(new("codex", ["codex"], ["codex"], ResumeAt.AfterProgram, "resume",
                MaybeValue: [], WithValue: [], Bare: [], PromptFlags: [], PromptChecked: true),
            SessionIds.Dashed, CountsCompactions: true, CountsLimits: true, Accent: 0),
        new(new("opencode", ["opencode"], ["opencode", "opencode-ai"], ResumeAt.End, "--session",
                MaybeValue: [], WithValue: ["--session", "-s"], Bare: ["--continue", "-c"], PromptFlags: ["--prompt"], PromptChecked: true),
            SessionIds.OpenCodeId, CountsCompactions: true, Accent: 3),
        // Made from OpenCode: the same flags (kilo --help, 7.8.40) and -s resumed live (2026-12-12); its ids are
        // OpenCode's (seen live 2026-12-12: ses_d963e2d5bffezWPRjjnZQdNYyz).
        new(new("kilo", ["kilo"], ["kilo", "@kilocode"], ResumeAt.End, "--session",
                MaybeValue: [], WithValue: ["--session", "-s"], Bare: ["--continue", "-c"], PromptFlags: ["--prompt"], PromptChecked: true),
            SessionIds.OpenCodeId, CountsCompactions: true),
        // Each resumed live by id on 2026-12-12 (design 32 §5); their --help for the rest.
        new(new("droid", ["droid"], ["droid"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume", "-r"], WithValue: ["--fork"], Bare: ["--last"], PromptFlags: [], PromptChecked: true),
            SessionIds.Dashed),
        // --fork-session makes a resume a new session: dropped, so it resumes the one it names.
        new(new("grok", ["grok"], ["grok"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume"], WithValue: [], Bare: ["--continue", "-c", "--fork-session"], PromptFlags: [], PromptChecked: true),
            SessionIds.Dashed),
        // Its ids: session_ and a dashed GUID (seen live 2026-12-12).
        new(new("kimi", ["kimi"], ["kimi", "kimi-code"], ResumeAt.End, "--session",
                MaybeValue: ["--session", "-S", "--resume", "-r"], WithValue: [], Bare: ["--continue", "-c"], PromptFlags: []),
            SessionIds.KimiId),
        new(new("vibe", ["vibe"], ["vibe", "mistral-vibe"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume"], WithValue: [], Bare: ["--continue", "-c"], PromptFlags: [], PromptChecked: true),
            SessionIds.Dashed),
        new(new("cursor", ["cursor-agent"], ["cursor-agent"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume"], WithValue: [], Bare: ["--continue"], PromptFlags: [], PromptChecked: true),
            SessionIds.Dashed),
        // kiro-cli chat --resume-id <id>; -r takes no id (the folder's latest). Its ids: sess_ and a dashed GUID
        // (seen live 2026-12-12).
        new(new("kiro", ["kiro-cli"], ["kiro-cli"], ResumeAt.End, "--resume-id",
                MaybeValue: [], WithValue: ["--resume-id"], Bare: ["--resume", "-r", "--resume-picker"], PromptFlags: [], Subcommand: "chat", PromptChecked: true),
            SessionIds.KiroId),
        // pi --session <id> resumed live (1.9.1, 2026-12-12); -r opens a picker.
        new(new("pi", ["pi"], ["pi-coding-agent", "pi"], ResumeAt.End, "--session",
                MaybeValue: [], WithValue: ["--session", "--session-id", "--fork"], Bare: ["--continue", "-c", "--resume", "-r"], PromptFlags: [], PromptChecked: true),
            SessionIds.Dashed),
        // junie --session-id <id> resumed live (26.12.1, 2026-12-12); --resume alone takes the latest and
        // --fork-session copies the session into a new one, so both go.
        new(new("junie", ["junie"], ["junie"], ResumeAt.End, "--session-id",
                MaybeValue: [], WithValue: ["--session-id"], Bare: ["--resume", "--fork-session"], PromptFlags: []),
            SessionIds.JunieId),
        // hermes --resume <id> resumed live (1.0.2, 2026-12-12), as it says at exit; its process is a python -c
        // launcher, so it is recorded by the terminal's own command.
        new(new("hermes", ["hermes"], [], ResumeAt.End, "--resume",
                MaybeValue: ["--continue", "-c"], WithValue: ["--resume", "-r"], Bare: [], PromptFlags: []),
            SessionIds.HermesId),
        // cline --id <rootSessionId> resumed live (3.0.76, 2026-12-12); it runs as node …/bin/cline. Its -c is
        // --cwd, not a session. A first prompt is positional, as far as its --help says (not run).
        new(new("cline", ["cline"], ["cline"], ResumeAt.End, "--id",
                MaybeValue: [], WithValue: ["--id"], Bare: [], PromptFlags: []),
            SessionIds.ClineId),
        // reasonix --resume <id> resumed live (2.61.0, 2026-12-12); it runs as node …/bin/reasonix. A bare -r
        // opens a picker.
        new(new("reasonix", ["reasonix"], ["reasonix"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume", "-r"], WithValue: [], Bare: ["--continue", "-c"], PromptFlags: []),
            SessionIds.ReasonixId),
        // agy --conversation <id> resumed live (1.5.29, 2026-12-12), and agy prints it at exit; --resume and
        // -r are its aliases. It reports as antigravity.
        new(new("antigravity", ["agy"], [], ResumeAt.End, "--conversation",
                MaybeValue: [], WithValue: ["--conversation", "--resume", "-r"], Bare: ["--continue", "-c"], PromptFlags: ["-i", "--prompt-interactive"], PromptChecked: true),
            SessionIds.AntigravityId),
        // openhands --resume <id> resumed live (1.16.0, 2026-12-12); it runs as python …/bin/openhands, a script.
        new(new("openhands", ["openhands"], ["openhands"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume"], WithValue: [], Bare: ["--last"], PromptFlags: ["-t", "--task"], PromptChecked: true),
            SessionIds.Dashed),
        // goose session --resume --session-id <id> resumed live (1.63.0, 2026-12-12); --session-id alone is refused.
        new(new("goose", ["goose"], [], ResumeAt.End, "--session-id",
                MaybeValue: [], WithValue: ["--session-id", "--name", "-n", "--path"], Bare: ["--resume", "-r", "--fork"], PromptFlags: [],
                Subcommand: "session", ResumeFlag: "--resume"),
            SessionIds.GooseId),
        // --resume <id> resumed live (0.29, 2026-12-12); -p is one-shot, so only -i starts a session with a prompt.
        new(new("qwen", ["qwen"], ["qwen", "qwen-code"], ResumeAt.End, "--resume",
                MaybeValue: ["--resume", "-r"], WithValue: [], Bare: ["--continue", "-c"], PromptFlags: ["-i", "--prompt-interactive"], PromptChecked: true),
            SessionIds.Dashed),
    ];

    /// <summary>The agent reporting as <paramref name="name"/>; null for one Peguwire does not know.</summary>
    public static AgentKind? Find(string? name) => All.FirstOrDefault(k => k.Name == name);
}
