using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.Common;

/// <summary>One computer as diagnostics show it: its name, whether it is connected, and how it is reached.</summary>
public sealed record DiagnosticsComputer(string Name, bool Connected, string Way);

/// <summary>
/// What *Copy diagnostics* puts on the clipboard for whoever helps (docs/design/26), in English: the
/// version and system, each computer (name, connected or not, the kind of way in and its address,
/// never an account or a command), how detailed the log is, and the end of this run's log, which holds
/// codes, addresses and timings only. Plain text, each outside value on one line (<see cref="SafeText"/>).
/// </summary>
public static class Diagnostics
{
    /// <summary>How many of the log's last lines go in.</summary>
    public const int LogLines = 60;

    /// <summary>This build's version, without the commit.</summary>
    public static string Version() =>
        typeof(Diagnostics).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "?";

    /// <summary>How a computer is reached, for diagnostics: the pairing's kind and address, a saved command (not shown), or this computer.</summary>
    public static string Way(PairedMachine? paired, bool command) =>
        paired is { } p ? $"{p.Kind} {SafeText.OneLine(p.Host, 253)}:{p.Port}" : command ? "saved command" : "this computer";

    public static string Build(IEnumerable<DiagnosticsComputer> computers, RunLog? log, DateTimeOffset now)
    {
        var text = new StringBuilder();
        text.AppendLine($"Peguwire {Version()} diagnostics, {now:yyyy-MM-dd HH:mm zzz}");
        text.AppendLine($"System: {RuntimeInformation.OSDescription}, {RuntimeInformation.OSArchitecture}, .NET {Environment.Version}");
        text.AppendLine("Computers:");
        foreach (var computer in computers)
            text.AppendLine($"  {SafeText.OneLine(computer.Name, 100)}: {(computer.Connected ? "connected" : "not connected")}, {computer.Way}");
        if (log is null)
        {
            text.Append("Log: none this run");
            return text.ToString();
        }

        text.AppendLine($"Log: {(log.Detailed ? "detailed" : "small")}{(log.Forced ? " (--log-level detailed)" : "")}, {Path.GetFileName(log.File)}");
        var tail = log.Tail(LogLines);
        text.Append($"Last {tail.Count} log lines:");
        foreach (var line in tail)
            text.Append(Environment.NewLine).Append("  ").Append(SafeText.OneLine(line, 1000));
        return text.ToString();
    }
}
