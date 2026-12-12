using System.Text;
using System.Text.RegularExpressions;

namespace Fili.Peguwire.AgentSetup;

/// <summary>The agents whose reporting Peguwire can set up (docs/design/22 §L step 3).</summary>
public enum SetupAgent { Claude, Codex, Gemini, OpenCode, Copilot, Kilo, Qwen, Droid, Grok, Kimi, Vibe, Cursor, Kiro, Pi, Junie, Goose, OpenHands, Hermes, Cline, Reasonix, Antigravity }

/// <summary>
/// What undoes one part of a change: <see cref="Find"/> is text that is in the file exactly once after
/// the change (it names the reporter, so nothing the person wrote matches it), and
/// <see cref="Replace"/> what stood there before. Undoing them all gives the file back byte for byte.
/// </summary>
public sealed record Undo(string Find, string Replace);

/// <summary>
/// A planned change to one agent's settings file. <see cref="Before"/> is the file as read (null when
/// it does not exist), <see cref="After"/> as it will be. <see cref="OwnFile"/>: a file Peguwire writes
/// whole and Remove deletes (OpenCode's plugin, Copilot's hooks file).
/// </summary>
public sealed record SettingsChange(string? Before, string After, IReadOnlyList<Undo> Undo, bool OwnFile);

/// <summary>A plan: a <see cref="SettingsChange"/>, or why there is none.</summary>
public sealed record SetupPlan(SettingsChange? Change, SetupProblem Problem = SetupProblem.None)
{
    public static SetupPlan Refuse(SetupProblem why) => new(null, why);
}

public enum SetupProblem
{
    None,
    /// <summary>Reporting is already set up in this file.</summary>
    AlreadySetUp,
    /// <summary>The file is not JSON (or TOML) Peguwire can change without touching the rest.</summary>
    Unreadable,
    /// <summary>The file holds hooks in a shape Peguwire would have to rewrite: the person sets it up by hand.</summary>
    HooksInAnotherShape,
    /// <summary>A file of that name exists that Peguwire did not write.</summary>
    NotOurs,
    /// <summary>What Peguwire added is no longer there as it was: Remove would have to guess.</summary>
    Changed,
    /// <summary>The agent's hooks are programs Peguwire can make only on Linux and macOS (Cline's).</summary>
    NotOnThisSystem,
}

/// <summary>
/// The changes reporting needs in each agent's own settings, as text: inserted, never rewritten, so
/// the person's formatting, comments and order stay (D9). Each hook calls the reporter with the
/// event's name, which also makes every inserted piece unique in the file.
/// </summary>
public static partial class SetupPlans
{
    /// <summary>
    /// Claude's hooks (the status line gives context and limits). <c>PostToolUseFailure</c> runs only when a
    /// tool call fails: the same one failing again is "may be stuck" (design 27).
    /// </summary>
    public static readonly string[] ClaudeEvents = ["SessionStart", "UserPromptSubmit", "Stop", "StopFailure", "PreCompact", "PostToolUseFailure"];

    /// <summary>
    /// Gemini's hooks: its state comes from them (it reports none itself). Not PreCompress: it fires every turn.
    /// <c>AfterTool</c> runs after every tool call, for the failed ones (design 27).
    /// </summary>
    public static readonly string[] GeminiEvents = ["SessionStart", "BeforeAgent", "AfterModel", "AfterAgent", "Notification", "AfterTool"];

    /// <summary>Codex's hooks: the rollout file they point at gives context and limits.</summary>
    public static readonly string[] CodexEvents = ["SessionStart", "PostModelRequest", "Stop", "PreCompact"];

    /// <summary>Copilot's hooks (no event name in its payload, so each passes its own).</summary>
    public static readonly string[] CopilotEvents = ["sessionStart", "userPromptSubmitted", "agentStop", "preCompact", "sessionEnd"];

    /// <summary>
    /// The hooks of an agent whose hooks are Claude's in shape but that reports no state of its own (Qwen
    /// Code, Droid, Grok, Kimi): the reporter's <c>HookAgentAdapter.Events</c>, the same list (tested).
    /// </summary>
    public static readonly string[] HookAgentEvents = ["SessionStart", "UserPromptSubmit", "Stop", "Notification", "PreCompact", "PostToolUseFailure"];

    /// <summary>Mistral Vibe's hook types the reporter reads (<c>HookAgentAdapter.EventsOf(Vibe)</c>, tested).</summary>
    public static readonly string[] VibeEvents = ["session_start", "pre_agent", "post_llm", "post_agent", "notification", "post_tool"];

    /// <summary>Cursor CLI's hook steps the reporter reads (<c>HookAgentAdapter.EventsOf(Cursor)</c>, tested).</summary>
    public static readonly string[] CursorEvents = ["sessionStart", "beforeSubmitPrompt", "afterAgentResponse", "stop", "preCompact", "postToolUseFailure"];

