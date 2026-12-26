namespace Fili.Peguwire.AgentSetup;

/// <summary>
/// How Peguwire sets up one agent's reporting, in one place (design patterns P2; the agent itself is its
/// <c>AgentKind</c>, by the same name): its title, its own folder, the settings file the plan changes and
/// the plan, a second file some need and its text, the skill file *Teach agents Peguwire* writes, and
/// whether its files are programs. Each place takes the computer's places and the agent's folder.
/// </summary>
/// <param name="Dir">Its own folder; it is installed (has run) when that exists.</param>
/// <param name="Settings">The file setup changes (user-wide: every project of the person's).</param>
/// <param name="Plan">The plan for that file, read as its text (null: missing), with the reporter's path.</param>
/// <param name="CompanionFile">Where <paramref name="Companion"/>'s file goes, beside the settings file; null for an agent with one file.</param>
/// <param name="Companion">The text of that second file, Peguwire's own, for the reporter's path.</param>
/// <param name="Skill">Where *Teach agents Peguwire* writes its skill; null for an agent with no skills of its own (not offered).</param>
/// <param name="Executable">Its files are programs it runs: made executable, on Unix only.</param>
/// <param name="Mcp">Where Settings › Agents adds Peguwire's MCP server (D104); null where it is not offered.</param>
public sealed record SetupKind(
    SetupAgent Agent,
    string Title,
    Func<ComputerPlaces, string> Dir,
    Func<ComputerPlaces, string, string> Settings,
    Func<string?, string, SetupPlan> Plan,
    Func<ComputerPlaces, string, string>? CompanionFile = null,
    Func<string, string>? Companion = null,
    Func<ComputerPlaces, string, string>? Skill = null,
    bool Executable = false,
    McpSettings? Mcp = null)
{
    /// <summary>Its name in records and on the command line (<c>setup/&lt;name&gt;.json</c>), the agent's reporting name: frozen.</summary>
    public string Name => Agent.ToString().ToLowerInvariant();
}

public static partial class SetupPlans
{
    /// <summary>Every agent setup knows, in <see cref="SetupAgent"/>'s order: adding one is a row here.</summary>
    public static readonly IReadOnlyList<SetupKind> Kinds = MakeKinds();

