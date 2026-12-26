// Fixtures for LogCallScanTests: one namespace that keeps the companion's log rule, one that breaks it.
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.UnitTests.Companion.LogFixtures.Good
{
    public enum TurnOutcome { Done, Refused }

    /// <summary>The shape the companion's facade must have: the logger and value types only.</summary>
    public static class GoodLog
    {
        public static void Turn(ILogger log, TurnOutcome outcome, int tools, TimeSpan took) =>
            log.LogInformation("Turn {Outcome} tools={Tools} took={Took}", outcome, tools, took);
    }

    public sealed class UsesFacade(ILogger log)
    {
        public void Run() => GoodLog.Turn(log, TurnOutcome.Done, 2, TimeSpan.FromSeconds(1));
    }
}

namespace Fili.Peguwire.UnitTests.Companion.LogFixtures.Bad
{
    public static class BadLog
    {
        public static void Said(ILogger log, string text) => log.LogInformation("Said {Text}", text);

        public static void Failed(ILogger log, Exception error) => log.LogWarning("Failed {Message}", error.Message);
    }

    public sealed class Chatty(ILogger log)
    {
        public void Run(string words) => log.LogInformation("Words {Words}", words);
    }

    public readonly record struct Said(string Text);

    public static class SneakyLog
    {
        public static void Pair(ILogger log, (string Words, int Count) pair) => log.LogInformation("{Count}", pair.Count);

        public static void Boxed(ILogger log, Said said) => log.LogInformation("{Length}", said.Text.Length);
    }

    public static class Printer
    {
        public static void Run(string words)
        {
            Console.Error.WriteLine(words);
            System.Diagnostics.Trace.WriteLine(words);
        }
    }
}