    /// <summary>Kiro CLI's hook triggers the reporter reads (<c>HookAgentAdapter.EventsOf(Kiro)</c>, tested).</summary>
    public static readonly string[] KiroEvents = ["SessionStart", "UserPromptSubmit", "Stop", "PreCompact", "PermissionRequest", "PostToolUse"];

    /// <summary>
    /// Goose's hook events, in Claude's names: the ones it fired live (1.63.0), each read by the Claude
    /// dialect (<c>HookAgentAdapter.Events</c>, tested).
    /// </summary>
    public static readonly string[] GooseEvents = ["SessionStart", "UserPromptSubmit", "Stop"];

    /// <summary>
    /// OpenHands' hook events, in Claude's names: its hooks file forbids a name it does not know, so only
    /// these (1.16.0, each fired live), read by the Claude dialect (<c>HookAgentAdapter.Events</c>, tested).
    /// </summary>
    public static readonly string[] OpenHandsEvents = ["SessionStart", "UserPromptSubmit", "Stop"];

    /// <summary>Hermes Agent's shell hook events the reporter reads (<c>HookAgentAdapter.EventsOf(Hermes)</c>, tested).</summary>
    public static readonly string[] HermesEvents = ["on_session_start", "pre_llm_call", "post_api_request", "on_session_end"];

    /// <summary>
    /// Cline's hook programs the reporter reads (<c>HookAgentAdapter.EventsOf(Cline)</c>, tested): a turn's start
    /// and end, each fired live (3.0.76); <c>UserPromptSubmit</c> did not fire.
    /// </summary>
    public static readonly string[] ClineEvents = ["TaskStart", "TaskComplete"];

    /// <summary>
    /// Reasonix's hook events the reporter reads (<c>HookAgentAdapter.EventsOf(Reasonix)</c>, tested), each
    /// with <see cref="ReasonixTimeoutMs"/>.
    /// </summary>
    public static readonly string[] ReasonixEvents = ["SessionStart", "UserPromptSubmit", "Stop", "StopFailure", "Notification", "PermissionRequest", "PostToolUse", "PreCompact"];

    /// <summary>
    /// Each Reasonix hook's timeout: its own is 5 s on a prompt going in, under the reporter's 6 s deadline
    /// (<c>Program.HookDeadline</c>, tested).
    /// </summary>
    public const int ReasonixTimeoutMs = 10000;

    /// <summary>
    /// Antigravity CLI's hook events the reporter reads (<c>HookAgentAdapter.EventsOf(Antigravity)</c>, tested):
    /// each fired live (1.5.29). It reports its own state, so these give its session, model and turns.
    /// </summary>
    public static readonly string[] AntigravityEvents = ["SessionStart", "PreInvocation", "Stop"];

    /// <summary>Each Antigravity hook's timeout, in seconds: above the reporter's deadline (<c>Program.HookDeadline</c>, tested).</summary>
    public const int AntigravityTimeoutSeconds = 10;

    /// <summary>The name of Peguwire's hook in Antigravity's <c>hooks.json</c>, whose members are named hooks.</summary>
    public const string AntigravityHookName = "peguwire";

    /// <summary>Junie's hook events the reporter reads (<c>HookAgentAdapter.EventsOf(Junie)</c>, tested): no compaction event.</summary>
    public static readonly string[] JunieEvents = ["SessionStart", "UserPromptSubmit", "Stop", "StopFailure", "PermissionRequest", "PostToolUse"];

    /// <summary>The OpenCode events the reporter reads; the plugin passes these only (others held OpenCode up).</summary>
    public static readonly string[] OpenCodeEvents =
        ["session.status", "session.idle", "permission.asked", "permission.replied", "session.compacted", "session.updated", "message.updated"];

    /// <summary>
    /// What the plugin reports once as OpenCode loads it, so a fresh OpenCode says it is up (the reporter's
    /// <c>OpenCodeAdapter.Started</c>, the same text: tested).
    /// </summary>
    public const string OpenCodeStarted = "peguwire.start";

    /// <summary>The first line of a file Peguwire writes whole: Remove deletes only a file that starts so.</summary>
    public const string OwnMark = "Peguwire wrote this file";

    /// <summary>The reporter as a command line names it: quoted, forward slashes (Claude runs it through bash on Windows too).</summary>
    public static string Program(string reporter) => $"\"{reporter.Replace('\\', '/')}\"";

