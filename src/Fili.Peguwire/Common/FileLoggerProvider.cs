using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Common;

/// <summary>
/// <c>--log FILE</c>: every log line, Debug and up, appended to a file, for diagnosing a run. The app
/// logs methods, addresses, sizes and timings only, never terminal bytes or call parameters.
/// </summary>
public sealed class FileLoggerProvider(string path) : ILoggerProvider
{
    readonly Lock _gate = new();

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName[(categoryName.LastIndexOf('.') + 1)..]);

    public void Dispose()
    {
    }

    void Write(string line)
    {
        lock (_gate)
        {
            try
            {
                File.AppendAllText(path, line + Environment.NewLine);
            }
            catch (IOException)
            {
            }
        }
    }

    sealed class FileLogger(FileLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Debug;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;
            var line = $"{DateTime.Now:HH:mm:ss.fff} {logLevel.ToString()[..4].ToUpperInvariant()} {category}: {formatter(state, exception)}";
            owner.Write(exception is null ? line : $"{line} | {exception.GetType().Name}: {exception.Message}");
        }
    }
}