    /// <summary>
    /// The rows, made by a method rather than written as the field's initializer: they name the event lists,
    /// static fields of another part of this class, whose order of initialization across parts is not fixed.
    /// </summary>
    static IReadOnlyList<SetupKind> MakeKinds() =>
    [
        new(SetupAgent.Claude, "Claude Code", p => p.ClaudeDir ?? p.Join(p.Home, ".claude"), (p, d) => p.Join(d, "settings.json"),
            (text, reporter) => JsonHooks(text, reporter, "claude", ClaudeEvents, statusLine: true), Skill: OwnSkills, Mcp: ClaudeMcp),
        new(SetupAgent.Codex, "Codex", p => p.CodexDir ?? p.Join(p.Home, ".codex"), (p, d) => p.Join(d, "config.toml"),
            CodexToml, Skill: OwnSkills, Mcp: CodexMcp),
        new(SetupAgent.Gemini, "Gemini CLI", p => p.Join(p.Home, ".gemini"), (p, d) => p.Join(d, "settings.json"),
            (text, reporter) => JsonHooks(text, reporter, "gemini", GeminiEvents, statusLine: false),
            Skill: (p, _) => p.Join(p.Home, ".gemini", "skills", Workspaces.AgentSkill.Name, "SKILL.md"), Mcp: GeminiMcp),
        new(SetupAgent.OpenCode, "OpenCode", p => p.Join(p.Config, "opencode"), (p, d) => p.Join(d, "plugin", "peguwire.js"),
            (text, reporter) => OwnFile(text, OpenCodePlugin(reporter)), Skill: OwnSkills, Mcp: OpenCodeMcp),
        new(SetupAgent.Copilot, "Copilot CLI", p => p.CopilotDir ?? p.Join(p.Home, ".copilot"), (p, d) => p.Join(d, "hooks", "peguwire.json"),
            (text, reporter) => OwnFile(text, CopilotHooks(reporter)), Skill: OwnSkills, Mcp: CopilotMcp),
        new(SetupAgent.Kilo, "Kilo CLI", p => p.Join(p.Config, "kilo"), (p, d) => p.Join(d, "plugin", "peguwire.js"),
            (text, reporter) => OwnFile(text, OpenCodePlugin(reporter, "kilo")),
            Skill: (p, _) => p.Join(p.Home, ".kilo", "skills", Workspaces.AgentSkill.Name, "SKILL.md"), Mcp: KiloMcp),
        new(SetupAgent.Qwen, "Qwen Code", p => p.Join(p.Home, ".qwen"), (p, d) => p.Join(d, "settings.json"),
            (text, reporter) => JsonHooks(text, reporter, "qwen", HookAgentEvents, statusLine: false), Skill: OwnSkills, Mcp: QwenMcp),
        new(SetupAgent.Droid, "Droid", p => p.Join(p.Home, ".factory"), (p, d) => p.Join(d, "settings.json"),
            (text, reporter) => JsonHooks(text, reporter, "droid", HookAgentEvents, statusLine: false), Skill: OwnSkills, Mcp: DroidMcp),
        new(SetupAgent.Grok, "Grok Build", p => p.Join(p.Home, ".grok"), (p, d) => p.Join(d, "hooks", "peguwire.json"),
            (text, reporter) => OwnFile(text, ClaudeShapedHooksFile(reporter, "grok")), Mcp: GrokMcp),
        new(SetupAgent.Kimi, "Kimi Code", p => p.Join(p.Home, ".kimi-code"), (p, d) => p.Join(d, "config.toml"),
            (text, reporter) => TomlHookTables(text, reporter, "kimi", HookAgentEvents,
                (ev, command) => ["event = " + TomlString(ev), "command = " + TomlString(command)]), Skill: OwnSkills, Mcp: KimiMcp),
        new(SetupAgent.Vibe, "Mistral Vibe", p => p.Join(p.Home, ".vibe"), (p, d) => p.Join(d, "hooks.toml"),
            (text, reporter) => TomlHookTables(text, reporter, "vibe", VibeEvents,
                (ev, command) => ev == "post_agent"
                    // The main agent's turns only: it also fires after every subagent's.
                    ? ["name = " + TomlString("peguwire-" + ev), "type = " + TomlString(ev), "match = \"main\"", "command = " + TomlString(command)]
                    : ["name = " + TomlString("peguwire-" + ev), "type = " + TomlString(ev), "command = " + TomlString(command)]), Skill: OwnSkills, Mcp: VibeMcp),
        new(SetupAgent.Cursor, "Cursor CLI", p => p.Join(p.Home, ".cursor"), (p, d) => p.Join(d, "hooks.json"),
            (text, reporter) => OwnFile(text, CursorHooks(reporter)), Skill: OwnSkills, Mcp: CursorMcp),
        new(SetupAgent.Kiro, "Kiro CLI", p => p.Join(p.Home, ".kiro"), (p, d) => p.Join(d, "hooks", "peguwire.json"),
            (text, reporter) => OwnFile(text, KiroHooks(reporter)), Skill: OwnSkills, Mcp: KiroMcp),
        new(SetupAgent.Pi, "Pi", p => p.Join(p.Home, ".pi", "agent"), (p, d) => p.Join(d, "extensions", "peguwire.js"),
            (text, reporter) => OwnFile(text, PiExtension(reporter)), Skill: OwnSkills, Mcp: PiMcp),
        // Claude's shape in Junie's own config.json, shared with its other settings.
        new(SetupAgent.Junie, "Junie", p => p.Join(p.Home, ".junie"), (p, d) => p.Join(d, "config.json"),
            (text, reporter) => JsonHooks(text, reporter, "junie", JunieEvents, statusLine: false), Skill: OwnSkills, Mcp: JunieMcp),
        // Goose's own settings (installed when there); its hooks go in a plugin of Peguwire's own under
        // ~/.agents: this hooks file, and the manifest beside it (the companion file).
        new(SetupAgent.Goose, "Goose", p => p.Join(p.Config, "goose"), (p, _) => p.Join(p.Home, ".agents", "plugins", "peguwire", "hooks", "hooks.json"),
            (text, reporter) => OwnFile(text, ClaudeShapedHooksFile(reporter, "goose", GooseEvents)),
            CompanionFile: (p, _) => p.Join(p.Home, ".agents", "plugins", "peguwire", ".goose-plugin", "plugin.json"),
            Companion: _ => GooseManifest(),
            // Its skills in its own folder (seen read live, 2026-12-24), never ~/.agents/skills, which other agents read too.
            Skill: OwnSkills, Mcp: GooseMcp),
        // Claude's shape in ~/.openhands/hooks.json; an entry with no matcher matches every tool.
        new(SetupAgent.OpenHands, "OpenHands CLI", p => p.Join(p.Home, ".openhands"), (p, d) => p.Join(d, "hooks.json"),
            (text, reporter) => JsonHooks(text, reporter, "openhands", OpenHandsEvents, statusLine: false), Skill: OwnSkills, Mcp: OpenHandsMcp),
        new(SetupAgent.Hermes, "Hermes Agent", p => p.Join(p.Home, ".hermes"), (p, d) => p.Join(d, "config.yaml"),
            (text, reporter) => YamlHooks(text, reporter, "hermes", HermesEvents), Skill: OwnSkills, Mcp: HermesMcp),
        // A program per event in ~/.cline/hooks: this one ends a turn; its start is the companion.
        new(SetupAgent.Cline, "Cline", p => p.Join(p.Home, ".cline"), (p, d) => p.Join(d, "hooks", "TaskComplete"),
            (text, reporter) => OwnFile(text, ClineHook(reporter, "TaskComplete")),
            CompanionFile: (p, d) => p.Join(d, "hooks", "TaskStart"),
            Companion: reporter => ClineHook(reporter, "TaskStart"), Mcp: ClineMcp,
            Skill: OwnSkills, Executable: true),
        // Its home: %APPDATA%\reasonix on Windows (its CONFIG_PATHS), ~/.reasonix elsewhere. Its settings.json:
        // each event a list of {command, timeout}.
        new(SetupAgent.Reasonix, "Reasonix", p => p.Windows ? p.Join(p.Home, "AppData", "Roaming", "reasonix") : p.Join(p.Home, ".reasonix"),
            (p, d) => p.Join(d, "settings.json"),
            (text, reporter) => JsonHooks(text, reporter, "reasonix", ReasonixEvents, statusLine: false,
                entry: command => $"{{\"command\": {Json(command)}, \"timeout\": {ReasonixTimeoutMs}}}"), Mcp: ReasonixMcp),
        // Its own folder (installed when there); its hooks are a named hook of Peguwire's own in
        // ~/.gemini/config/hooks.json, which it shares, beside the person's; its skills apart from Gemini CLI's.
        new(SetupAgent.Antigravity, "Antigravity CLI", p => p.Join(p.Home, ".gemini", "antigravity-cli"),
            (p, _) => p.Join(p.Home, ".gemini", "config", "hooks.json"),
            AntigravityHooks,
            Skill: (p, _) => p.Join(p.Home, ".gemini", "config", "skills", Workspaces.AgentSkill.Name, "SKILL.md"),
            Mcp: AntigravityMcp),
    ];

    /// <summary>The setup of <paramref name="agent"/>.</summary>
    public static SetupKind Kind(SetupAgent agent) =>
        Kinds.FirstOrDefault(k => k.Agent == agent) ?? throw new ArgumentOutOfRangeException(nameof(agent));

    /// <summary><c>peguwire/SKILL.md</c> in the agent's own user-wide skills folder.</summary>
    static string OwnSkills(ComputerPlaces p, string dir) => p.Join(dir, "skills", Workspaces.AgentSkill.Name, "SKILL.md");

    /// <summary>
    /// Goose's plugin manifest: Goose reads hooks only from a plugin, a manifest and a hooks file. It says
    /// only whose it is, so it never changes with the reporter.
    /// </summary>
    static string GooseManifest() => $$"""
        {
          "name": "peguwire",
          "version": "1.0.0",
          "description": "{{OwnMark}} (Settings > Agents) and deletes it on Remove: it reports this agent's state to Peguwire."
        }

        """.Replace("\r\n", "\n");
}