    /// <summary>The plan for <paramref name="agent"/>'s settings file, read as <paramref name="text"/> (null: missing).</summary>
    public static SetupPlan Plan(SetupAgent agent, string? text, string reporter) => agent switch
    {
        SetupAgent.Claude => JsonHooks(text, reporter, "claude", ClaudeEvents, statusLine: true),
        SetupAgent.Gemini => JsonHooks(text, reporter, "gemini", GeminiEvents, statusLine: false),
        SetupAgent.Codex => CodexToml(text, reporter),
        SetupAgent.OpenCode => OwnFile(text, OpenCodePlugin(reporter)),
        SetupAgent.Kilo => OwnFile(text, OpenCodePlugin(reporter, "kilo")),
        SetupAgent.Qwen => JsonHooks(text, reporter, "qwen", HookAgentEvents, statusLine: false),
        SetupAgent.Droid => JsonHooks(text, reporter, "droid", HookAgentEvents, statusLine: false),
        SetupAgent.Grok => OwnFile(text, ClaudeShapedHooksFile(reporter, "grok")),
        SetupAgent.Kimi => TomlHookTables(text, reporter, "kimi", HookAgentEvents,
            (ev, command) => ["event = " + TomlString(ev), "command = " + TomlString(command)]),
        SetupAgent.Vibe => TomlHookTables(text, reporter, "vibe", VibeEvents,
            (ev, command) => ev == "post_agent"
                // The main agent's turns only: it also fires after every subagent's.
                ? ["name = " + TomlString("peguwire-" + ev), "type = " + TomlString(ev), "match = \"main\"", "command = " + TomlString(command)]
                : ["name = " + TomlString("peguwire-" + ev), "type = " + TomlString(ev), "command = " + TomlString(command)]),
        SetupAgent.Cursor => OwnFile(text, CursorHooks(reporter)),
        SetupAgent.Kiro => OwnFile(text, KiroHooks(reporter)),
        SetupAgent.Pi => OwnFile(text, PiExtension(reporter)),
        // Claude's shape in Junie's own config.json, shared with its other settings.
        SetupAgent.Junie => JsonHooks(text, reporter, "junie", JunieEvents, statusLine: false),
        // A plugin of Peguwire's own: this hooks file, and the manifest beside it (Companion).
        // Claude's shape in ~/.openhands/hooks.json; an entry with no matcher matches every tool.
        SetupAgent.OpenHands => JsonHooks(text, reporter, "openhands", OpenHandsEvents, statusLine: false),
        SetupAgent.Hermes => YamlHooks(text, reporter, "hermes", HermesEvents),
        // Its settings.json: each event a list of {command, timeout}.
        // A named hook of Peguwire's own in ~/.gemini/config/hooks.json, beside the person's.
        SetupAgent.Antigravity => AntigravityHooks(text, reporter),
        SetupAgent.Reasonix => JsonHooks(text, reporter, "reasonix", ReasonixEvents, statusLine: false,
            entry: command => $"{{\"command\": {Json(command)}, \"timeout\": {ReasonixTimeoutMs}}}"),
        SetupAgent.Goose => OwnFile(text, ClaudeShapedHooksFile(reporter, "goose", GooseEvents)),
        // A program per event in ~/.cline/hooks: this one ends a turn; its start is the companion.
        SetupAgent.Cline => OwnFile(text, ClineHook(reporter, "TaskComplete")),
        SetupAgent.Copilot => OwnFile(text, CopilotHooks(reporter)),
        _ => throw new ArgumentOutOfRangeException(nameof(agent)),
    };

    /// <summary>
    /// <paramref name="text"/> with every undo made; null when one is not there exactly once, which
    /// means the file changed where Peguwire wrote and undoing would be a guess.
    /// </summary>
    public static string? Undo(string text, IReadOnlyList<Undo> undo)
    {
        foreach (var u in undo)
        {
            if (Count(text, u.Find) != 1)
                return null;
        }
        // Each piece is found once and pieces do not overlap (the core's file.edit asks the same).
        foreach (var u in undo)
            text = text.Replace(u.Find, u.Replace, StringComparison.Ordinal);
        return text;
    }

    /// <summary>True when every piece of <paramref name="undo"/> is still in <paramref name="text"/> exactly once.</summary>
    public static bool StillThere(string text, IReadOnlyList<Undo> undo) => undo.All(u => Count(text, u.Find) == 1);

    // ---- JSON settings (Claude, Gemini) ---------------------------------------------------------

    sealed record Edit(int Start, int End, string Text);

