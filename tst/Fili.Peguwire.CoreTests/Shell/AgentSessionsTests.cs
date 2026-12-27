using Fili.Peguwire.Agents;
using Fili.Peguwire.Common;

namespace Fili.Peguwire.UnitTests;

/// <summary>Each agent's row (design 32 §3): its resume, what a fresh start drops, its first prompt, its ids.</summary>
public sealed partial class AgentSessionsTests
{
    /// <summary>An OpenCode session id, seen live 2026-12-11.</summary>
    public const string OpenCode1 = "ses_d998f5b90ffeo8iBDB4I7xuYKV";

    static string[] Split(string argv) => argv.Split('|').Select(a => a switch { "G" => Guid1, "OC" => OpenCode1, _ => a }).ToArray();

    [Theory]
    [InlineData("claude|--model|opus", "claude|--model|opus|--resume|G", "G")]
    [InlineData("copilot|-i|do X|--model|gpt", "copilot|--model|gpt|--resume|G", "G")]
    [InlineData("gemini|-i|do X|-m|flash", "gemini|-m|flash|--resume|G", "G")]
    [InlineData("gemini|--resume|latest", "gemini|--resume|G", "G")]
    [InlineData("gemini|--prompt-interactive=do X", "gemini|--resume|G", "G")]
    // Codex resumes by a subcommand right after the program; its -c is --config, kept.
    [InlineData("codex|-m|gpt|-c|approval_policy=on-request", "codex|resume|G|-m|gpt|-c|approval_policy=on-request", "G")]
    [InlineData("codex|resume|--last|--search", "codex|resume|G|--search", "G")]
    [InlineData("codex|do X", "codex|resume|G", "G")]
    [InlineData("opencode|--model|x|--prompt|do X", "opencode|--model|x|--session|OC", "OC")]
    [InlineData("opencode|-s|ses_000000000000aaaaaaaaaaaaaa|-c", "opencode|--session|OC", "OC")]
    // Kilo is OpenCode's flags under its own name (seen live, 2026-12-12).
    [InlineData("kilo|-m|kilo/kilo-auto/free|--prompt|do X", "kilo|-m|kilo/kilo-auto/free|--session|OC", "OC")]
    [InlineData("kilo|-s|ses_000000000000aaaaaaaaaaaaaa", "kilo|--session|OC", "OC")]
    // Qwen Code: --resume <id> resumed live (0.29, 2026-12-12); -i gives the first prompt.
    [InlineData("qwen|-i|do X|-m|x", "qwen|-m|x|--resume|G", "G")]
    [InlineData("qwen|--continue", "qwen|--resume|G", "G")]
    // The rest resumed live on 2026-12-12, each its own way.
    [InlineData("droid|--fork|x|--last", "droid|--resume|G", "G")]
    [InlineData("grok|--fork-session|-c", "grok|--resume|G", "G")]
    [InlineData("kimi|-S|session_x|--yolo", "kimi|--yolo|--session|session_01a26669-d6a5-7070-bd83-facd9ebfc1ee", "session_01a26669-d6a5-7070-bd83-facd9ebfc1ee")]
    [InlineData("vibe|-c", "vibe|--resume|G", "G")]
    [InlineData("cursor-agent|--trust|--continue", "cursor-agent|--trust|--resume|G", "G")]
    [InlineData("pi|-c|--model|m", "pi|--model|m|--session|G", "G")]
    [InlineData("node|/home/u/.local/node/bin/pi|--session|x", "node|/home/u/.local/node/bin/pi|--session|G", "G")]
    // Run as a script, the script is never taken for a prompt; one after it still is.
    [InlineData("node|/home/u/.local/node/bin/pi", "node|/home/u/.local/node/bin/pi|--session|G", "G")]
    [InlineData("node|/u/lib/node_modules/@anthropic-ai/claude-code/cli.js|do X", "node|/u/lib/node_modules/@anthropic-ai/claude-code/cli.js|--resume|G", "G")]
    [InlineData("kiro-cli|chat|do X", "kiro-cli|chat|--resume-id|sess_91bc1fa3-4001-4c0a-97ed-85e01941d0b0", "sess_91bc1fa3-4001-4c0a-97ed-85e01941d0b0")]
    [InlineData("kiro-cli|chat|-r|--resume-id|sess_x", "kiro-cli|chat|--resume-id|sess_91bc1fa3-4001-4c0a-97ed-85e01941d0b0", "sess_91bc1fa3-4001-4c0a-97ed-85e01941d0b0")]
    [InlineData("junie|--resume|--model|m", "junie|--model|m|--session-id|session-261212-120158-xlye", "session-261212-120158-xlye")]
    [InlineData("bash|/home/u/.local/bin/junie|--fork-session|--session-id=x", "bash|/home/u/.local/bin/junie|--session-id|session-261212-120158-xlye", "session-261212-120158-xlye")]
    [InlineData("/u/.local/share/uv/tools/openhands/bin/python|/u/.local/bin/openhands|--resume|--last|-t|do X", "/u/.local/share/uv/tools/openhands/bin/python|/u/.local/bin/openhands|--resume|f782e6cb-2416-4f9f-ada3-74a45c4469bc", "f782e6cb-2416-4f9f-ada3-74a45c4469bc")]
    [InlineData("openhands|--override-with-envs", "openhands|--override-with-envs|--resume|f782e6cb-2416-4f9f-ada3-74a45c4469bc", "f782e6cb-2416-4f9f-ada3-74a45c4469bc")]
    [InlineData("hermes|-c|--provider|gemini|-m|m", "hermes|--provider|gemini|-m|m|--resume|local-26e2e4fc3e5815edc9f38d4f7e72da06273af8d3473f48b5b3e3c7e8b54a0527", "local-26e2e4fc3e5815edc9f38d4f7e72da06273af8d3473f48b5b3e3c7e8b54a0527")]
    [InlineData("hermes|-r|old|--yolo", "hermes|--yolo|--resume|local-26e2e4fc3e5815edc9f38d4f7e72da06273af8d3473f48b5b3e3c7e8b54a0527", "local-26e2e4fc3e5815edc9f38d4f7e72da06273af8d3473f48b5b3e3c7e8b54a0527")]
    // Cline as npm runs it; an old --id gives way, its -c (--cwd) is no session.
    [InlineData("node|/home/dev/.local/node/bin/cline|-y", "node|/home/dev/.local/node/bin/cline|-y|--id|1797083029470_4eeqf", "1797083029470_4eeqf")]
    [InlineData("cline|--id|1797083029470_aaaaa|-c|/w", "cline|-c|/w|--id|1797083029470_4eeqf", "1797083029470_4eeqf")]
    // Reasonix runs as node …/bin/reasonix (seen live, 2026-12-12); its -c continues, its -r may take a value.
    [InlineData("node|/home/dev/.local/node/bin/reasonix|--model|m|-c", "node|/home/dev/.local/node/bin/reasonix|--model|m|--resume|20261212-150158.198893509-gemini-3.5-flash-lite", "20261212-150158.198893509-gemini-3.5-flash-lite")]
    // Antigravity prints agy --conversation=<id> at exit; -i gives a first prompt, dropped on a resume.
    [InlineData("agy|--model|m|-i|do X", "agy|--model|m|--conversation|e31d9f94-a012-4064-863f-c62999e0bc0b", "e31d9f94-a012-4064-863f-c62999e0bc0b")]
    [InlineData("agy|--conversation=e31d9f94-a012-4064-863f-c62999e0bc00|-c", "agy|--conversation|e31d9f94-a012-4064-863f-c62999e0bc0b", "e31d9f94-a012-4064-863f-c62999e0bc0b")]
    [InlineData("agy|-r|x|--settings|{}", "agy|--settings|{}|--conversation|e31d9f94-a012-4064-863f-c62999e0bc0b", "e31d9f94-a012-4064-863f-c62999e0bc0b")]
    [InlineData("reasonix|-r|old|--effort|high", "reasonix|--effort|high|--resume|20261212-150158.198893509-gemini-3.5-flash-lite", "20261212-150158.198893509-gemini-3.5-flash-lite")]
    // Goose resumes only as goose session --resume --session-id; goose alone starts a session too.
    [InlineData("goose|session", "goose|session|--resume|--session-id|20261212_5", "20261212_5")]
    [InlineData("goose", "goose|session|--resume|--session-id|20261212_5", "20261212_5")]
    [InlineData("goose|session|-r|--name|x|--model|m", "goose|session|--model|m|--resume|--session-id|20261212_5", "20261212_5")]
    // Run as a script by an interpreter: the script's folder names the agent.
    [InlineData(@"node|C:\npm\node_modules\@anthropic-ai\claude-code\cli.js|--model|opus", @"node|C:\npm\node_modules\@anthropic-ai\claude-code\cli.js|--model|opus|--resume|G", "G")]
    [InlineData("node|/usr/lib/node_modules/@github/copilot/index.js|-i|do X", "node|/usr/lib/node_modules/@github/copilot/index.js|--resume|G", "G")]
    // npm's bin link, as Linux shows it running (seen live, 2026-12-12).
    [InlineData("node|/home/dev/.local/node/bin/gemini|--approval-mode|default", "node|/home/dev/.local/node/bin/gemini|--approval-mode|default|--resume|G", "G")]
    [InlineData("node|/usr/local/bin/claude|--model|opus", "node|/usr/local/bin/claude|--model|opus|--resume|G", "G")]
    public void Each_agent_resumes_its_own_way(string argv, string expected, string id) =>
        Assert.Equal(Split(expected), AgentSessions.Resuming(Split(argv), Split(id)[0]));

