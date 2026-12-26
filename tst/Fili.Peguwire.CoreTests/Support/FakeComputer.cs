using System.Text;
using System.Text.RegularExpressions;
using Fili.Peguwire.AgentSetup;
using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

/// <summary>A computer as its core shows it: files by path, edits as file.edit makes them, a few shell lines.</summary>
public sealed class FakeComputer(bool windows = false) : IComputerFiles
{
    public readonly Dictionary<string, byte[]> Files = new(StringComparer.Ordinal);
    public readonly HashSet<string> Dirs = new(StringComparer.Ordinal);
    public readonly List<string> Shell = [];
    public bool Windows = windows;

    public string? Text(string path) => Files.TryGetValue(path, out var b) ? Encoding.UTF8.GetString(b) : null;

    /// <summary>Shell lines that fail (the core's call gives no output).</summary>
    public Func<string, bool> Fails = _ => false;

    public Task<string?> ShellAsync(string line)
    {
        Shell.Add(line);
        if (Fails(line))
            return Task.FromResult<string?>(null);
        // A folder's files by name, as ls -1 and dir /b list them.
        if (Regex.Match(line, @"^ls -1 -- '(.*)'$") is { Success: true } ls)
            return Task.FromResult<string?>(string.Join("\n", Names(ls.Groups[1].Value + "/")) + "\n");
        if (Regex.Match(line, @"^dir /b ""(.*)""$") is { Success: true } dir)
            return Task.FromResult<string?>(string.Join("\r\n", Names(dir.Groups[1].Value + "\\")) + "\r\n");
        if (line == ComputerPlaces.WindowsLine)
            return Task.FromResult<string?>(Windows ? @"C:\Users\zoe|C:\Users\zoe\AppData\Local|AMD64|%CLAUDE_CONFIG_DIR%|%CODEX_HOME%|%COPILOT_HOME%|%XDG_CONFIG_HOME%" + "\r\n" : null);
        if (line == ComputerPlaces.UnixLine)
            return Task.FromResult<string?>(Windows ? null : "/home/dev|/home/dev/.local/share|x86_64|||/home/dev/.copilot-x|/home/dev/.config|Linux");
        if (Regex.Match(line, @"^\[ -d '(.*)' \]") is { Success: true } d)
            return Task.FromResult<string?>(Dirs.Contains(d.Groups[1].Value) ? "1\n" : "0\n");
        if (Regex.Match(line, @"^if exist ""(.*)\\"" ") is { Success: true } w)
            return Task.FromResult<string?>(Dirs.Contains(w.Groups[1].Value) ? "1\r\n" : "0\r\n");
        if (Regex.Match(line, @"^rm -f -- '(.*)'$") is { Success: true } rm)
            Files.Remove(rm.Groups[1].Value);
        if (Regex.Match(line, @"^del /f /q ""(.*)""$") is { Success: true } del)
            Files.Remove(del.Groups[1].Value);
        return Task.FromResult<string?>("");
    }

    IEnumerable<string> Names(string folder) =>
        Files.Keys.Where(k => k.StartsWith(folder, StringComparison.Ordinal) && k.IndexOfAny(['/', '\\'], folder.Length) < 0).Select(k => k[folder.Length..]);

    public Task<string?> ReadAsync(string path) => Task.FromResult(Text(path));

    public Task WriteAsync(string path, byte[] data)
    {
        Files[path] = data;
        return Task.CompletedTask;
    }

    public Task EditAsync(string path, IReadOnlyList<FileEdit> edits)
    {
        var text = Text(path) ?? throw new HerdrRpcException("file.edit", -32000, "not_found", HerdrErrorKinds.NotFound, null);
        foreach (var e in edits)
        {
            var first = text.IndexOf(e.Old, StringComparison.Ordinal);
            if (first < 0 || text.IndexOf(e.Old, first + 1, StringComparison.Ordinal) >= 0)
                throw new HerdrRpcException("file.edit", -32000, "edit_failed", "edit_failed", null);
        }
        foreach (var e in edits)
            text = text.Replace(e.Old, e.New, StringComparison.Ordinal);
        Files[path] = Encoding.UTF8.GetBytes(text);
        return Task.CompletedTask;
    }
}

/// <summary>A Linux reporter only, as a desktop build carrying one system's would have.</summary>
public sealed class LinuxReporter : IReporterBinaries
{
    public byte[]? For(string rid) => rid == "linux-x64" ? "reporter"u8.ToArray() : null;
    public Version? Version => null;
}
