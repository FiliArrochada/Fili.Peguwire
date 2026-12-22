using System.Diagnostics;
using System.Text.Json;
using Fili.Peguwire.Command.Reporting;

namespace Fili.Peguwire.Command;

/// <summary>
/// <c>peguwire</c>, the command agents run (ADR-0023). Besides the layout verbs and <c>mcp</c> (their MCP
/// server, <see cref="Mcp.McpLayout"/>): <c>mcp --pipe</c>, the companion's tool bridge (ADR-0029,
/// <see cref="Mcp.McpPipe"/>); <c>spawn</c>, how the companion starts its agent
/// (<see cref="Spawn.AgentSpawn"/>); and <c>report</c>:
/// <code>
/// peguwire report &lt;agent&gt; [&lt;event&gt;] [&lt;json&gt;]
/// peguwire report claude --statusline -- &lt;the person's status line command…&gt;
/// peguwire report claude --statusline-tee | { &lt;the person's status line command&gt;; }
/// </code>
/// A hook's call never fails the agent and prints nothing (several agents read a hook's output as
/// instructions): whatever happens, it exits 0, within <see cref="HookDeadline"/>. The one exception is
/// Claude Code's and Copilot's turn end with mail waiting, which prints the messages as a block answer
/// (<see cref="Reporting.TurnEndMail"/>, D83). The status line form
/// prints the wrapped command's output byte for byte and exits with its code.
/// </summary>
internal static class Program
{
    const string Usage = """
        peguwire report <agent> [<event>] [<json>]
        peguwire report claude --statusline -- <status line command...>
        peguwire report claude --statusline-tee | <status line command>

        Puts what an agent reports about itself (context, tokens, limits, compactions; numbers and
        ids only) on its Herdr Core terminal, as label peguwire.agent. Run by the agent's hooks.
        Agents: claude, codex, gemini, opencode, copilot.

        peguwire mcp --pipe <name>
        peguwire spawn <app pid> -- <program> [args...]

        The companion's tool bridge, and how its agent is started so that it ends with Peguwire:
        both started by Peguwire for its companion, never by hand.

        peguwire [--session <s>] [--json] ls | workspace new | workspace remove | move | place | name | flag | link | unlink | again | mail | inbox ...
        peguwire --skill [--as <agent>]
        peguwire mcp [--session <s>]

        Arranges Peguwire's layout and asks the person to look; --skill prints the manual for agents
        (--as: the skill file Peguwire teaches that agent), mcp serves the same as MCP tools on stdio.
        """;

    /// <summary>
    /// The most a hook's call takes, reading its input included: an agent waits for its hooks. Past it the
    /// call is given up (the record is written whole or not at all, so nothing is left half done).
    /// </summary>
    internal static readonly TimeSpan HookDeadline = TimeSpan.FromSeconds(6);

    /// <summary>The most the wrapped status line may take before it is ended with what it started.</summary>
    internal static readonly TimeSpan StatusLineDeadline = TimeSpan.FromSeconds(10);

    /// <summary>How long a status line's report may run on after the line is printed.</summary>
    internal static readonly TimeSpan StatusReportGrace = TimeSpan.FromMilliseconds(1500);

    internal static int Main(string[] args)
    {
        if (args is ["mcp", "--pipe", ..])
            return Mcp.McpPipe.Run(args);
        if (args is ["mcp", ..])
            return Mcp.McpLayout.Run(args);
        if (args is ["spawn", ..])
            return Spawn.AgentSpawn.Run(args);
        if (args is ["--skill"])
        {
            Console.Out.Write(Layout.Skill.Text);
            return 0;
        }
        if (args is ["--skill", "--as", var agent])
        {
            // The file Settings › Agents › Teach writes for that agent (design 21 §10.2), from this binary.
            if (Fili.Peguwire.Workspaces.AgentSkill.Supports(agent) is false)
            {
                Console.Error.WriteLine("peguwire --skill --as <agent>: agents with skills: " + string.Join(", ", Fili.Peguwire.Workspaces.AgentSkill.Agents) + ".");
                return 2;
            }
            Console.Out.Write(Fili.Peguwire.Workspaces.AgentSkill.Text(typeof(Program).Assembly.GetName().Version));
            return 0;
        }
        if (IsLayout(args))
            return Layout.LayoutRun.Run(args);
        if (args.Length == 0 || args[0] != "report")
        {
            // A person at a prompt, never a hook (every hook line starts with "report").
            Console.Error.WriteLine(Usage);
            return args.Length == 0 || args[0] is "--help" or "-h" ? 0 : 2;
        }
        // A hook's call, from here on: whatever is wrong with it (an agent this build does not know, set up by
        // a newer one), it exits 0 and prints nothing, as an agent reads a hook's output and failure as orders.
        if (args.Length < 2 || !Reporting.Reporter.Adapters.TryGetValue(args[1], out var adapter))
            return 0;

        if (args.Length > 2 && args[2] == "--statusline-tee")
        {
            using var stdout = Console.OpenStandardOutput();
            Tee(Console.IsInputRedirected ? Console.OpenStandardInput() : Stream.Null, stdout,
                input => Within(StatusReportGrace, () => ReportStatusLine(adapter, input)));
            return 0;
        }

        var dash = Array.IndexOf(args, "--");
        if (args.Length > 2 && args[2] == "--statusline")
            return dash > 0 && dash < args.Length - 1 ? StatusLine(adapter, args[(dash + 1)..]) : 0;

        // Mail is handed over first (taken out of the mail as its last step), the report after; the answer is printed
        // here, once the call has finished or run out of time, so nothing is half written to the agent.
        string? answer = null;
        using var deadline = new CancellationTokenSource(HookDeadline);
        Within(HookDeadline, () =>
        {
            if (ReadCall(args[2..]) is not { } input)
                return;
            answer = Reporting.TurnEndMail.Answer(args[1], input, () => Reporting.TurnEndMail.Take(deadline.Token));
            Reporter().Report(adapter, input);
        });
        if (answer is not null)
            Console.Out.Write(answer);
        return 0;
    }

