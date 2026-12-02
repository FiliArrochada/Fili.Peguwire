using System.Text;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Common;

/// <summary>
/// This run's always-on log (<see cref="AppLog"/>): its file, and how much goes in it, which Settings
/// changes at once. Small by default: warnings, and how pairing and connections went (Information from
/// <c>Fili.Peguwire.Pairing</c> and <c>Fili.Peguwire.Transport</c>), never an exception's message.
/// Detailed: everything from Debug up, messages included. <c>--log-level detailed</c> makes one run
/// detailed whatever Settings say (<see cref="Forced"/>).
/// </summary>
public sealed class RunLog(string file, bool detailed, bool forced = false)
{
    volatile bool _detailed = detailed || forced;

    /// <summary>The file this run writes.</summary>
    public string File => file;

    /// <summary>The folder every run's log is in.</summary>
    public string Folder => Path.GetDirectoryName(file) ?? "";

    /// <summary>Detailed for this run from the command line: Settings cannot make it small.</summary>
    public bool Forced => forced;

    /// <summary>Everything, messages included; else the small log.</summary>
    public bool Detailed
    {
        get => _detailed;
        set => _detailed = value || forced;
    }

    /// <summary>Whether a line of <paramref name="level"/> from <paramref name="category"/> goes in.</summary>
    public bool Allows(string category, LogLevel level) =>
        level != LogLevel.None && level >= (Detailed ? LogLevel.Debug : SmallMinimum(category));

    /// <summary>
    /// The small log's least level for a category: Information for pairing and the carriers, Error for
    /// <c>hc connect</c>'s error output (a saved connection's ssh prints the account and host there),
    /// Warning for the rest.
    /// </summary>
    internal static LogLevel SmallMinimum(string category) =>
        Under(category, "HerdrNet.Transport.HcConnectTransport") ? LogLevel.Error
        : Under(category, "Fili.Peguwire.Pairing") || Under(category, "Fili.Peguwire.Transport") ? LogLevel.Information
        : LogLevel.Warning;

    static bool Under(string category, string prefix) =>
        category.StartsWith(prefix, StringComparison.Ordinal) && (category.Length == prefix.Length || category[prefix.Length] == '.');

    /// <summary>The last <paramref name="count"/> lines this run wrote (its file's end only), or none.</summary>
    public IReadOnlyList<string> Tail(int count, int maxBytes = 64 * 1024)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var start = Math.Max(0, stream.Length - maxBytes);
            stream.Seek(start, SeekOrigin.Begin);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var lines = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();
            if (start > 0 && lines.Count > 0)
                lines.RemoveAt(0); // cut in the middle
            return lines.TakeLast(count).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
