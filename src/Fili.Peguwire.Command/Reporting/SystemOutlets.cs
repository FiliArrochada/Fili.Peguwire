using System.Diagnostics;
using System.Text;
using System.Text.Json;
using HerdrNet.Transport;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>The real files and environment.</summary>
internal sealed class AgentFiles : IAgentFiles
{
    public string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public string? Env(string name) => Environment.GetEnvironmentVariable(name);

    public string? LastLine(string path, string marker) => FileTail.LastLine(path, marker);
}

/// <summary>Reads a JSONL file from its end, never more than its last 4 MiB.</summary>
internal static class FileTail
{
    const int MaxBytes = 4 << 20;

    public static string? LastLine(string path, string marker)
    {
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            for (var window = 64 << 10; ; window *= 4)
            {
                var take = (int)Math.Min(Math.Min(f.Length, MaxBytes), window);
                var buffer = new byte[take];
                f.Seek(f.Length - take, SeekOrigin.Begin);
                f.ReadExactly(buffer);
                var lines = Encoding.UTF8.GetString(buffer).Split('\n');
                // The first piece may be the tail of a longer line, unless the window holds the whole file.
                var from = take == f.Length ? 0 : 1;
                for (var i = lines.Length - 1; i >= from; i--)
                    if (lines[i].Contains(marker, StringComparison.Ordinal))
                        return lines[i].TrimEnd('\r');
                if (take == f.Length || take == MaxBytes) return null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}

/// <summary>Each terminal's last record in a file of its own under the temp folder, updated under a lock file.</summary>
internal sealed class RecordStore(string folder) : IRecordStore
{
    public static RecordStore Default => new(Path.Combine(Path.GetTempPath(), "peguwire-report"));

    public void Update(string key, Func<AgentRecord?, AgentRecord?> update)
    {
        Directory.CreateDirectory(folder);
        var safe = string.Concat(key.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        var file = Path.Combine(folder, safe + ".json");

        using var gate = Lock(file + ".lock");
        AgentRecord? stored = null;
        try
        {
            if (File.Exists(file))
                stored = JsonSerializer.Deserialize(File.ReadAllText(file), RecordJson.Default.AgentRecord);
        }
        catch (JsonException) { }

        if (update(stored) is { } next)
            File.WriteAllText(file, JsonSerializer.Serialize(next, RecordJson.Default.AgentRecord));
    }

    static FileStream? Lock(string path)
    {
        for (var i = 0; i < 50; i++)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (IOException)
            {
                Thread.Sleep(10);
            }
        }
        return null; // another call held it half a second: go on unlocked rather than hold the agent
    }
}

/// <summary>Sets labels through <c>hc label</c>, which reaches the core named by the inherited <c>HC_SESSION</c>.</summary>
internal sealed class HcLabels : ILabelSink
{
    public bool Set(string terminal, string key, string value)
    {
        var hc = HcLocator.Find();
        if (hc is null) return false;
        var start = new ProcessStartInfo(hc)
        {
            UseShellExecute = false,
            // hc label may start a core that is not running: never in the folder this was run from.
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) is { Length: > 0 } home && Directory.Exists(home) ? home : Path.GetTempPath(),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("label");
        start.ArgumentList.Add(terminal);
        start.ArgumentList.Add($"{key}={value}");
        try
        {
            using var p = Process.Start(start)!;
            p.StandardInput.Close();
            var drain = Task.WhenAll(p.StandardOutput.ReadToEndAsync(), p.StandardError.ReadToEndAsync());
            if (!p.WaitForExit(5000))
            {
                p.Kill();
                return false;
            }
            drain.Wait(1000);
            return p.ExitCode == 0;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}

/// <summary>
/// Writes OSC 7501 to the terminal the agent runs in. Works where the hook still has it (Gemini's
/// hooks, an OpenCode plugin's child on Linux); where it has not (a hook on a console of its own),
/// nothing happens.
/// </summary>
internal sealed class TerminalStatus : IStatusOut
{
    public void Write(string state, string? kind, string app)
    {
        var report = $"\u001b]7501;state={state}{(kind is null ? "" : $":kind={kind}")}:app={app}\u0007";
        try
        {
            using var tty = new FileStream(OperatingSystem.IsWindows() ? "CONOUT$" : "/dev/tty", FileMode.Open, FileAccess.Write);
            tty.Write(Encoding.ASCII.GetBytes(report));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
        }
    }
}