    [Theory]
    [InlineData("claude", "{01a26669-d6a5-7070-bd83-facd9ebfc1ee}")]
    [InlineData("claude", "01a26669d6a57070bd83facd9ebfc1ee")]
    [InlineData("claude", " 01a26669-d6a5-7070-bd83-facd9ebfc1ee")]
    [InlineData("claude", "-rf")]
    [InlineData("claude", "latest")]
    [InlineData("codex", "ses_d998f5b90ffeo8iBDB4I7xuYKV")]
    [InlineData("opencode", "01a26669-d6a5-7070-bd83-facd9ebfc1ee")]
    [InlineData("opencode", "ses_d998f5b90ffeo8iBDB4I7xuYKV\n")]
    [InlineData("opencode", "ses_d998f5b90ffeo8iBDB4I7xuYKV --yolo")]
    // No row: a program whose name only contains an agent's, or one Peguwire does not know.
    [InlineData("code", "01a26669-d6a5-7070-bd83-facd9ebfc1ee")]
    [InlineData("aider", "01a26669-d6a5-7070-bd83-facd9ebfc1ee")]
    [InlineData("qwen", "ses_d998f5b90ffeo8iBDB4I7xuYKV")]
    [InlineData("kimi", "01a26669-d6a5-7070-bd83-facd9ebfc1ee")] // Kimi's carry session_
    [InlineData("kimi", "session_-rf")]
    [InlineData("vibe", "session_01a26669-d6a5-7070-bd83-facd9ebfc1ee")]
    [InlineData("kiro-cli", "91bc1fa3-4001-4c0a-97ed-85e01941d0b0")] // Kiro's carry sess_
    [InlineData("kiro-cli", "session_91bc1fa3-4001-4c0a-97ed-85e01941d0b0")]
    [InlineData("junie", "session-261212-120158-XLYE")]
    [InlineData("junie", "session-2612-120158-xlye")]
    [InlineData("junie", "01a26669-d6a5-7070-bd83-facd9ebfc1ee")]
    [InlineData("openhands", "f782e6cb24164f9fada374a45c4469bc")]
    [InlineData("hermes", "local-26E2E4FC3E5815EDC9F38D4F7E72DA06273AF8D3473F48B5B3E3C7E8B54A0527")]
    [InlineData("hermes", "local-26e2e4fc")]
    [InlineData("hermes", "20261212_131500_abcd")]
    [InlineData("cline", "conv_1797083047214_tip0byo")] // a turn's, not the session's
    [InlineData("cline", "1797083029470_4EEQF")]
    [InlineData("cline", "1797083029470_4eeqf0")]
    [InlineData("cline", "179708302947_4eeqf")]
    [InlineData("reasonix", "20261212-150158.198893509-gemini-3.5-flash-lite:planner")] // a planner's, not the session's
    [InlineData("reasonix", "0f8e5a8c3b1d4c559f0e2a6d7c1b9e44")]
    [InlineData("agy", "E31D9F94-A012-4064-863F-C62999E0BC0B")]
    [InlineData("agy", "E31D9F94-a012-4064-863f-c62999e0bc0b")]
    [InlineData("agy", "{e31d9f94-a012-4064-863f-c62999e0bc0b}")]
    [InlineData("agy", "e31d9f94a0124064863fc62999e0bc0b")]
    [InlineData("reasonix", "20261212-150158-gemini")]
    [InlineData("reasonix", "20261212-150158.198893509-/etc")]
    [InlineData("goose", "20261212")]
    [InlineData("goose", "2026121_5")]
    [InlineData("goose", "20261212_5 --yolo")]
    public void Nothing_but_its_own_agents_exact_id_is_resumed(string program, string id) =>
        Assert.Null(AgentSessions.Resuming([program], id));

