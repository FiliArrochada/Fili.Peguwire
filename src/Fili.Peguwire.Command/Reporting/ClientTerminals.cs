using System.Diagnostics;
using System.Text.Json;
using HerdrNet.Transport;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>The terminal a session's client runs in, and the process running it there (its foreground).</summary>
internal sealed record ClientTerminal(string Address, int? Pid);

/// <summary>Finds the terminal an agent's session runs in when the call cannot say it (<see cref="IAgentAdapter.Shared"/>).</summary>
internal interface ITerminalFinder
{
    /// <summary>The one live terminal running <paramref name="agent"/> (in <paramref name="folder"/> when known); null when none or more than one.</summary>
    ClientTerminal? Find(string agent, string? folder);
}

/// <summary>What a terminal's foreground is: its process, command line and folder.</summary>
internal sealed record Foreground(int? Pid, IReadOnlyList<string> Argv, string? Cwd);

/// <summary>
/// The choice <see cref="ITerminalFinder"/> makes, apart from how terminals are read: the one live terminal
/// whose foreground runs the agent, in the client's folder when the call names it. Two such terminals are
/// never told apart by guessing: then nothing is labelled, as it is when none runs it.
/// </summary>
internal static class ClientTerminals
{
    /// <summary>The most live terminals looked at: past it, none is chosen (each costs a call to the core).</summary>
    public const int MaxLooked = 32;

    public static ClientTerminal? Pick(string agent, string? folder, IReadOnlyList<string> live, Func<string, Foreground?> foreground)
    {
        if (live.Count > MaxLooked)
            return null;
        ClientTerminal? found = null;
        foreach (var address in live)
        {
            if (foreground(address) is not { } fg || !Runs(agent, fg.Argv)
                || folder is not null && !SameFolder(fg.Cwd, folder))
                continue;
            if (found is not null)
                return null;
            found = new ClientTerminal(address, fg.Pid);
        }
        return found;
    }

    /// <summary>
    /// The agent's name in its command line, letters and digits compared: its program (<c>cline</c>), a script
    /// it runs (<c>node …/bin/cline</c>) or its installation's folder (Hermes' <c>python -c …/.hermes/hermes-agent…</c>).
    /// </summary>
    internal static bool Runs(string agent, IReadOnlyList<string> argv) =>
        argv.Any(a => new string(a.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()).Contains(agent, StringComparison.Ordinal));

    static bool SameFolder(string? a, string b) =>
        a is not null && string.Equals(a.TrimEnd('/'), b.TrimEnd('/'), StringComparison.Ordinal);
}

/// <summary>Reads the core named by the inherited <c>HC_SESSION</c>: its live terminals (<c>hc ls</c>), then each one's foreground (<c>hc get</c>).</summary>
internal sealed class HcTerminals : ITerminalFinder
{
    public ClientTerminal? Find(string agent, string? folder)
    {
        var hc = HcLocator.Find();
        if (hc is null || Run(hc, "ls", "--json") is not { } list)
            return null;
        var live = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(list);
            if (doc.RootElement.TryGetProperty("terminals", out var terminals) && terminals.ValueKind == JsonValueKind.Array)
                foreach (var t in terminals.EnumerateArray())
                    if (Json.Str(t, "state") == "live" && Json.Str(t, "address") is { } address)
                        live.Add(address);
        }
        catch (JsonException)
        {
            return null;
        }
        return ClientTerminals.Pick(agent, folder, live, address => Foreground(hc, address));
    }

    static Foreground? Foreground(string hc, string address)
    {
        if (Run(hc, "get", address) is not { } text)
            return null;
        try
        {
            using var doc = JsonDocument.Parse(text);
            if (!doc.RootElement.TryGetProperty("foreground", out var fg) || fg.ValueKind != JsonValueKind.Object)
                return null;
            var argv = fg.TryGetProperty("argv", out var a) && a.ValueKind == JsonValueKind.Array
                ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
                : [];
            int? pid = fg.TryGetProperty("pid", out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var n) ? n : null;
            return new Foreground(pid, argv, Json.Str(fg, "cwd"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>One <c>hc</c> call's output; null when it failed or took over a second.</summary>
    static string? Run(string hc, params string[] args)
    {
        var start = new ProcessStartInfo(hc)
        {
            UseShellExecute = false,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) is { Length: > 0 } home && Directory.Exists(home) ? home : Path.GetTempPath(),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        try
        {
            using var p = Process.Start(start)!;
            p.StandardInput.Close();
            var output = p.StandardOutput.ReadToEndAsync();
            var errors = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(1000))
            {
                p.Kill();
                return null;
            }
            Task.WaitAll([output, errors], 500);
            return p.ExitCode == 0 && output.IsCompletedSuccessfully ? output.Result : null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or AggregateException)
        {
            return null;
        }
    }
}
