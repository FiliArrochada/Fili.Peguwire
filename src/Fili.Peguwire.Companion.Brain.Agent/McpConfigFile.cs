using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>
/// The per-process MCP configuration Claude Code reads with <c>--mcp-config</c> (05 § The BR1 child): one
/// server, <c>peguwire mcp --pipe &lt;name&gt;</c> named by the app's own copy's absolute path, its
/// <c>env</c> carrying the bridge key (<see cref="BridgeKey.Variable"/>), which Claude passes to the helper
/// alone. It sits in the user-only run folder (Linux: mode 0600 too), named after the app's process, and is
/// deleted at the agent's init, when the agent ends, and at the next start for any a crash left.
/// </summary>
public static class McpConfigFile
{
    const string Prefix = "mcp-";

    /// <summary>Writes the file for one agent process and returns its path.</summary>
    public static string Write(string runFolder, string helper, BridgeListener listener)
    {
        var path = Path.Combine(runFolder, $"{Prefix}{Environment.ProcessId}-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8))}.json");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var file = new FileStream(path, options);
        using var w = new Utf8JsonWriter(file);
        w.WriteStartObject();
        w.WriteStartObject("mcpServers");
        w.WriteStartObject(ToolCatalog.ServerName);
        w.WriteString("type", "stdio");
        w.WriteString("command", helper);
        w.WriteStartArray("args");
        w.WriteStringValue("mcp");
        w.WriteStringValue("--pipe");
        w.WriteStringValue(listener.Name);
        w.WriteEndArray();
        w.WriteStartObject("env");
        w.WriteString(BridgeKey.Variable, listener.Key.Encode());
        w.WriteEndObject();
        w.WriteEndObject();
        w.WriteEndObject();
        w.WriteEndObject();
        return path;
    }

    /// <summary>Deletes the files whose app process is gone (a crash left them); returns how many.</summary>
    public static int Sweep(string runFolder)
    {
        if (!Directory.Exists(runFolder))
            return 0;
        var removed = 0;
        foreach (var file in Directory.EnumerateFiles(runFolder, Prefix + "*.json"))
        {
            var parts = Path.GetFileNameWithoutExtension(file).Split('-');
            if (parts.Length != 3 || !int.TryParse(parts[1], out var pid) || Alive(pid))
                continue;
            try
            {
                File.Delete(file);
                removed++;
            }
            catch (IOException)
            {
            }
        }
        return removed;
    }

    internal static bool Alive(int pid)
    {
        if (pid == Environment.ProcessId)
            return true;
        try
        {
            using var p = Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