    [Theory]
    [InlineData("claude|--resume|G", "G")]
    [InlineData("claude|--resume=01a26669-d6a5-7070-bd83-facd9ebfc1ee", "G")]
    [InlineData("copilot|-r|G|--model|x", "G")]
    [InlineData("codex|resume|G|-m|x", "G")]
    [InlineData("opencode|-s|OC", "OC")]
    [InlineData("opencode|--session=ses_d998f5b90ffeo8iBDB4I7xuYKV", "OC")]
    [InlineData("claude|--resume|latest", null)]
    [InlineData("gemini|-r|5", null)]
    [InlineData("codex|resume|--last", null)]
    [InlineData("codex|-m|G", null)]
    [InlineData("claude|--resume", null)]
    [InlineData("goose|session|--resume|--session-id|20261212_5", "20261212_5")]
    [InlineData("goose|session|--resume", null)]
    [InlineData("reasonix|--resume|20261212-150158.198893509-gemini-3.5-flash-lite", "20261212-150158.198893509-gemini-3.5-flash-lite")]
    [InlineData("reasonix|-r", null)]
    [InlineData("agy|--conversation=e31d9f94-a012-4064-863f-c62999e0bc0b", "e31d9f94-a012-4064-863f-c62999e0bc0b")]
    [InlineData("agy|-c", null)]
    [InlineData("aider|--resume|G", null)]
    public void The_session_a_command_resumes_is_read_its_agents_way(string argv, string? expected) =>
        Assert.Equal(expected is null ? null : Split(expected)[0], AgentSessions.ResumedIn(Split(argv)));

