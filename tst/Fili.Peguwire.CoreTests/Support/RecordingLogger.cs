using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.UnitTests;

/// <summary>Keeps every line logged, with its level, for a test to read.</summary>
public sealed class RecordingLogger(LogLevel minimum = LogLevel.Trace) : ILogger
{
    public List<(LogLevel Level, string Text)> Lines { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= minimum;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel))
            lock (Lines)
                Lines.Add((logLevel, formatter(state, exception) + (exception is null ? "" : " | " + exception)));
    }

    public string All => string.Join("\n", Lines.Select(l => l.Text));
}
