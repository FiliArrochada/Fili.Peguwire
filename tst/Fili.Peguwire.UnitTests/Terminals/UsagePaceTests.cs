using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.UnitTests.Terminals;

/// <summary>Design 34: a window longer than a day forecasts from the last day's use, kept in settings.</summary>
public sealed class UsagePaceTests : IDisposable
{
    static readonly DateTimeOffset Now = new(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);
    static readonly DateTimeOffset Reset = Now.AddDays(3);
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-pace-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    static AgentLimit Week(double percent, DateTimeOffset? reset = null) => new("7d", 10_080, percent, reset ?? Reset);

    [Fact]
    public void A_day_from_forty_to_sixty_two_percent_fills_the_rest_at_that_days_pace()
    {
        // 38 points left at 22 a day: about 1.7 days, before the reset in 3.
        var full = AgentTexts.FullAt(Week(62), Now, Now, (Now.AddHours(-24), 40));
        Assert.Equal(Now.AddHours(38.0 / 22 * 24), full);

        // The window's average alone (opened 4 days ago, 62% since) would say about 2.5 days: later.
        Assert.Equal(Now.AddDays(4 * 38.0 / 62), AgentTexts.FullAt(Week(62), Now, Now));
    }

    [Fact]
    public void A_day_with_nothing_spent_forecasts_nothing()
    {
        Assert.Null(AgentTexts.FullAt(Week(62), Now, Now, (Now.AddHours(-24), 62)));
        // A faster day, but one that fills after the reset: no forecast either.
        Assert.Null(AgentTexts.FullAt(Week(62), Now, Now, (Now.AddHours(-24), 61)));
    }

    [Fact]
    public void Readings_are_kept_hourly_per_long_window_and_dropped_after_a_day_or_a_reset()
    {
        IEnumerable<AgentLimit> Report(double p, DateTimeOffset? reset = null) => [Week(p, reset), new AgentLimit("5h", 300, 70, Now.AddHours(2))];

        var kept = UsagePace.Next([], "claude", Report(40), Now.AddHours(-24))!;
        Assert.Equal([new UsageReading("claude", "7d", Reset.ToUnixTimeSeconds(), 40, Now.AddHours(-24).ToUnixTimeSeconds())], kept); // not the 5h one

        Assert.Null(UsagePace.Next(kept, "claude", Report(41), Now.AddHours(-23.5))); // within the hour: nothing new
        kept = UsagePace.Next(kept, "claude", Report(45), Now.AddHours(-20))!;
        Assert.Equal(2, kept.Count);

        // A day on, the oldest reading at least 20 h back is the one the pace starts from.
        Assert.Equal((Now.AddHours(-20), 45.0), UsagePace.DayAgo(kept, "claude", Week(62), Now));
        Assert.Equal((Now.AddHours(-24), 40.0), UsagePace.DayAgo(kept, "claude", Week(62), Now.AddHours(-3)));
        Assert.Null(UsagePace.DayAgo(kept, "claude", Week(62), Now.AddHours(-5))); // nothing 20 h old yet
        Assert.Null(UsagePace.DayAgo(kept, "codex", Week(62), Now)); // another agent's account
        Assert.Null(UsagePace.DayAgo(kept, "claude", new AgentLimit("5h", 300, 70, Now.AddHours(2)), Now)); // short window

        // After 25 hours a reading goes; after the window resets, all of that window's do.
        var later = UsagePace.Next(kept, "claude", Report(70), Now.AddHours(1.5))!;
        Assert.DoesNotContain(later, k => k.Percent == 40);
        var lastDay = UsagePace.Next([], "claude", Report(90), Reset.AddHours(-20))!;
        var reset = UsagePace.Next(lastDay, "claude", Report(2, Reset.AddDays(7)), Reset.AddHours(1))!;
        Assert.Equal([2.0], reset.Select(k => k.Percent));
    }

    [Fact]
    public void Two_accounts_of_one_agent_keep_each_their_own_day()
    {
        // The same agent's 7-day window on two accounts (two computers, say): one resets in 3 days, one in 5.
        var other = Now.AddDays(5);
        var kept = UsagePace.Next([], "claude", [Week(40)], Now.AddHours(-24))!;
        kept = UsagePace.Next(kept, "claude", [Week(10, other)], Now.AddHours(-23.8))!;

        // Within the hour each has its reading: taking turns adds nothing, so nothing is written.
        Assert.Null(UsagePace.Next(kept, "claude", [Week(41)], Now.AddHours(-23.6)));
        Assert.Null(UsagePace.Next(kept, "claude", [Week(11, other)], Now.AddHours(-23.4)));

        Assert.Equal((Now.AddHours(-24), 40.0), UsagePace.DayAgo(kept, "claude", Week(62), Now));
        Assert.Equal((Now.AddHours(-23.8), 10.0), UsagePace.DayAgo(kept, "claude", Week(30, other), Now));
    }

    [Fact]
    public void The_readings_live_in_settings_so_a_restart_keeps_the_days_pace()
    {
        var path = Path.Combine(_dir, "settings.json");
        var report = (double p, DateTimeOffset at) => new AgentReport { Agent = "claude", At = at, Limits = [Week(p)] };
        new UsagePace(new SettingsStore(path)).Saw(report(40, Now.AddHours(-24)));

        var pace = new UsagePace(new SettingsStore(path)); // the next start
        pace.Saw(report(62, Now));
        Assert.Equal((Now.AddHours(-24), 40.0), pace.DayAgo("claude", Week(62), Now));
    }
}