    [Theory]
    // Codex's -c is --config: kept (it may hold a safety setting).
    [InlineData("codex|-c|approval_policy=on-request", "codex|-c|approval_policy=on-request")]
    [InlineData("opencode|-s|OC|--model|x", "opencode|--model|x")]
    [InlineData("claude|--session-id|G|--model|opus", "claude|--model|opus")]
    // The old starting prompt goes: the handoff's request follows.
    [InlineData("claude|do X", "claude")]
    [InlineData("copilot|-i|do X|--model|gpt", "copilot|--model|gpt")]
    [InlineData("gemini|--prompt-interactive=do X", "gemini")]
    [InlineData("opencode|--prompt|do X", "opencode")]
    // A program without a row loses only what every agent reads alike.
    [InlineData("aider|--continue|-c|x", "aider|-c|x")]
    [InlineData("aider|--resume|S|--model|x", "aider|--model|x")]
    [InlineData("aider|-r|--model|x", "aider|--model|x")]
    [InlineData("aider|--resume=S|-c|x", "aider|-c|x")]
    public void A_fresh_start_drops_the_old_session_and_prompt_per_agent(string argv, string expected) =>
        Assert.Equal(Split(expected), AgentSessions.Fresh(Split(argv)));

    [Fact]
    public void An_empty_command_line_is_no_agent() => Assert.Null(AgentSessions.Of([]));

    [Theory]
    [InlineData("claude", "01a26669-d6a5-7070-bd83-facd9ebfc1ee", true)]
    [InlineData("claude", "01A26669-D6A5-7070-BD83-FACD9EBFC1EE", true)]
    [InlineData("copilot", "(01a26669-d6a5-7070-bd83-facd9ebfc1ee)", false)]
    [InlineData("gemini", "01a26669-d6a5-7070-bd83-facd9ebfc1ee ", false)]
    [InlineData("opencode", "ses_d998f5b90ffeo8iBDB4I7xuYKV", true)]
    [InlineData("opencode", "ses_D998F5B90FFEo8iBDB4I7xuYKV", false)]
    [InlineData("hermes", "20260225_143052_a1b2c3", false)]
    [InlineData("reasonix", "20261212-150158.198893509-gemini-3.5-flash-lite", true)]
    [InlineData("reasonix", "20261212-150158.198893509-gemini-3.5-flash-lite:subagent", false)]
    [InlineData(null, "01a26669-d6a5-7070-bd83-facd9ebfc1ee", false)]
    [InlineData("claude", null, false)]
    public void Only_the_exact_shape_each_agent_makes_is_resumable(string? agent, string? id, bool resumable) =>
        Assert.Equal(resumable, SessionIds.Resumable(agent, id));
}
