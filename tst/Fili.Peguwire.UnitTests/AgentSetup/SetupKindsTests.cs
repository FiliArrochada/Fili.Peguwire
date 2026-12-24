using Fili.Peguwire.AgentSetup;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Every agent's setup as it was before its switches became one table (design patterns P2): its folder,
/// settings file, companion file, skill file, title, whether its file is a program and whether it has a
/// companion file, on Windows and on Linux. A line changed here moves a person's settings.
/// </summary>
public sealed class SetupKindsTests
{
    static readonly ComputerPlaces Windows = new(true, "win-x64", @"C:\Users\me", @"C:\Users\me\AppData\Local", @"C:\Users\me\.config", null, null, null);
    static readonly ComputerPlaces Linux = new(false, "linux-x64", "/home/me", "/home/me/.local/share", "/home/me/.config", null, null, null);

    static string Line(ComputerPlaces places, SetupAgent a) =>
        $"{places.Windows}|{a}|{places.AgentDir(a)}|{places.SettingsFile(a)}|{places.CompanionFile(a)}|{places.SkillFile(a)}|{AgentSetupRowViewModel.TitleOf(a)}|{SetupPlans.Executable(a)}|{SetupPlans.Companion(a, "R") is not null}";

    [Fact]
    public void Every_agent_setup_knows_is_set_up_once_and_is_an_agent_peguwire_knows()
    {
        Assert.Equal(Enum.GetValues<SetupAgent>(), SetupPlans.Kinds.Select(k => k.Agent));
        Assert.Equal(Fili.Peguwire.Agents.AgentKinds.All.Select(k => k.Name).Order(), SetupPlans.Kinds.Select(k => k.Name).Order());
        Assert.Equal(ComputerPlaces.Name(SetupAgent.OpenHands), SetupPlans.Kind(SetupAgent.OpenHands).Name);
    }