    /// <summary>
    /// A layout verb (design 21 §4), after any <c>--session &lt;s&gt;</c> and <c>--json</c> in front of it. Never
    /// a hook's call: those start with <c>report</c>.
    /// </summary>
    internal static bool IsLayout(string[] args)
    {
        var i = 0;
        while (i < args.Length && args[i] is "--session" or "--json")
            i += args[i] == "--session" ? 2 : 1;
        return i < args.Length && Layout.LayoutVerbs.Verbs.Contains(args[i]);
    }

    /// <summary>
    /// Runs <paramref name="work"/> for at most <paramref name="deadline"/>; past it, or failing, it is left
    /// behind (a background thread, ended with the process). True when it finished in time.
    /// </summary>
    internal static bool Within(TimeSpan deadline, Action work)
    {
        var task = Task.Run(() =>
        {
            try
            {
                work();
            }
            catch (Exception)
            {
                // Never the agent's problem.
            }
        });
        return task.Wait(deadline);
    }

    static Reporter Reporter() =>
        new(new AgentFiles(), RecordStore.Default, new HcLabels(), new TerminalStatus(), new CoreHistory(Environment.GetEnvironmentVariable("HC_SESSION")), new HcTerminals());

    static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>
    /// The call's JSON comes from an argument when one is JSON (Codex's <c>notify</c>), else from
    /// stdin when it is redirected; a terminal's stdin is never read, it would wait for typing.
    /// </summary>
    internal static ReportInput? ReadCall(string[] rest, Func<string>? stdin = null)
    {
        var argJson = rest.LastOrDefault(a => a.TrimStart().StartsWith('{'));
        var text = argJson ?? (stdin is not null ? stdin() : Console.IsInputRedirected ? Console.In.ReadToEnd() : null);
        if (Json.Parse(text) is not { ValueKind: JsonValueKind.Object } json) return null;

        var named = rest.FirstOrDefault(a => !a.TrimStart().StartsWith('{'));
        var @event = named ?? Json.Str(json, "hook_event_name") ?? Json.Str(json, "type") ?? "";
        return new ReportInput(@event, json, Now);
    }

    /// <summary>
    /// <c>--statusline-tee</c>, first in a pipe into the person's own status line
    /// (<c>peguwire report claude --statusline-tee | { their command; }</c>, as Set up reporting writes
    /// it): passes the input on byte for byte and closes it at once, so their command runs as before
    /// and its output never passes through here; then reports. Errors stay here.
    /// </summary>
    internal static void Tee(Stream input, Stream output, Action<byte[]> report)
    {
        var buffer = new MemoryStream();
        try
        {
            input.CopyTo(buffer);
            output.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
            output.Flush();
        }
        catch (IOException) { } // their command did not read its input
        finally
        {
            output.Dispose();
        }
        try
        {
            report(buffer.ToArray());
        }
        catch (Exception) { }
    }

    static void ReportStatusLine(IAgentAdapter adapter, byte[] input)
    {
        if (Json.Parse(System.Text.Encoding.UTF8.GetString(input)) is { ValueKind: JsonValueKind.Object } json)
            Reporter().Report(adapter, new ReportInput("statusline", json, Now));
    }

    /// <summary>
    /// Runs the person's status line on the same stdin and prints its bytes unchanged; the report is
    /// made while it runs, so it adds next to nothing (design 22, S2).
    /// </summary>
    static int StatusLine(IAgentAdapter adapter, string[] command)
    {
        // The agent writes its JSON and closes; input that never ends is not waited for past a moment.
        var read = Task.Run(() =>
        {
            var stdin = new MemoryStream();
            if (Console.IsInputRedirected) Console.OpenStandardInput().CopyTo(stdin);
            return stdin.ToArray();
        });
        var input = read.Wait(TimeSpan.FromSeconds(2)) ? read.Result : [];

        Process child;
        try
        {
            // The person's own status line runs in the agent's folder, as it would without this wrapper (it
            // shows that folder, its git branch): the one child that keeps the folder it was given.
            var start = new ProcessStartInfo(command[0]) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true };
            foreach (var a in command.Skip(1)) start.ArgumentList.Add(a);
            child = Process.Start(start)!;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return 1;
        }

        var output = Task.Run(() =>
        {
            var m = new MemoryStream();
            child.StandardOutput.BaseStream.CopyTo(m);
            return m.ToArray();
        });
        try
        {
            child.StandardInput.BaseStream.Write(input);
            child.StandardInput.Close();
        }
        catch (IOException) { } // the status line ignored its input

        var report = Task.Run(() =>
        {
            try
            {
                if (Json.Parse(System.Text.Encoding.UTF8.GetString(input)) is { ValueKind: JsonValueKind.Object } json)
                    Reporter().Report(adapter, new ReportInput("statusline", json, Now));
            }
            catch (Exception) { }
        });

        // A status line that hangs (or leaves a child holding its output open) is ended, its whole tree, so
        // the agent is not held and nothing is left behind; what it printed by then is printed.
        var finished = output.Wait(StatusLineDeadline) && child.WaitForExit(StatusLineDeadline);
        if (!finished)
        {
            try
            {
                child.Kill(entireProcessTree: true);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
            }
        }
        var bytes = output.Wait(TimeSpan.FromSeconds(1)) ? output.Result : [];
        using (var o = Console.OpenStandardOutput())
            o.Write(bytes);
        report.Wait(StatusReportGrace);
        return finished ? child.ExitCode : 1;
    }
}
