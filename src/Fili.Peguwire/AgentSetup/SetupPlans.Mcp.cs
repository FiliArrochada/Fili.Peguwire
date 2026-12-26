using System.Text.RegularExpressions;

namespace Fili.Peguwire.AgentSetup;

/// <summary>
/// Where an agent keeps its user-wide MCP servers, and how Peguwire's is added there (D104, D106): <see cref="File"/>
/// gives the file from the computer's places and the agent's folder, <see cref="Plan"/> the insertion for the
/// file's text and the <c>peguwire</c> program's path, <see cref="OneServer"/> whether a text holds Peguwire's
/// server exactly once, in the one list the agent reads (checked after adding, as the agent may write meanwhile).
/// <see cref="Alone"/>, where the agent may add its own servers into a list Peguwire made, finds Peguwire's server
/// still as written among them, and how to take out just that, when the recorded undo no longer matches.
/// <see cref="OtherFile"/> is the file the agent reads instead when <see cref="File"/> is not there.
/// <see cref="CreatesFile"/>: the agent makes the file only when a first server is added, so Peguwire may make it
/// (while the agent's folder is there), as the agent would, and Remove deletes it again if nothing else was added.
/// </summary>
public sealed record McpSettings(
    Func<ComputerPlaces, string, string> File,
    Func<string?, string, SetupPlan> Plan,
    Func<string, bool> OneServer,
    Func<string, IReadOnlyList<Undo>, Undo?>? Alone = null,
    Func<ComputerPlaces, string, string>? OtherFile = null,
    bool CreatesFile = false,
    Func<string, IReadOnlyList<Undo>, IReadOnlyList<Undo>?>? Out = null);

public static partial class SetupPlans
{
    /// <summary>The server's name in an agent's MCP settings: frozen once published.</summary>
    public const string McpServerName = "peguwire";

