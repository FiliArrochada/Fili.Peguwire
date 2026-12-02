using System.Diagnostics;
using System.Text.Json;
using Fili.Peguwire.Command.Reporting;

namespace Fili.Peguwire.Command;

/// <summary>
/// <c>peguwire</c>, the command agents run (ADR-0023). So far one verb:
/// <code>
/// peguwire report &lt;agent&gt; [&lt;event&gt;] [&lt;json&gt;]
/// peguwire report claude --statusline -- &lt;the person's status line command…&gt;
/// peguwire report claude --statusline-tee | { &lt;the person's status line command&gt;; }
/// </code>
/// A hook's call never fails the agent and prints nothing (several agents read a hook's output as
/// instructions): whatever happens, it exits 0. The status line form prints the wrapped command's
/// output byte for byte and exits with its code.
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
        """;

    static int Main(string[] args)
    {
        if (args.Length < 2 || args[0] != "report" || !Reporting.Reporter.Adapters.TryGetValue(args[1], out var adapter))
        {
            Console.Error.WriteLine(Usage);
            return args.Length == 0 || args[0] is "--help" or "-h" ? 0 : 2;
        }

        if (args.Length > 2 && args[2] == "--statusline-tee")
        {
            using var stdout = Console.OpenStandardOutput();
            Tee(Console.IsInputRedirected ? Console.OpenStandardInput() : Stream.Null, stdout, input => ReportStatusLine(adapter, input));
            return 0;
        }

        var dash = Array.IndexOf(args, "--");
        if (args.Length > 2 && args[2] == "--statusline")
            return dash > 0 && dash < args.Length - 1 ? StatusLine(adapter, args[(dash + 1)..]) : 0;

        try
        {
            if (ReadCall(args[2..]) is { } input)
                Reporter().Report(adapter, input);
        }
        catch (Exception)
        {
            // Never the agent's problem.
        }
        return 0;
    }

    static Reporter Reporter() =>
        new(new AgentFiles(), RecordStore.Default, new HcLabels(), new TerminalStatus(), new CoreHistory(Environment.GetEnvironmentVariable("HC_SESSION")));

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
        var stdin = new MemoryStream();
        if (Console.IsInputRedirected) Console.OpenStandardInput().CopyTo(stdin);
        var input = stdin.ToArray();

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

        var bytes = output.Result;
        child.WaitForExit();
        using (var o = Console.OpenStandardOutput())
            o.Write(bytes);
        report.Wait(5000);
        return child.ExitCode;
    }
}
