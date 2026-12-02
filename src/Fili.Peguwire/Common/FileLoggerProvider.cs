using Fili.Peguwire.Transport;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Common;

/// <summary>
/// Log lines appended to a file, for diagnosing what happened afterwards: <c>--log FILE</c> (Debug and up)
/// or the always-on log (<see cref="AppLog"/>). The app logs methods, addresses, sizes and timings only,
/// never terminal bytes or call parameters. Every line is one line (<see cref="SafeText.OneLine"/>: a
/// name from a pairing code cannot forge another), and an exception is written by its types
/// (<see cref="Unreachable.Chain"/>), its message only when <paramref name="messages"/>: messages carry
/// names, paths and text the other side chose. Past <paramref name="maxBytes"/> the file is moved to
/// <c>.1</c> (replacing the last) and begun again. Several processes may write one file: each line is
/// a single append, opened shared. With a <paramref name="run"/> (the always-on log), what goes in and
/// whether messages do follow it, as Settings change it. The person's home folder is written as
/// <c>~</c> (<paramref name="home"/>, the profile folder by default): a path in a message (hc's, a
/// key's) would otherwise name their account in every log and in Copy diagnostics; the account's name
/// (<paramref name="user"/>) as <c>&lt;user&gt;</c> wherever it stands as a word (a core's pipe).
/// </summary>
public sealed class FileLoggerProvider(string path, LogLevel minimum = LogLevel.Debug, bool messages = true, long maxBytes = 0, RunLog? run = null,
    string? home = null, string? user = null) : ILoggerProvider
{
    readonly Lock _gate = new();
    readonly string _home = (home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)).TrimEnd('/', Path.DirectorySeparatorChar);

    readonly System.Text.RegularExpressions.Regex? _account = AccountPattern(user ?? Environment.UserName);

    /// <summary>The account's name as a whole word (Herdr Core's pipe names carry it), or null when too short to tell from a word.</summary>
    static System.Text.RegularExpressions.Regex? AccountPattern(string name) =>
        name.Length < 3 ? null
        : new("(?<![A-Za-z0-9])" + System.Text.RegularExpressions.Regex.Escape(name) + "(?![A-Za-z0-9])",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// <paramref name="line"/> with the home folder as <c>~</c> (ignoring case on Windows, as its paths do),
    /// then the account's name as <c>&lt;user&gt;</c>.
    /// </summary>
    internal string HideHome(string line)
    {
        if (_home.Length >= 3)
            line = line.Replace(_home, "~", OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        return _account?.Replace(line, "<user>") ?? line;
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
    }

    void Write(string line)
    {
        lock (_gate)
        {
            try
            {
                if (maxBytes > 0 && new FileInfo(path) is { Exists: true, Length: var length } && length > maxBytes)
                    File.Move(path, path + ".1", overwrite: true);
                using var file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                if (file.Length == 0 && !OperatingSystem.IsWindows() && !OperatingSystem.IsBrowser())
                    File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                var bytes = System.Text.Encoding.UTF8.GetBytes(HideHome(line) + Environment.NewLine);
                file.Write(bytes);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>The exception as written: its types and socket errors; with messages on, each message on one line too.</summary>
    internal string Describe(Exception exception)
    {
        var chain = Unreachable.Chain(exception);
        return (run?.Detailed ?? messages) ? $"{chain}: {SafeText.OneLine(exception.Message, 500)}" : chain;
    }

    bool Allows(string category, LogLevel level) =>
        run?.Allows(category, level) ?? (level >= minimum && level != LogLevel.None);

    sealed class FileLogger(FileLoggerProvider owner, string fullCategory) : ILogger
    {
        readonly string _category = fullCategory[(fullCategory.LastIndexOf('.') + 1)..];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => owner.Allows(fullCategory, logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {logLevel.ToString()[..4].ToUpperInvariant()} {_category}: {SafeText.OneLine(formatter(state, exception))}";
            owner.Write(exception is null ? line : $"{line} | {owner.Describe(exception)}");
        }
    }
}
