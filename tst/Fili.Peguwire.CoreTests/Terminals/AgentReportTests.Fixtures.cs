using System.Text;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

/// <summary>The report and clock these tests and others use, kept apart so the GUI-side tests compile them too.</summary>
public partial class AgentReportTests
{
    // 2026-11-29 14:00 UTC, and that clock's zone is UTC, so times read the same on every machine.
    internal static readonly DateTimeOffset Now = new(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);

    internal sealed class UtcClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    internal static string Label(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

    static long Ms(DateTimeOffset at) => at.ToUnixTimeMilliseconds();

    // As the reporter writes it: camelCase, nulls left out.
    internal static readonly string Full = $$"""
        {"v":1,"seq":4,"at":{{Ms(Now.AddMinutes(-1))}},"agent":"claude","session":"s-1","model":"opus",
         "ctx":{"used":84000,"size":200000,"pct":42},"tokens":{"in":120500,"out":8200,"cacheRead":90000},
         "cost":1.234,"turns":3,"turnCost":0.0912,"compactions":2,"lastCompact":{{Ms(Now.AddHours(-1))}},
         "limits":[{"name":"5h","minutes":300,"pct":15,"resetsAt":{{Ms(Now.AddHours(1))}}},{"name":"7d","minutes":10080,"pct":46.4,"resetsAt":{{Ms(Now.AddDays(2))}}}]}
        """;

    internal static Terminal WithReport(Terminal t, string? json) => json is null ? t : t with
    {
        Labels = new Dictionary<string, string>(t.Labels) { [AgentReport.Label] = Label(json) },
    };
}