    [Fact]
    public void Every_agents_folders_files_and_title_are_where_they_were()
    {
        var expected = """
        True|Claude|C:\Users\me\.claude|C:\Users\me\.claude\settings.json||C:\Users\me\.claude\skills\peguwire\SKILL.md|Claude Code|False|False
        True|Codex|C:\Users\me\.codex|C:\Users\me\.codex\config.toml||C:\Users\me\.codex\skills\peguwire\SKILL.md|Codex|False|False
        True|Gemini|C:\Users\me\.gemini|C:\Users\me\.gemini\settings.json||C:\Users\me\.gemini\skills\peguwire\SKILL.md|Gemini CLI|False|False
        True|OpenCode|C:\Users\me\.config\opencode|C:\Users\me\.config\opencode\plugin\peguwire.js||C:\Users\me\.config\opencode\skills\peguwire\SKILL.md|OpenCode|False|False
        True|Copilot|C:\Users\me\.copilot|C:\Users\me\.copilot\hooks\peguwire.json||C:\Users\me\.copilot\skills\peguwire\SKILL.md|Copilot CLI|False|False
        True|Kilo|C:\Users\me\.config\kilo|C:\Users\me\.config\kilo\plugin\peguwire.js|||Kilo CLI|False|False
        True|Qwen|C:\Users\me\.qwen|C:\Users\me\.qwen\settings.json|||Qwen Code|False|False
        True|Droid|C:\Users\me\.factory|C:\Users\me\.factory\settings.json|||Droid|False|False
        True|Grok|C:\Users\me\.grok|C:\Users\me\.grok\hooks\peguwire.json|||Grok Build|False|False
        True|Kimi|C:\Users\me\.kimi-code|C:\Users\me\.kimi-code\config.toml|||Kimi Code|False|False
        True|Vibe|C:\Users\me\.vibe|C:\Users\me\.vibe\hooks.toml|||Mistral Vibe|False|False
        True|Cursor|C:\Users\me\.cursor|C:\Users\me\.cursor\hooks.json|||Cursor CLI|False|False
        True|Kiro|C:\Users\me\.kiro|C:\Users\me\.kiro\hooks\peguwire.json|||Kiro CLI|False|False
        True|Pi|C:\Users\me\.pi\agent|C:\Users\me\.pi\agent\extensions\peguwire.js|||Pi|False|False
        True|Junie|C:\Users\me\.junie|C:\Users\me\.junie\config.json|||Junie|False|False
        True|Goose|C:\Users\me\.config\goose|C:\Users\me\.agents\plugins\peguwire\hooks\hooks.json|C:\Users\me\.agents\plugins\peguwire\.goose-plugin\plugin.json||Goose|False|True
        True|OpenHands|C:\Users\me\.openhands|C:\Users\me\.openhands\hooks.json|||OpenHands CLI|False|False
        True|Hermes|C:\Users\me\.hermes|C:\Users\me\.hermes\config.yaml|||Hermes Agent|False|False
        True|Cline|C:\Users\me\.cline|C:\Users\me\.cline\hooks\TaskComplete|C:\Users\me\.cline\hooks\TaskStart||Cline|True|True
        True|Reasonix|C:\Users\me\AppData\Roaming\reasonix|C:\Users\me\AppData\Roaming\reasonix\settings.json|||Reasonix|False|False
        True|Antigravity|C:\Users\me\.gemini\antigravity-cli|C:\Users\me\.gemini\config\hooks.json||C:\Users\me\.gemini\config\skills\peguwire\SKILL.md|Antigravity CLI|False|False
        False|Claude|/home/me/.claude|/home/me/.claude/settings.json||/home/me/.claude/skills/peguwire/SKILL.md|Claude Code|False|False
        False|Codex|/home/me/.codex|/home/me/.codex/config.toml||/home/me/.codex/skills/peguwire/SKILL.md|Codex|False|False
        False|Gemini|/home/me/.gemini|/home/me/.gemini/settings.json||/home/me/.gemini/skills/peguwire/SKILL.md|Gemini CLI|False|False
        False|OpenCode|/home/me/.config/opencode|/home/me/.config/opencode/plugin/peguwire.js||/home/me/.config/opencode/skills/peguwire/SKILL.md|OpenCode|False|False
        False|Copilot|/home/me/.copilot|/home/me/.copilot/hooks/peguwire.json||/home/me/.copilot/skills/peguwire/SKILL.md|Copilot CLI|False|False
        False|Kilo|/home/me/.config/kilo|/home/me/.config/kilo/plugin/peguwire.js|||Kilo CLI|False|False
        False|Qwen|/home/me/.qwen|/home/me/.qwen/settings.json|||Qwen Code|False|False
        False|Droid|/home/me/.factory|/home/me/.factory/settings.json|||Droid|False|False
        False|Grok|/home/me/.grok|/home/me/.grok/hooks/peguwire.json|||Grok Build|False|False
        False|Kimi|/home/me/.kimi-code|/home/me/.kimi-code/config.toml|||Kimi Code|False|False
        False|Vibe|/home/me/.vibe|/home/me/.vibe/hooks.toml|||Mistral Vibe|False|False
        False|Cursor|/home/me/.cursor|/home/me/.cursor/hooks.json|||Cursor CLI|False|False
        False|Kiro|/home/me/.kiro|/home/me/.kiro/hooks/peguwire.json|||Kiro CLI|False|False
        False|Pi|/home/me/.pi/agent|/home/me/.pi/agent/extensions/peguwire.js|||Pi|False|False
        False|Junie|/home/me/.junie|/home/me/.junie/config.json|||Junie|False|False
        False|Goose|/home/me/.config/goose|/home/me/.agents/plugins/peguwire/hooks/hooks.json|/home/me/.agents/plugins/peguwire/.goose-plugin/plugin.json||Goose|False|True
        False|OpenHands|/home/me/.openhands|/home/me/.openhands/hooks.json|||OpenHands CLI|False|False
        False|Hermes|/home/me/.hermes|/home/me/.hermes/config.yaml|||Hermes Agent|False|False
        False|Cline|/home/me/.cline|/home/me/.cline/hooks/TaskComplete|/home/me/.cline/hooks/TaskStart||Cline|True|True
        False|Reasonix|/home/me/.reasonix|/home/me/.reasonix/settings.json|||Reasonix|False|False
        False|Antigravity|/home/me/.gemini/antigravity-cli|/home/me/.gemini/config/hooks.json||/home/me/.gemini/config/skills/peguwire/SKILL.md|Antigravity CLI|False|False
        """.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);

        Assert.Equal(expected, new[] { Windows, Linux }.SelectMany(p => Enum.GetValues<SetupAgent>().Select(a => Line(p, a))));
    }
}