    /// <param name="entry">An event's entry from its command; null: Claude's, a <c>hooks</c> list of one command.</param>
    static SetupPlan JsonHooks(string? text, string reporter, string agent, string[] events, bool statusLine, Func<string, string>? entry = null)
    {
        var program = Program(reporter);
        string Command(string ev) => $"{program} report {agent} {ev}";
        string Entry(string ev) => entry is not null ? entry(Command(ev))
            : $"{{\"hooks\": [{{\"type\": \"command\", \"command\": {Json(Command(ev))}}}]}}";

        // As the file holds it: inside a JSON string the quotes are escaped.
        if (text is not null && text.Contains(Escape($"{program} report {agent} "), StringComparison.Ordinal))
            return SetupPlan.Refuse(SetupProblem.AlreadySetUp);

        if (string.IsNullOrWhiteSpace(text))
        {
            // No settings yet: a file of Peguwire's members alone. Remove gives the empty file back.
            var fresh = new StringBuilder("{\n");
            var members = new List<string> { HooksMember(events, Entry, "  ", "  ", "\n") };
            if (statusLine)
                members.Add(StatusLineMember(program, agent));
            fresh.Append(string.Join(",\n", members.Select(m => "  " + m))).Append("\n}\n");
            var after = fresh.ToString();
            return new SetupPlan(new SettingsChange(text, after, [new Undo(after, text ?? "")], OwnFile: false));
        }

        if (JsonTextTree.Parse(text) is not JObject root)
            return SetupPlan.Refuse(SetupProblem.Unreadable);

        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var unit = IndentUnit(text, root);
        var edits = new List<Edit>();
        var rootMembers = new List<string>();
        var rootChild = ChildIndent(text, root, unit);

        switch (root.Find("hooks")?.Value)
        {
            case null:
                rootMembers.Add(HooksMember(events, Entry, rootChild, unit, eol));
                break;
            case JObject hooks:
                var hooksChild = ChildIndent(text, hooks, unit);
                var newEvents = new List<string>();
                foreach (var ev in events)
                {
                    switch (hooks.Find(ev)?.Value)
                    {
                        case null:
                            newEvents.Add($"{Json(ev)}: [{Entry(ev)}]");
                            break;
                        case JArray list:
                            edits.Add(InsertItem(text, list, Entry(ev), unit, eol));
                            break;
                        default:
                            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
                    }
                }
                if (newEvents.Count > 0)
                    edits.Add(InsertMembers(text, hooks, newEvents, hooksChild, eol));
                break;
            default:
                return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
        }

        if (statusLine)
        {
            switch (root.Find("statusLine")?.Value)
            {
                case null:
                    rootMembers.Add(StatusLineMember(program, agent));
                    break;
                // The person's own status line: it is piped the same JSON and prints as before (D9: chain, never replace).
                case JObject { } line when line.Find("command")?.Value is JScalar { Text: { } } command && text[command.Start] == '"':
                    var inner = text[(command.Start + 1)..(command.End - 1)];
                    var wrapped = "\"" + Escape($"{program} report {agent} --statusline-tee | {{ ") + inner + Escape("\n} # peguwire") + "\"";
                    edits.Add(new Edit(command.Start, command.End, wrapped));
                    break;
                // Another shape: left as it is; hooks still report, without context or limits.
            }
        }

        if (rootMembers.Count > 0)
            edits.Add(InsertMembers(text, root, rootMembers, rootChild, eol));

        return Finish(text, edits);
    }

