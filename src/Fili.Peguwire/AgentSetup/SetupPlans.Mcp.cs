namespace Fili.Peguwire.AgentSetup;

/// <summary>
/// Where an agent keeps its user-wide MCP servers, and how Peguwire's is added there (D104): <see cref="File"/>
/// gives the file from the computer's places and the agent's folder, <see cref="Plan"/> the insertion for the
/// file's text and the <c>peguwire</c> program's path.
/// </summary>
public sealed record McpSettings(Func<ComputerPlaces, string, string> File, Func<string?, string, SetupPlan> Plan);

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
        ClaudeMcpServers);

    /// <summary>
    /// Peguwire's server, <c>peguwire mcp</c> (design 21 §11), inserted into Claude Code's <c>mcpServers</c>, first.
    /// Claude Code rewrites that file whole, often (every start), as 2-space JSON: the server is written exactly as
    /// it would write it, so the rewrite leaves it byte for byte and Remove still finds it (seen on the Linux test
    /// machine, 2026-12-24, across <c>claude mcp add</c>/<c>remove</c> and a start). A server of that name that is
    /// not this program is the person's: refused, never replaced. A missing file is refused: Claude Code makes it
    /// on its first start, and one Peguwire made would be rewritten at once.
    /// </summary>
    static SetupPlan ClaudeMcpServers(string? text, string program)
    {
        if (string.IsNullOrWhiteSpace(text))
            return SetupPlan.Refuse(SetupProblem.Unreadable);
        if (JsonTextTree.Parse(text) is not JObject root)
            return SetupPlan.Refuse(SetupProblem.Unreadable);
        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var unit = IndentUnit(text, root);
        var rootChild = ChildIndent(text, root, unit);

        switch (root.Find("mcpServers")?.Value)
        {
            case null:
                var server = McpServer(program, rootChild + unit, unit, eol);
                return Finish(text, [InsertMembers(text, root, [$"\"mcpServers\": {{{eol}{rootChild}{unit}{server}{eol}{rootChild}}}"], rootChild, eol)]);
            case JObject servers:
                if (servers.Find(McpServerName)?.Value is { } there)
                    return SetupPlan.Refuse(IsOurServer(text, there, program) ? SetupProblem.AlreadySetUp : SetupProblem.NotOurs);
                var child = ChildIndent(text, servers, unit);
                return Finish(text, [InsertMembers(text, servers, [McpServer(program, child, unit, eol)], child, eol)]);
            default:
                return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
        }
    }

    /// <summary>
    /// The server as <c>JSON.stringify(…, null, 2)</c> writes it, at <paramref name="indent"/>: the shape
    /// <c>claude mcp add</c> gives a stdio server (type, command, args, env).
    /// </summary>
    static string McpServer(string program, string indent, string unit, string eol)
    {
        var inner = indent + unit;
        return $"{Json(McpServerName)}: {{{eol}"
            + $"{inner}\"type\": \"stdio\",{eol}"
            + $"{inner}\"command\": {Json(program)},{eol}"
            + $"{inner}\"args\": [{eol}{inner}{unit}\"mcp\"{eol}{inner}],{eol}"
            + $"{inner}\"env\": {{}}{eol}"
            + $"{indent}}}";
    }

    /// <summary>A server of Peguwire's name that runs this program's <c>mcp</c>.</summary>
    static bool IsOurServer(string text, JNode server, string program) =>
        server is JObject o && o.Find("command")?.Value is JScalar { Text: { } command } && command == program
        && o.Find("args")?.Value is JArray { Items: [JScalar { Text: "mcp" }] };
}