    /// <summary>
    /// Claude Code's user-wide MCP servers: <c>mcpServers</c> in <c>~/.claude.json</c> (<c>$CLAUDE_CONFIG_DIR/.claude.json</c>
    /// when that is set), the file <c>claude mcp add --scope user</c> writes. A property, not a field: the rows
    /// (<see cref="Kinds"/>) are made from a field of another part, whose order of initialization is not fixed.
    /// </summary>
    internal static McpSettings ClaudeMcp => new(
        (p, _) => p.Join(p.ClaudeDir ?? p.Home, ".claude.json"),
        (text, program) => JsonMcpServers(text, program, ClaudeServer), text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo));

    /// <summary>
    /// Gemini CLI's user-wide MCP servers: <c>mcpServers</c> in <c>settings.json</c> in its folder, the file
    /// <c>gemini mcp add -s user</c> writes. Gemini rewrites that file whole only when it changes a setting itself
    /// (<c>mcp add</c>/<c>remove</c>, its settings screen), keeping comments, as 2-space JSON with no last line end;
    /// a start leaves it alone (seen with 0.73.0 on the Linux test machine, 2026-12-25).
    /// </summary>
    internal static McpSettings GeminiMcp => new(
        (p, dir) => p.Join(dir, "settings.json"),
        (text, program) => JsonMcpServers(text, program, GeminiServer), text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo));

    /// <summary>
    /// Qwen Code's, as Gemini CLI's (it is Gemini CLI's fork): <c>mcpServers</c> in <c>settings.json</c> in its folder,
    /// as <c>qwen mcp add -s user</c> writes it; a start leaves the file alone (seen with 0.29.10 on the Linux test
    /// machine, 2026-12-26).
    /// </summary>
    internal static McpSettings QwenMcp => GeminiMcp;

    /// <summary>
    /// OpenCode's user-wide MCP servers: <c>mcp</c> in <c>opencode.jsonc</c> in its folder, or <c>opencode.json</c>
    /// where that is the one there, the file <c>opencode mcp add</c> writes. OpenCode edits that file in place
    /// (comments and layout kept, a new server appended to <c>mcp</c>) and a start leaves it alone (seen with
    /// 1.19.6 on the Linux test machine, 2026-12-25).
    /// </summary>
    internal static McpSettings OpenCodeMcp => OpenCodeLike("opencode");

    /// <summary>
    /// Kilo CLI's, as OpenCode's (it is OpenCode's fork): <c>mcp</c> in <c>kilo.jsonc</c> in its folder, or
    /// <c>kilo.json</c>, edited in place by <c>kilo mcp add</c> and left alone by a start (seen with 7.8.40 on the
    /// Linux test machine, 2026-12-26).
    /// </summary>
    internal static McpSettings KiloMcp => OpenCodeLike("kilo");

    /// <summary>OpenCode's MCP settings in <c>&lt;stem&gt;.jsonc</c>, else <c>&lt;stem&gt;.json</c>, in the agent's folder.</summary>
    static McpSettings OpenCodeLike(string stem) => new(
        (p, dir) => p.Join(dir, stem + ".jsonc"),
        (text, program) => JsonMcpServers(text, program, OpenCodeServer, OpenCodeList, IsOurOpenCodeServer),
        text => JsonOneServer(text, OpenCodeList), (text, undo) => JsonServerAlone(text, undo, OpenCodeList),
        OtherFile: (p, dir) => p.Join(dir, stem + ".json"));

    const string OpenCodeList = "mcp";

    /// <summary>
    /// Copilot CLI's user-wide MCP servers: <c>mcpServers</c> in <c>mcp-config.json</c> in its folder, the file
    /// <c>copilot mcp add</c> writes, and makes when it adds a first server. Copilot rewrites the file whole when it
    /// adds one (2-space JSON with a last line end, comments dropped, each server's keys in its own order); a start
    /// leaves it alone (seen with 1.0.125 on the Linux test machine, 2026-12-26).
    /// </summary>
    internal static McpSettings CopilotMcp => new(
        (p, dir) => p.Join(dir, "mcp-config.json"),
        (text, program) => JsonMcpServers(text, program, CopilotServer, newFileEnd: "\n"),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// Droid's user-wide MCP servers: <c>mcpServers</c> in <c>mcp.json</c> in its folder (<c>~/.factory</c>), which
    /// <c>droid mcp add</c> makes with a first server. Droid rewrites the file whole when it adds one, keeping only
    /// <c>mcpServers</c>, as 2-space JSON with no last line end; a start leaves it alone (seen with 1.33.0 on the
    /// Linux test machine, 2026-12-26).
    /// </summary>
    internal static McpSettings DroidMcp => new(
        (p, dir) => p.Join(dir, "mcp.json"),
        (text, program) => JsonMcpServers(text, program, DroidServer, newFileEnd: ""),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// Cline's MCP servers: <c>mcpServers</c> in <c>data/settings/cline_mcp_settings.json</c> in its folder
    /// (<c>~/.cline</c>), each server's fields under <c>transport</c>, as <c>cline mcp add --yes</c> writes them; it
    /// makes the file with a first server and rewrites it whole when it adds one (2-space JSON, other keys kept, a
    /// last line end, comments refused); a start leaves it alone (seen with 3.0.77 on the Linux test machine,
    /// 2026-12-26).
    /// </summary>
    internal static McpSettings ClineMcp => new(
        (p, dir) => p.Join(dir, "data", "settings", "cline_mcp_settings.json"),
        (text, program) => JsonMcpServers(text, program, ClineServer, ours: IsOurClineServer, newFileEnd: "\n"),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// Kiro CLI's user-wide MCP servers: <c>mcpServers</c> in <c>settings/mcp.json</c> in its folder (<c>~/.kiro</c>),
    /// which <c>kiro-cli mcp add --scope global</c> makes with a first server. It rewrites the file whole when it adds
    /// one, as 2-space JSON with no last line end; a start leaves it alone (seen with Kiro CLI on the Linux test
    /// machine, 2026-12-26).
    /// </summary>
    internal static McpSettings KiroMcp => new(
        (p, dir) => p.Join(dir, "settings", "mcp.json"),
        (text, program) => JsonMcpServers(text, program, KiroServer, newFileEnd: ""),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// Cursor CLI's user-wide MCP servers: <c>mcpServers</c> in <c>mcp.json</c> in its folder (<c>~/.cursor</c>), each a
    /// command and its args, as its documentation gives them: <c>cursor-agent</c> has no <c>mcp add</c>, so Peguwire
    /// makes the file when it is missing. <c>cursor-agent mcp list</c> reads it, comments too, and a start leaves it
    /// alone (seen on the Linux test machine, 2026-12-26).
    /// </summary>
    internal static McpSettings CursorMcp => new(
        (p, dir) => p.Join(dir, "mcp.json"),
        (text, program) => JsonMcpServers(text, program, GeminiServer, newFileEnd: "\n"),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// Pi's MCP servers: <c>mcpServers</c> in <c>mcp.json</c> in its folder (<c>~/.pi/agent</c>), each a command and its
    /// args, as <c>pi mcp add</c> writes one. Pi rewrites the file whole when it adds one, in the file's own indent,
    /// other keys kept, a last line end, comments refused; a start leaves it alone (seen on the Linux test machine,
    /// 2026-12-26).
    /// </summary>
    internal static McpSettings PiMcp => new(
        (p, dir) => p.Join(dir, "mcp.json"),
        (text, program) => JsonMcpServers(text, program, GeminiServer, newFileEnd: "\n"),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// OpenHands CLI's MCP servers: <c>mcpServers</c> in <c>mcp.json</c> in its folder (<c>~/.openhands</c>), which
    /// <c>openhands mcp add --transport stdio</c> makes with a first server. It rewrites the file whole when it adds
    /// one, every server dumped with all its fields (nulls too), 2-space, no last line end, comments refused; a start
    /// leaves it alone (seen with OpenHands SDK 1.21.0 on the Linux test machine, 2026-12-26).
    /// </summary>
    internal static McpSettings OpenHandsMcp => new(
        (p, dir) => p.Join(dir, "mcp.json"),
        (text, program) => JsonMcpServers(text, program, OpenHandsServer, newFileEnd: ""),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// Junie's user-wide MCP servers: <c>mcpServers</c> in <c>mcp/mcp.json</c> in its folder (<c>~/.junie</c>), each a
    /// command and its args, as its documentation gives them ("user-scope MCP configs are stored in
    /// ~/.junie/mcp/mcp.json"); it has no <c>mcp add</c>, a file written by hand is imported and enabled. Peguwire
    /// makes the file, and its folder, when missing, and takes both out again on Remove.
    /// </summary>
    internal static McpSettings JunieMcp => new(
        (p, dir) => p.Join(dir, "mcp", "mcp.json"),
        (text, program) => JsonMcpServers(text, program, GeminiServer, newFileEnd: "\n"),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// Kimi Code's user-wide MCP servers: <c>mcpServers</c> in <c>mcp.json</c> in its folder (<c>~/.kimi-code</c>), each a
    /// command and its args, as its documentation gives them ("Entries with command are stdio servers"); it has no
    /// <c>mcp add</c>, the file is written by hand or from its own <c>/mcp-config</c> screen. Peguwire makes the file
    /// when missing.
    /// </summary>
    internal static McpSettings KimiMcp => new(
        (p, dir) => p.Join(dir, "mcp.json"),
        (text, program) => JsonMcpServers(text, program, GeminiServer, newFileEnd: "\n"),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// Hermes Agent's MCP servers: the top-level <c>mcp_servers</c> map in its <c>config.yaml</c>, each server's
    /// command, args (a list one item a line) and <c>enabled: true</c>, as <c>hermes mcp add</c> writes a server that
    /// answers. Hermes writes the file whole when it adds one (comments dropped, its servers after ours); a start
    /// leaves it alone (seen on the Linux test machine, 2026-12-26). Only our entry's lines are written.
    /// </summary>
    internal static McpSettings HermesMcp => new(
        (p, dir) => p.Join(dir, "config.yaml"),
        (text, program) => YamlMcpEntry(text, program, "mcp_servers", HermesEntry),
        text => YamlOneEntry(text, "mcp_servers"),
        Out: (text, undo) => YamlEntryOut(text, undo, "mcp_servers"));

    /// <summary>
    /// Goose's extensions: the top-level <c>extensions</c> map in <c>config.yaml</c> in its folder
    /// (<c>~/.config/goose</c>), a stdio extension written as <c>goose configure</c> writes one (seen with 1.63.0 on the
    /// Linux test machine, 2026-12-26: every field, the list's dash at its key's indent). Goose writes the file whole
    /// when it changes it, keeping the order; a start leaves it alone. Only our entry's lines are written, first.
    /// </summary>
    internal static McpSettings GooseMcp => new(
        (p, dir) => p.Join(dir, "config.yaml"),
        (text, program) => YamlMcpEntry(text, program, "extensions", GooseEntry),
        text => YamlOneEntry(text, "extensions"),
        Out: (text, undo) => YamlEntryOut(text, undo, "extensions"));

    static string HermesEntry(string program, string eol) =>
        $"  {McpServerName}:{eol}    command: {program}{eol}    args:{eol}      - mcp{eol}    enabled: true{eol}";

    static string GooseEntry(string program, string eol) =>
        $"  {McpServerName}:{eol}    enabled: true{eol}    type: stdio{eol}    name: {McpServerName}{eol}"
        + $"    description: Peguwire layout tools{eol}    cmd: {program}{eol}    args:{eol}    - mcp{eol}"
        + $"    envs: {{}}{eol}    env_keys: []{eol}    timeout: 300{eol}    cwd: null{eol}    bundled: null{eol}";

    /// <summary>A path YAML reads as it is, unquoted, so the agent's own writer writes it back the same.</summary>
    [GeneratedRegex(@"^(?:[A-Za-z]:\\)?[A-Za-z0-9/\\._~+-]+$")]
    private static partial Regex YamlPlainPath();

    /// <summary>
    /// Our entry in a top-level YAML map: under the key when the file has it (first, right after its line), else the
    /// key and our entry appended at the end. An entry of our name already there is refused, ours or not; so is the
    /// key written inline (<c>key: {}</c>), twice, or with its entries not two spaces in, and a path YAML would quote.
    /// </summary>
    static SetupPlan YamlMcpEntry(string? text, string program, string key, Func<string, string, string> entryOf)
    {
        if (text is null || !YamlPlainPath().IsMatch(program))
            return SetupPlan.Refuse(SetupProblem.Unreadable);
        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var entry = entryOf(program, eol);
        var lines = text.Split('\n');
        var keys = lines.Select((l, i) => (Line: l.TrimEnd('\r'), Index: i)).Where(l => l.Line.StartsWith(key + ":", StringComparison.Ordinal)).ToList();
        if (keys.Count > 1 || keys is [{ Line: var only }] && only[(key.Length + 1)..].Trim() is var rest && rest.Length > 0 && rest[0] != '#')
            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
        if (keys.Count == 0)
        {
            var block = (text.Length == 0 || text.EndsWith('\n') ? "" : eol) + key + ":" + eol + entry;
            return new SetupPlan(new SettingsChange(text, text + block, [new Undo(block, "")], OwnFile: false));
        }
        var children = YamlChildren(lines, keys[0].Index);
        if (children.Any(c => !c.StartsWith("  ", StringComparison.Ordinal) || c.Length > 2 && c[2] == ' ' && children[0] == c))
            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
        if (children.Any(c => c.TrimEnd() == "  " + McpServerName + ":"))
            return SetupPlan.Refuse(text.Contains(entry, StringComparison.Ordinal) ? SetupProblem.AlreadySetUp : SetupProblem.NotOurs);
        var at = 0;
        for (var i = 0; i <= keys[0].Index; i++)
            at += lines[i].Length + 1;
        if (at > text.Length) // the key is the last line, with no line end
            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
        return new SetupPlan(new SettingsChange(text, text[..at] + entry + text[at..], [new Undo(entry, "")], OwnFile: false));
    }

    /// <summary>The lines of the map under the key at <paramref name="keyLine"/>, comments and blank lines left out.</summary>
    static List<string> YamlChildren(string[] lines, int keyLine)
    {
        var children = new List<string>();
        for (var i = keyLine + 1; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#'))
                continue;
            if (line[0] != ' ' && line[0] != '\t')
                break;
            children.Add(line);
        }
        return children;
    }

    /// <summary>The key once at the top, and one entry of our name under it.</summary>
    static bool YamlOneEntry(string text, string key)
    {
        var lines = text.Split('\n');
        var keys = lines.Select((l, i) => (Line: l, Index: i)).Where(l => l.Line.StartsWith(key + ":", StringComparison.Ordinal)).ToList();
        return keys.Count == 1 && YamlChildren(lines, keys[0].Index).Count(c => c.TrimEnd() == "  " + McpServerName + ":") == 1;
    }

    /// <summary>
    /// How to take our entry out: the recorded undo (the key with it, when Peguwire added the key) while it is there
    /// and takes nothing else: the agent may since have put its own entries under that key, and then our entry's
    /// lines alone go. Null when our entry is not there as written.
    /// </summary>
    static IReadOnlyList<Undo>? YamlEntryOut(string text, IReadOnlyList<Undo> undo, string key)
    {
        if (undo is not [{ Find: var block }])
            return null;
        var addedKey = block.TrimStart('\r', '\n').StartsWith(key + ":", StringComparison.Ordinal);
        var entry = addedKey ? block[(block.IndexOf(key + ":", StringComparison.Ordinal) + key.Length + 1)..].TrimStart('\r').TrimStart('\n') : block;
        static bool AloneAt(string text, string found) =>
            text.IndexOf(found, StringComparison.Ordinal) + found.Length is var end && (end == text.Length || text[end] is not (' ' or '\t'));
        if (SetupPlans.StillThere(text, undo) && (!addedKey || AloneAt(text, block)))
            return undo;
        return text.Split(entry).Length == 2 ? [new Undo(entry, "")] : null;
    }

    /// <summary>
    /// Codex's user-wide MCP servers: <c>[mcp_servers.&lt;name&gt;]</c> in <c>config.toml</c> in its folder
    /// (<c>$CODEX_HOME</c>, else <c>~/.codex</c>), the shape <c>codex mcp add</c> writes.
    /// </summary>
    internal static McpSettings CodexMcp => new((p, dir) => p.Join(dir, "config.toml"), CodexMcpServers, CodexOneServer);

    /// <summary>
    /// Grok Build's user-wide MCP servers: <c>[mcp_servers.&lt;name&gt;]</c> in <c>config.toml</c> in its folder
    /// (<c>~/.grok</c>), as Codex's with <c>enabled = true</c>, as <c>grok mcp add</c> writes one. Grok writes the
    /// file whole when it adds one (its inline arrays elsewhere become tables), each server a table as Peguwire's is;
    /// a start leaves it alone (seen on the Linux test machine, 2026-12-26).
    /// </summary>
    internal static McpSettings GrokMcp => new(
        (p, dir) => p.Join(dir, "config.toml"),
        (text, program) => TomlTableServers(text, program, GrokExtra), text => CodexOneServer(text));

    static readonly string[] GrokExtra = ["enabled = true"];

    /// <summary>
    /// Mistral Vibe's MCP servers: <c>[[mcp_servers]]</c> entries in <c>config.toml</c> in its folder (<c>~/.vibe</c>),
    /// each named by its <c>name</c>, as <c>vibe mcp add --transport stdio</c> appends one; it edits the file in place,
    /// and a start leaves it alone (seen on the Linux test machine, 2026-12-26).
    /// </summary>
    internal static McpSettings VibeMcp => new((p, dir) => p.Join(dir, "config.toml"), VibeMcpServers,
        text => TomlArrayEntries(text, "mcp_servers") is { Named: 1, OtherShape: false });

    /// <summary>
    /// Reasonix's user-wide MCP servers: <c>[[plugins]]</c> entries in <c>config.toml</c> in its folder, each a name,
    /// command and args, as <c>reasonix mcp add</c> appends one (a blank line first, the keys' <c>=</c> aligned). It
    /// edits the file in place, and a start leaves it alone (seen on the Linux test machine, 2026-12-26). Reasonix
    /// writes its whole commented template when it makes the file, so a missing file is refused: <c>reasonix setup</c>
    /// makes it.
    /// </summary>
    internal static McpSettings ReasonixMcp => new((p, dir) => p.Join(dir, "config.toml"),
        (text, program) => TomlArrayEntry(text, "plugins", eol =>
            $"[[plugins]]{eol}name    = {TomlString(McpServerName)}{eol}command = {TomlString(program)}{eol}args    = [\"mcp\"]{eol}"),
        text => TomlArrayEntries(text, "plugins") is { Named: 1, OtherShape: false });

    /// <summary>
    /// Antigravity CLI's MCP servers: <c>mcpServers</c> in <c>~/.gemini/config/mcp_config.json</c>, beside its folder,
    /// as <c>agy mcp add</c> writes a stdio one (args, command, <c>disabled: false</c>: keys in name order). It rewrites
    /// the file whole when it adds or removes one, servers in name order, 2-space, a last line end; a start leaves it
    /// alone; an install leaves the file there and empty (seen on the Linux test machine, 2026-12-26). Peguwire
    /// writes an empty or missing file whole, as <c>agy</c> would, and gives it back empty, or deletes it, on Remove.
    /// </summary>
    internal static McpSettings AntigravityMcp => new(
        (p, _) => p.Join(p.Home, ".gemini", "config", "mcp_config.json"),
        (text, program) => JsonMcpServers(text, program, AntigravityServer, newFileEnd: "\n"),
        text => JsonOneServer(text), (text, undo) => JsonServerAlone(text, undo),
        CreatesFile: true);

    /// <summary>
    /// Peguwire's server, <c>peguwire mcp</c> (design 21 §11), inserted into a JSON file's <c>mcpServers</c>, first.
    /// Claude Code and Gemini CLI rewrite their file whole as 2-space JSON (Claude Code at every start): the server
    /// is written exactly as the agent would write it (<paramref name="server"/>), so a rewrite leaves it byte for
    /// byte and Remove still finds it (seen on the Linux test machine, 2026-12-24 and 25, across each agent's
    /// <c>mcp add</c>/<c>remove</c> and a start). A server of that name that is not this program is the person's:
    /// refused, never replaced. A missing file is refused: the agent makes it on its first start, and one Peguwire
    /// made would be rewritten in the agent's own shape.
    /// </summary>
    static SetupPlan JsonMcpServers(string? text, string program, Func<string, string, string, string, string> server,
        string list = "mcpServers", Func<string, JNode, string, bool>? ours = null, string? newFileEnd = null)
    {
        ours ??= IsOurServer;
        if (text is null or "" && newFileEnd is not null)
        {
            // The whole file, as the agent writes it with one server (ending as it ends it): deleted again by Remove,
            // or emptied again where it was there and empty.
            var file = $"{{\n  {Json(list)}: {{\n    {server(program, "    ", "  ", "\n")}\n  }}\n}}{newFileEnd}";
            return new SetupPlan(new SettingsChange(text, file, [new Undo(file, "")], OwnFile: false));
        }
        if (string.IsNullOrWhiteSpace(text))
            return SetupPlan.Refuse(SetupProblem.Unreadable);
        if (JsonTextTree.Parse(text) is not JObject root)
            return SetupPlan.Refuse(SetupProblem.Unreadable);
        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var unit = IndentUnit(text, root);
        var rootChild = ChildIndent(text, root, unit);

        switch (root.Find(list)?.Value)
        {
            case null:
                var first = server(program, rootChild + unit, unit, eol);
                return Finish(text, [InsertMembers(text, root, [$"{Json(list)}: {{{eol}{rootChild}{unit}{first}{eol}{rootChild}}}"], rootChild, eol)]);
            case JObject servers:
                if (servers.Find(McpServerName)?.Value is { } there)
                    return SetupPlan.Refuse(ours(text, there, program) ? SetupProblem.AlreadySetUp : SetupProblem.NotOurs);
                var child = ChildIndent(text, servers, unit);
                return Finish(text, [InsertMembers(text, servers, [server(program, child, unit, eol)], child, eol)]);
            default:
                return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
        }
    }

    /// <summary>
    /// The server as <c>JSON.stringify(…, null, 2)</c> writes it, at <paramref name="indent"/>: the shape
    /// <c>claude mcp add</c> gives a stdio server (type, command, args, env).
    /// </summary>
    static string ClaudeServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"type\": \"stdio\",{eol}"
            + $"{inner}\"command\": {Json(program)},{eol}"
            + $"{inner}\"args\": [{eol}{inner}{unit}\"mcp\"{eol}{inner}],{eol}"
            + $"{inner}\"env\": {{}}{eol}"
            + $"{indent}}}";
    }

    /// <summary>The server as <c>gemini mcp add</c> writes a stdio one: command and args alone.</summary>
    static string GeminiServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"command\": {Json(program)},{eol}"
            + $"{inner}\"args\": [{eol}{inner}{unit}\"mcp\"{eol}{inner}]{eol}"
            + $"{indent}}}";
    }

    /// <summary>
    /// Peguwire's server among others in the top <c>mcpServers</c>: when Peguwire made that list and the agent later
    /// added its own servers into it (<c>claude mcp add</c>, <c>gemini mcp add</c>), the recorded undo, the whole
    /// list, is no longer there, but the server is, byte for byte as inserted. Then only the server and its comma
    /// are taken out, and the list stays with the agent's servers. Null when the server is not there exactly as
    /// written, or is the list's only member (then the recorded undo would have matched, had nothing else changed).
    /// </summary>
    static Undo? JsonServerAlone(string text, IReadOnlyList<Undo> written, string list = "mcpServers")
    {
        if (JsonTextTree.Parse(text) is not JObject root || !JsonOneServer(text, list)
            || root.Find(list)!.Value is not JObject servers || servers.Properties.Count < 2)
            return null;
        var props = servers.Properties;
        var i = props.ToList().FindIndex(p => p.Name == McpServerName);
        var ours = text[props[i].NameStart..props[i].Value.End];
        if (written.Count(u => u.Find.Contains(ours, StringComparison.Ordinal)) != 1)
            return null;
        // First or between: up to the next member's name. Last: from the end of the one before.
        var (start, end) = i + 1 < props.Count
            ? (props[i].NameStart, props[i + 1].NameStart)
            : (props[i - 1].Value.End, props[i].Value.End);
        var piece = text[start..end];
        return Count(text, piece) == 1 ? new Undo(piece, "") : null;
    }

    /// <summary>The server as <c>opencode mcp add</c> writes a local one: its type, and the command with its arguments.</summary>
    static string OpenCodeServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"type\": \"local\",{eol}"
            + $"{inner}\"command\": [{eol}{inner}{unit}{Json(program)},{eol}{inner}{unit}\"mcp\"{eol}{inner}]{eol}"
            + $"{indent}}}";
    }

    /// <summary>The server as <c>copilot mcp add</c> writes a local one: all its tools, its type, command and args.</summary>
    static string CopilotServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"tools\": [{eol}{inner}{unit}\"*\"{eol}{inner}],{eol}"
            + $"{inner}\"type\": \"local\",{eol}"
            + $"{inner}\"command\": {Json(program)},{eol}"
            + $"{inner}\"args\": [{eol}{inner}{unit}\"mcp\"{eol}{inner}]{eol}"
            + $"{indent}}}";
    }

    /// <summary>The server as OpenHands dumps one added with <c>--transport stdio</c>: every field, in its order.</summary>
    static string OpenHandsServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        string Null(string key) => $"{inner}{Json(key)}: null,{eol}";
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"command\": {Json(program)},{eol}"
            + $"{inner}\"args\": [{eol}{inner}{unit}\"mcp\"{eol}{inner}],{eol}"
            + $"{inner}\"env\": {{}},{eol}"
            + $"{inner}\"transport\": \"stdio\",{eol}"
            + Null("type") + Null("cwd") + Null("timeout") + Null("keep_alive") + Null("description") + Null("icon")
            + Null("authentication")
            + $"{inner}\"enabled\": true{eol}"
            + $"{indent}}}";
    }

    /// <summary>The server as <c>agy mcp add</c> writes a stdio one: Go's map order, so args, command, disabled.</summary>
    static string AntigravityServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"args\": [{eol}{inner}{unit}\"mcp\"{eol}{inner}],{eol}"
            + $"{inner}\"command\": {Json(program)},{eol}"
            + $"{inner}\"disabled\": false{eol}"
            + $"{indent}}}";
    }

    /// <summary>The server as <c>kiro-cli mcp add</c> writes one: command, args and an empty env.</summary>
    static string KiroServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"command\": {Json(program)},{eol}"
            + $"{inner}\"args\": [{eol}{inner}{unit}\"mcp\"{eol}{inner}],{eol}"
            + $"{inner}\"env\": {{}}{eol}"
            + $"{indent}}}";
    }

    /// <summary>The server as <c>droid mcp add</c> writes a stdio one: type, command, args, and not disabled.</summary>
    static string DroidServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"type\": \"stdio\",{eol}"
            + $"{inner}\"command\": {Json(program)},{eol}"
            + $"{inner}\"args\": [{eol}{inner}{unit}\"mcp\"{eol}{inner}],{eol}"
            + $"{inner}\"disabled\": false{eol}"
            + $"{indent}}}";
    }

    /// <summary>The server as <c>cline mcp add</c> writes a stdio one: its transport's type, command and args.</summary>
    static string ClineServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        var field = inner + unit;
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"transport\": {{{eol}"
            + $"{field}\"type\": \"stdio\",{eol}"
            + $"{field}\"command\": {Json(program)},{eol}"
            + $"{field}\"args\": [{eol}{field}{unit}\"mcp\"{eol}{field}]{eol}"
            + $"{inner}}}{eol}"
            + $"{indent}}}";
    }

    /// <summary>A Cline server whose transport runs this program's <c>mcp</c>.</summary>
    static bool IsOurClineServer(string text, JNode server, string program) =>
        server is JObject o && o.Find("transport")?.Value is { } transport && IsOurServer(text, transport, program);

    /// <summary>A local OpenCode server that runs this program's <c>mcp</c>.</summary>
    static bool IsOurOpenCodeServer(string text, JNode server, string program) =>
        server is JObject o && o.Find("command")?.Value is JArray { Items: [JScalar { Text: { } command }, JScalar { Text: "mcp" }] }
        && command == program;

    /// <summary>One <paramref name="list"/> at the top, holding one server of Peguwire's name: no list or server twice.</summary>
    static bool JsonOneServer(string text, string list = "mcpServers") =>
        JsonTextTree.Parse(text) is JObject root && root.Properties.Count(p => p.Name == list) == 1
        && root.Find(list)!.Value is JObject servers && servers.Properties.Count(p => p.Name == McpServerName) == 1;

    /// <summary>
    /// Peguwire's server appended to Codex's <c>config.toml</c> as <c>codex mcp add</c> writes one (seen with 0.172.0,
    /// 2026-12-25): a blank line, the table, <c>command</c>, <c>args</c>. Codex edits the file in place (its own
    /// trust and hook-state tables, <c>codex mcp add</c>/<c>remove</c>) and was seen leaving such a block byte for byte.
    /// A <c>peguwire</c> server already there is refused, ours or not; so is one defined some other way (a dotted key,
    /// an inline table) and an inline <c>mcp_servers = { … }</c>, beside which a table would make the file invalid. A
    /// missing file is refused, as for Claude Code.
    /// </summary>
    static SetupPlan CodexMcpServers(string? text, string program) => TomlTableServers(text, program, []);

    /// <summary>Codex's table with these lines after <c>args</c> (Grok's <c>enabled = true</c>).</summary>
    static SetupPlan TomlTableServers(string? text, string program, string[] extra)
    {
        if (text is null)
            return SetupPlan.Refuse(SetupProblem.Unreadable);
        var spots = CodexSpots(text);
        if (spots.InlineList || spots.Elsewhere)
            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
        if (spots.Tables > 0)
            return SetupPlan.Refuse(spots.Ours(program, extra) ? SetupProblem.AlreadySetUp : SetupProblem.NotOurs);

        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var block = (text.Length == 0 ? "" : text.EndsWith('\n') ? eol : eol + eol)
            + $"[mcp_servers.{McpServerName}]{eol}command = {TomlString(program)}{eol}args = [\"mcp\"]{eol}"
            + string.Concat(extra.Select(line => line + eol));
        return new SetupPlan(new SettingsChange(text, text + block, [new Undo(block, "")], OwnFile: false));
    }

    static bool CodexOneServer(string text) => CodexSpots(text) is { Tables: 1, Elsewhere: false, InlineList: false };

    /// <summary>Where a TOML text defines <c>mcp_servers.peguwire</c>, and the keys of its table.</summary>
    sealed record TomlServer(int Tables, bool Elsewhere, bool InlineList, Dictionary<string, string> Keys)
    {
        public bool Ours(string program, string[] extra) =>
            Tables == 1 && Keys.Count == 2 + extra.Length && Keys.GetValueOrDefault("command") == TomlString(program)
            && Keys.GetValueOrDefault("args")?.Replace(" ", "") == "[\"mcp\"]"
            && extra.All(line => Keys.GetValueOrDefault(line[..line.IndexOf('=')].Trim()) == line[(line.IndexOf('=') + 1)..].Trim());
    }

    static TomlServer CodexSpots(string text)
    {
        var name = "mcp_servers." + McpServerName;
        string? table = "";
        var (tables, elsewhere, inlineList) = (0, false, false);
        var keys = new Dictionary<string, string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            if (line.StartsWith("[[", StringComparison.Ordinal))
            {
                var close = line.IndexOf("]]", StringComparison.Ordinal);
                var path = string.Join('.', TomlPath(line[2..(close > 0 ? close : line.Length)]));
                elsewhere |= path == "mcp_servers" || path == name || path.StartsWith(name + ".", StringComparison.Ordinal);
                table = null;
                continue;
            }
            if (line[0] == '[')
            {
                var close = line.LastIndexOf(']');
                table = string.Join('.', TomlPath(line[1..(close > 0 ? close : line.Length)]));
                if (table == name)
                    tables++;
                else if (table.StartsWith(name + ".", StringComparison.Ordinal))
                    keys[table[(name.Length + 1)..]] = "(table)"; // [mcp_servers.peguwire.env]: not as Peguwire writes it
                continue;
            }
            var equals = line.IndexOf('=');
            if (table is null || equals <= 0)
                continue;
            var key = string.Join('.', TomlPath(line[..equals]));
            var full = table.Length > 0 ? table + "." + key : key;
            if (full == "mcp_servers")
                inlineList = true;
            else if (table == name)
                keys[key] = line[(equals + 1)..].Trim();
            else if (!table.StartsWith(name + ".", StringComparison.Ordinal)
                     && (full == name || full.StartsWith(name + ".", StringComparison.Ordinal)))
                elsewhere = true;
        }
        return new TomlServer(tables, elsewhere, inlineList, keys);
    }

    /// <summary>
    /// Peguwire's server appended to Vibe's <c>config.toml</c> as <c>vibe mcp add</c> writes one: a blank line, the
    /// <c>[[mcp_servers]]</c> entry, its name, transport and command, and args as a list one item a line. An entry named
    /// <c>peguwire</c> already there is refused, ours or not; so is <c>mcp_servers</c> written any other way (a table,
    /// a key), beside which an entry would make the file invalid. A missing file is refused.
    /// </summary>
    static SetupPlan VibeMcpServers(string? text, string program) => TomlArrayEntry(text, "mcp_servers", eol =>
        $"[[mcp_servers]]{eol}name = {TomlString(McpServerName)}{eol}transport = \"stdio\"{eol}"
        + $"command = {TomlString(program)}{eol}args = [{eol}    \"mcp\",{eol}]{eol}");

    /// <summary>
    /// An entry of the array of tables <paramref name="array"/> appended after a blank line, in the line ends the file
    /// uses: refused where one named <c>peguwire</c> is there already, or the array is written another way.
    /// </summary>
    static SetupPlan TomlArrayEntry(string? text, string array, Func<string, string> entryOf)
    {
        if (text is null)
            return SetupPlan.Refuse(SetupProblem.Unreadable);
        var entries = TomlArrayEntries(text, array);
        if (entries.OtherShape)
            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var entry = entryOf(eol);
        if (entries.Named > 0)
            return SetupPlan.Refuse(entries.Named == 1 && text.Contains(entry, StringComparison.Ordinal) ? SetupProblem.AlreadySetUp : SetupProblem.NotOurs);

        var block = (text.Length == 0 ? "" : text.EndsWith('\n') ? eol : eol + eol) + entry;
        return new SetupPlan(new SettingsChange(text, text + block, [new Undo(block, "")], OwnFile: false));
    }

    /// <summary>How many <c>[[array]]</c> entries are named <c>peguwire</c>, and whether <paramref name="array"/> is written another way.</summary>
    static (int Named, bool OtherShape) TomlArrayEntries(string text, string array)
    {
        var (named, other, inEntry, top) = (0, false, false, true);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            if (line.StartsWith("[[", StringComparison.Ordinal))
            {
                var close = line.IndexOf("]]", StringComparison.Ordinal);
                var path = string.Join('.', TomlPath(line[2..(close > 0 ? close : line.Length)]));
                inEntry = path == array;
                other |= path.StartsWith(array + ".", StringComparison.Ordinal);
                top = false;
                continue;
            }
            if (line[0] == '[')
            {
                var close = line.LastIndexOf(']');
                var path = string.Join('.', TomlPath(line[1..(close > 0 ? close : line.Length)]));
                other |= path == array || path.StartsWith(array + ".", StringComparison.Ordinal);
                inEntry = top = false;
                continue;
            }
            var equals = line.IndexOf('=');
            if (equals <= 0)
                continue;
            var key = string.Join('.', TomlPath(line[..equals]));
            if (top && (key == array || key.StartsWith(array + ".", StringComparison.Ordinal)))
                other = true;
            else if (inEntry && key == "name" && line[(equals + 1)..].Trim() == TomlString(McpServerName))
                named++;
        }
        return (named, other);
    }

    /// <summary>A server of Peguwire's name that runs this program's <c>mcp</c>.</summary>
    static bool IsOurServer(string text, JNode server, string program) =>
        server is JObject o && o.Find("command")?.Value is JScalar { Text: { } command } && command == program
        && o.Find("args")?.Value is JArray { Items: [JScalar { Text: "mcp" }] };
}