    /// <summary>
    /// Antigravity's <c>hooks.json</c>: an object of named hooks, each an object of events whose handlers
    /// are listed directly (<c>SessionStart</c>, <c>PreInvocation</c>, <c>Stop</c> take no matcher). Peguwire's
    /// is one more named hook, inserted first.
    /// </summary>
    static SetupPlan AntigravityHooks(string? text, string reporter)
    {
        var program = Program(reporter);
        if (text is not null && text.Contains(Escape($"{program} report antigravity "), StringComparison.Ordinal))
            return SetupPlan.Refuse(SetupProblem.AlreadySetUp);
        string Member(string indent, string unit, string eol)
        {
            var lines = AntigravityEvents.Select(ev =>
                $"{indent}{unit}{Json(ev)}: [{{\"type\": \"command\", \"command\": {Json($"{program} report antigravity {ev}")}, \"timeout\": {AntigravityTimeoutSeconds}}}]");
            return $"{Json(AntigravityHookName)}: {{{eol}{string.Join("," + eol, lines)}{eol}{indent}}}";
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            var after = "{\n  " + Member("  ", "  ", "\n") + "\n}\n";
            return new SetupPlan(new SettingsChange(text, after, [new Undo(after, text ?? "")], OwnFile: false));
        }
        if (JsonTextTree.Parse(text) is not JObject root)
            return SetupPlan.Refuse(SetupProblem.Unreadable);
        // A hook of that name that is not Peguwire's: never one of the person's replaced.
        if (root.Find(AntigravityHookName) is not null)
            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);
        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var unit = IndentUnit(text, root);
        var child = ChildIndent(text, root, unit);
        return Finish(text, [InsertMembers(text, root, [Member(child, unit, eol)], child, eol)]);
    }

    static string StatusLineMember(string program, string agent) =>
        $"\"statusLine\": {{\"type\": \"command\", \"command\": {Json($"{program} report {agent} statusline")}}}";

    static string HooksMember(string[] events, Func<string, string> entry, string indent, string unit, string eol)
    {
        var lines = events.Select(ev => $"{indent}{unit}{Json(ev)}: [{entry(ev)}]");
        return $"\"hooks\": {{{eol}{string.Join("," + eol, lines)}{eol}{indent}}}";
    }

    /// <summary>Members inserted at the top of <paramref name="o"/>, each on its own line when it is written so.</summary>
    static Edit InsertMembers(string text, JObject o, IReadOnlyList<string> members, string childIndent, string eol)
    {
        var at = o.Start + 1;
        if (o.Properties.Count > 0)
        {
            var multiline = text.AsSpan(at, o.Properties[0].NameStart - at).Contains('\n');
            var lead = multiline ? eol + childIndent : " ";
            return new Edit(at, at, string.Concat(members.Select(m => lead + m + ",")));
        }
        var empty = text.AsSpan(at, o.End - 1 - at);
        var body = string.Join("," + eol + childIndent, members);
        return empty.Contains('\n')
            ? new Edit(at, at, eol + childIndent + body)
            : new Edit(at, at, eol + childIndent + body + eol + LineIndent(text, o.Start));
    }

    /// <summary>An item inserted first in <paramref name="a"/>.</summary>
    static Edit InsertItem(string text, JArray a, string item, string unit, string eol)
    {
        var at = a.Start + 1;
        if (a.Items.Count > 0)
        {
            var multiline = text.AsSpan(at, a.Items[0].Start - at).Contains('\n');
            return new Edit(at, at, multiline ? eol + LineIndent(text, a.Items[0].Start) + item + "," : item + ", ");
        }
        return new Edit(at, at, item);
    }

    /// <summary>Makes the edits (from the end, so earlier places hold) and checks each undo is unique.</summary>
    static SetupPlan Finish(string text, List<Edit> edits)
    {
        if (edits.Count == 0)
            return SetupPlan.Refuse(SetupProblem.AlreadySetUp);
        var after = text;
        var undo = new List<Undo>();
        foreach (var e in edits.OrderByDescending(e => e.Start))
        {
            after = after[..e.Start] + e.Text + after[e.End..];
            undo.Add(new Undo(e.Text, text[e.Start..e.End]));
        }
        // Inserted text must be findable once, else Remove could not take it out alone.
        if (!StillThere(after, undo) || Undo(after, undo) != text || JsonTextTree.Parse(after) is null)
            return SetupPlan.Refuse(SetupProblem.Unreadable);
        return new SetupPlan(new SettingsChange(text, after, undo, OwnFile: false));
    }

    /// <summary>The whitespace a line starts with, for the line holding <paramref name="at"/>.</summary>
    static string LineIndent(string text, int at)
    {
        var start = text.LastIndexOf('\n', Math.Max(0, at - 1)) + 1;
        var end = start;
        while (end < text.Length && text[end] is ' ' or '\t')
            end++;
        return text[start..end];
    }

    /// <summary>One level of the file's own indentation (two spaces when it shows none).</summary>
    static string IndentUnit(string text, JObject root)
    {
        if (root.Properties.Count == 0 || !text.AsSpan(root.Start, root.Properties[0].NameStart - root.Start).Contains('\n'))
            return "  ";
        var first = LineIndent(text, root.Properties[0].NameStart);
        var own = LineIndent(text, root.Start);
        return first.Length > own.Length && first.StartsWith(own, StringComparison.Ordinal) ? first[own.Length..] : "  ";
    }

    /// <summary>How <paramref name="o"/>'s members are indented: as its first is, else one level in from its line.</summary>
    static string ChildIndent(string text, JObject o, string unit) =>
        o.Properties.Count > 0 && text.AsSpan(o.Start, o.Properties[0].NameStart - o.Start).Contains('\n')
            ? LineIndent(text, o.Properties[0].NameStart)
            : LineIndent(text, o.Start) + unit;

    static string Json(string value) => "\"" + Escape(value) + "\"";

    /// <summary>A JSON string's inside: quotes, backslashes and control characters escaped, the rest as is.</summary>
    static string Escape(string value)
    {
        var b = new StringBuilder(value.Length + 8);
        foreach (var c in value)
        {
            switch (c)
            {
                case '"': b.Append("\\\""); break;
                case '\\': b.Append("\\\\"); break;
                case '\n': b.Append("\\n"); break;
                case '\r': b.Append("\\r"); break;
                case '\t': b.Append("\\t"); break;
                case < ' ': b.Append($"\\u{(int)c:x4}"); break;
                default: b.Append(c); break;
            }
        }
        return b.ToString();
    }

    // ---- Codex (TOML) ---------------------------------------------------------------------------

    /// <summary>
    /// True when appending <c>[[hooks.Event]]</c> tables would make the TOML file invalid (and Codex
    /// would then not start): <c>hooks</c> given inline (<c>hooks = {...}</c>, which cannot be extended),
    /// or one of <see cref="CodexEvents"/> declared otherwise than as an array of tables
    /// (<c>[hooks.Stop]</c>, <c>hooks.Stop = ...</c>, <c>Stop = ...</c> under <c>[hooks]</c>). Anything
    /// else under <c>hooks</c> is fine beside them, such as Codex's own trust records
    /// (<c>[hooks.state."..."]</c>, seen with 0.172.0) and the person's own <c>[[hooks.Event]]</c> tables.
    /// </summary>
    static bool HasOtherHooks(string text)
    {
        // The table the next keys belong to: "" at the root, null inside an array of tables.
        string? table = "";
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            if (line.StartsWith("[[", StringComparison.Ordinal))
            {
                table = null;
                continue;
            }
            if (line[0] == '[')
            {
                var close = line.LastIndexOf(']');
                table = string.Join('.', TomlPath(line[1..(close > 0 ? close : line.Length)]));
                if (IsOurEvent(table))
                    return true;
                continue;
            }
            var equals = line.IndexOf('=');
            if (table is null || equals <= 0)
                continue;
            var key = string.Join('.', TomlPath(line[..equals]));
            var full = table.Length > 0 ? table + "." + key : key;
            if (full == "hooks" || IsOurEvent(full))
                return true;
        }
        return false;
    }

    /// <summary><c>hooks.Stop</c> or below it, for an event setup adds.</summary>
    static bool IsOurEvent(string path)
    {
        var parts = path.Split('.');
        return parts.Length >= 2 && parts[0] == "hooks" && CodexEvents.Contains(parts[1]);
    }

    /// <summary>A dotted TOML key's parts, quotes and spaces taken off (<c> hooks . "state" </c> → hooks, state).</summary>
    static IEnumerable<string> TomlPath(string key)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        char? quote = null;
        foreach (var c in key)
        {
            if (quote is { } q)
            {
                if (c == q)
                    quote = null;
                else
                    current.Append(c);
            }
            else if (c is '"' or '\'')
                quote = c;
            else if (c == '.')
            {
                parts.Add(current.ToString().Trim());
                current.Clear();
            }
            else
                current.Append(c);
        }
        parts.Add(current.ToString().Trim());
        return parts;
    }

    static SetupPlan CodexToml(string? text, string reporter)
    {
        var program = Program(reporter);
        if (text is not null && text.Contains(Escape($"{program} report codex "), StringComparison.Ordinal))
            return SetupPlan.Refuse(SetupProblem.AlreadySetUp);
        var before = text;
        text ??= "";
        if (HasOtherHooks(text))
            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);

        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var block = new StringBuilder();
        // Appended at the end: tables may follow anything, and a key before the first table stays put.
        if (text.Length > 0)
            block.Append(text.EndsWith('\n') ? eol : eol + eol);
        block.Append("# Peguwire: reports this agent's context and limits (Settings > Agents).").Append(eol);
        foreach (var ev in CodexEvents)
        {
            block.Append("[[hooks.").Append(ev).Append("]]").Append(eol);
            block.Append("hooks = [{ type = \"command\", command = ").Append(TomlString($"{program} report codex {ev}")).Append(" }]").Append(eol);
        }
        var after = text + block;
        // A file that was not there is deleted again on Remove (the service sees Before null).
        return new SetupPlan(new SettingsChange(before, after, [new Undo(block.ToString(), "")], OwnFile: false));
    }

    /// <summary>
    /// <c>[[hooks]]</c> tables appended at the end of a TOML file, one per event, each written by
    /// <paramref name="table"/> from the event and its command (Kimi's <c>config.toml</c>, Vibe's
    /// <c>hooks.toml</c>). A file that holds <c>hooks</c> as a key rather than tables is refused: appending
    /// would make it invalid.
    /// </summary>
    static SetupPlan TomlHookTables(string? text, string reporter, string agent, string[] events, Func<string, string, string[]> table)
    {
        var program = Program(reporter);
        if (text is not null && text.Contains(Escape($"{program} report {agent} "), StringComparison.Ordinal))
            return SetupPlan.Refuse(SetupProblem.AlreadySetUp);
        var before = text;
        text ??= "";
        if (HooksKey().IsMatch(text))
            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);

        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var block = new StringBuilder();
        if (text.Length > 0)
            block.Append(text.EndsWith('\n') ? eol : eol + eol);
        block.Append("# Peguwire: reports this agent's state and context (Settings > Agents).").Append(eol);
        foreach (var ev in events)
        {
            block.Append("[[hooks]]").Append(eol);
            foreach (var line in table(ev, $"{program} report {agent} {ev}"))
                block.Append(line).Append(eol);
        }
        return new SetupPlan(new SettingsChange(before, text + block, [new Undo(block.ToString(), "")], OwnFile: false));
    }

    /// <summary>
    /// A top-level <c>hooks:</c> map appended at the end of a YAML file, one list of commands per event
    /// (Hermes' <c>config.yaml</c>). A file that has a top-level <c>hooks:</c> already is refused: a second
    /// one would be a duplicate key, and merging into the person's needs a YAML writer.
    /// </summary>
    static SetupPlan YamlHooks(string? text, string reporter, string agent, string[] events)
    {
        var program = Program(reporter);
        if (text is not null && text.Contains($"{program} report {agent} ".Replace("'", "''"), StringComparison.Ordinal))
            return SetupPlan.Refuse(SetupProblem.AlreadySetUp);
        var before = text;
        text ??= "";
        if (YamlHooksKey().IsMatch(text))
            return SetupPlan.Refuse(SetupProblem.HooksInAnotherShape);

        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var block = new StringBuilder();
        if (text.Length > 0)
            block.Append(text.EndsWith('\n') ? eol : eol + eol);
        block.Append("# Peguwire: reports this agent's state and context (Settings > Agents).").Append(eol);
        block.Append("hooks:").Append(eol);
        foreach (var ev in events)
        {
            block.Append("  ").Append(ev).Append(':').Append(eol);
            // Single-quoted: the reporter's double-quoted path stays as it is.
            block.Append("    - command: '").Append($"{program} report {agent} {ev}".Replace("'", "''")).Append('\'').Append(eol);
        }
        return new SetupPlan(new SettingsChange(before, text + block, [new Undo(block.ToString(), "")], OwnFile: false));
    }

    /// <summary>A top-level <c>hooks:</c> key (not indented) in a YAML file.</summary>
    [GeneratedRegex(@"^hooks\s*:", RegexOptions.Multiline)]
    private static partial Regex YamlHooksKey();

    /// <summary><c>hooks = …</c> as a key (an inline array), not <c>[[hooks]]</c> tables.</summary>
    [GeneratedRegex(@"^\s*hooks\s*=", RegexOptions.Multiline)]
    private static partial Regex HooksKey();

    /// <summary>A hooks file of Claude's shape that Peguwire writes whole (Grok's <c>~/.grok/hooks/peguwire.json</c>).</summary>
    public static string ClaudeShapedHooksFile(string reporter, string agent, string[]? events = null)
    {
        var program = Program(reporter);
        var lines = (events ?? HookAgentEvents).Select(ev =>
            $"    {Json(ev)}: [{{\"hooks\": [{{\"type\": \"command\", \"command\": {Json($"{program} report {agent} {ev}")}}}]}}]");
        return $$"""
            {
              "_comment": "{{OwnMark}} (Settings > Agents) and deletes it on Remove.",
              "hooks": {
            {{string.Join(",\n", lines)}}
              }
            }

            """.Replace("\r\n", "\n");
    }

    /// <summary>
    /// Kiro CLI's global hooks file, <c>~/.kiro/hooks/peguwire.json</c>, in Kiro's v1 shape. Kiro's schema
    /// has no place for a comment, so the mark is the first hook's <c>description</c>, within the first 200
    /// characters as <see cref="OwnMark"/> needs.
    /// </summary>
    public static string KiroHooks(string reporter)
    {
        var program = Program(reporter);
        var hooks = KiroEvents.Select((ev, i) =>
            $$"""    {"name": {{Json("peguwire-" + ev)}}, {{(i == 0 ? $"\"description\": \"{OwnMark} (Settings > Agents) and deletes it on Remove.\", " : "")}}"trigger": {{Json(ev)}}, "action": {"type": "command", "command": {{Json($"{program} report kiro {ev}")}}}, "timeout": 10}""");
        return $$"""
            {
              "version": "v1",
              "hooks": [
            {{string.Join(",\n", hooks)}}
              ]
            }

            """.Replace("\r\n", "\n");
    }

    /// <summary>Cursor CLI's user hooks file, <c>~/.cursor/hooks.json</c>, in Cursor's own shape.</summary>
    public static string CursorHooks(string reporter)
    {
        var program = Program(reporter);
        var lines = CursorEvents.Select(ev => $"    {Json(ev)}: [{{\"command\": {Json($"{program} report cursor {ev}")}}}]");
        return $$"""
            {
              "_comment": "{{OwnMark}} (Settings > Agents) and deletes it on Remove.",
              "version": 1,
              "hooks": {
            {{string.Join(",\n", lines)}}
              }
            }

            """.Replace("\r\n", "\n");
    }

    /// <summary>A TOML basic string.</summary>
    static string TomlString(string value) => "\"" + Escape(value) + "\"";

    // ---- Files Peguwire writes whole (OpenCode, Copilot) ---------------------------------------

    static SetupPlan OwnFile(string? text, string content)
    {
        if (text == content)
            return SetupPlan.Refuse(SetupProblem.AlreadySetUp);
        // An earlier version of ours is replaced; anything else is the person's and left alone.
        if (text is not null && !IsOurs(text))
            return SetupPlan.Refuse(SetupProblem.NotOurs);
        return new SetupPlan(new SettingsChange(text, content, [], OwnFile: true));
    }

    /// <summary>
    /// The text of a second file Peguwire writes whole beside an agent's settings file
    /// (<c>ComputerPlaces.CompanionFile</c>), or null for an agent with one file. Goose reads hooks only from
    /// a plugin, a manifest and a hooks file: the manifest says only whose it is, so it never changes with
    /// the reporter. Cline runs a program per event: its turn's start. Set up writes it when it is missing or
    /// Peguwire's own and refuses otherwise; Remove deletes it when it is Peguwire's own.
    /// </summary>
    public static string? Companion(SetupAgent agent, string reporter) => agent switch
    {
        SetupAgent.Cline => ClineHook(reporter, "TaskStart"),
        SetupAgent.Goose => $$"""
            {
              "name": "peguwire",
              "version": "1.0.0",
              "description": "{{OwnMark}} (Settings > Agents) and deletes it on Remove: it reports this agent's state to Peguwire."
            }

            """.Replace("\r\n", "\n"),
        _ => null,
    };

    /// <summary>True when the agent's files are programs it runs (Cline's): made executable, on Unix only.</summary>
    public static bool Executable(SetupAgent agent) => agent == SetupAgent.Cline;

    /// <summary>
    /// One of Cline's hook programs: a shell script that hands its standard input to the reporter, which prints
    /// nothing (Cline reads a hook's output). The reporter is single-quoted for <c>sh</c>.
    /// </summary>
    public static string ClineHook(string reporter, string ev) =>
        "#!/bin/sh\n"
        + $"# {OwnMark} (Settings > Agents) and deletes it on Remove: it reports Cline's state to Peguwire.\n"
        + $"exec '{reporter.Replace('\\', '/').Replace("'", "'\\''")}' report cline {ev}\n";

    /// <summary>A file Peguwire wrote whole (its opening lines say so).</summary>
    public static bool IsOurs(string text) =>
        text.AsSpan(0, Math.Min(text.Length, 200)).Contains(OwnMark, StringComparison.Ordinal);

    /// <summary>
    /// The OpenCode plugin: passes the events the reporter reads, one at a time and in order (state goes by
    /// order). Kilo CLI, made from OpenCode, loads the same plugin from its own folder (<paramref name="agent"/>).
    /// </summary>
    public static string OpenCodePlugin(string reporter, string agent = "opencode") =>
        $$"""
        // {{OwnMark}} (Settings > Agents) and deletes it on Remove: changes here are lost then.
        // It tells Herdr Core this agent's state, context and tokens through the peguwire reporter.
        import { spawnSync } from "node:child_process"

        const reporter = {{Json(reporter.Replace('\\', '/'))}}
        const events = new Set([{{string.Join(", ", OpenCodeEvents.Select(Json))}}])
        const report = (type, event) =>
          spawnSync(reporter, ["report", {{Json(agent)}}, type], { input: JSON.stringify(event), stdio: ["pipe", "ignore", "ignore"], timeout: 5000 })

        export const Peguwire = async () => {
          // Loaded as OpenCode starts: says it is up, as no event of OpenCode's own does.
          report({{Json(OpenCodeStarted)}}, {})
          return {
            event: async ({ event }) => {
              if (events.has(event.type)) report(event.type, event)
            },
          }
        }

        """.Replace("\r\n", "\n");

    /// <summary>
    /// Pi's events as the extension passes them, in Claude's names for the reporter's hook adapter (its
    /// <c>HookAgentAdapter.Events</c> holds each: tested): a session started, a run started, the run
    /// settled (Pi will not go on by itself), a compaction.
    /// </summary>
    public static readonly (string Pi, string Reported)[] PiEvents =
        [("session_start", "SessionStart"), ("agent_start", "UserPromptSubmit"), ("agent_settled", "Stop"), ("session_compact", "PreCompact")];

    /// <summary>
    /// Pi's global extension, <c>~/.pi/agent/extensions/peguwire.js</c>: passes each event with the session
    /// id, the model and the context in use, as Pi's own API gives them (seen live, 2026-12-12).
    /// </summary>
    public static string PiExtension(string reporter) =>
        $$"""
        // {{OwnMark}} (Settings > Agents) and deletes it on Remove: changes here are lost then.
        // It tells Herdr Core Pi's state, context and tokens through the peguwire reporter.
        import { spawnSync } from "node:child_process"

        const reporter = {{Json(reporter.Replace('\\', '/'))}}
        const events = { {{string.Join(", ", PiEvents.Select(e => $"{e.Pi}: {Json(e.Reported)}"))}} }

        const report = (type, ctx) => {
          const usage = ctx.getContextUsage?.()
          const payload = {
            session_id: ctx.sessionManager?.getSessionId?.(),
            model: ctx.model?.id,
            input_tokens: usage?.tokens,
            context_limit: usage?.contextWindow,
          }
          spawnSync(reporter, ["report", "pi", type], { input: JSON.stringify(payload), stdio: ["pipe", "ignore", "ignore"], timeout: 5000 })
        }

        export default function (pi) {
          for (const [event, type] of Object.entries(events))
            pi.on(event, async (_event, ctx) => { try { report(type, ctx) } catch {} })
        }

        """.Replace("\r\n", "\n");

    /// <summary>Copilot's user hooks file: each event passes its name (Copilot's payload does not carry it).</summary>
    public static string CopilotHooks(string reporter)
    {
        var program = Program(reporter);
        var lines = CopilotEvents.Select(ev =>
            $"    {Json(ev)}: [{{\"type\": \"command\", \"bash\": {Json($"{program} report copilot {ev}")}, \"powershell\": {Json($"& {program} report copilot {ev}")}, \"timeoutSec\": 10}}]");
        return $$"""
            {
              "_comment": "{{OwnMark}} (Settings > Agents) and deletes it on Remove.",
              "version": 1,
              "hooks": {
            {{string.Join(",\n", lines)}}
              }
            }

            """.Replace("\r\n", "\n");
    }

    static int Count(string text, string find)
    {
        if (find.Length == 0)
            return 0;
        var n = 0;
        for (var i = text.IndexOf(find, StringComparison.Ordinal); i >= 0; i = text.IndexOf(find, i + 1, StringComparison.Ordinal))
            n++;
        return n;
    }
}
