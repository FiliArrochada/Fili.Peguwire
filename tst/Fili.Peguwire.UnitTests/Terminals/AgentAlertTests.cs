using Fili.Peguwire.Common;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.UnitTests.AgentReportTests;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The rate-limited state, the reset notice and the system's notifications (docs/design/22 step 4, D15).
/// Times are UTC on a clock the test moves; 14:00 is "now", as in <see cref="AgentReportTests"/>.
/// </summary>
public class AgentAlertTests
{
    sealed class MovingClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    static long Ms(DateTimeOffset at) => at.ToUnixTimeMilliseconds();

    /// <summary>Stopped on a limit at 13:50; the 5-hour window at <paramref name="fiveHour"/>% resets at 15:00, the 7-day one at <paramref name="sevenDay"/>% in two days.</summary>
    static string Limited(int fiveHour = 100, int sevenDay = 46, int stoppedMinutesAgo = 10) => $$"""
        {"v":1,"agent":"claude","rateLimitedAt":{{Ms(Now.AddMinutes(-stoppedMinutesAgo))}},
         "limits":[{"name":"5h","minutes":300,"pct":{{fiveHour}},"resetsAt":{{Ms(Now.AddHours(1))}}},
                   {"name":"7d","minutes":10080,"pct":{{sevenDay}},"resetsAt":{{Ms(Now.AddDays(2))}}}]}
        """;

    static AgentReport Report(string json) => AgentReport.Parse(Label(json))!;

    // ---- When a rate-limited agent can go on ------------------------------------------------

    [Fact]
    public void Stopped_on_a_limit_it_waits_for_the_fullest_window_to_reset()
    {
        Assert.Equal(Now.AddHours(1), Report(Limited(fiveHour: 100, sevenDay: 46)).RateLimitedUntil);
        Assert.Equal(Now.AddDays(2), Report(Limited(fiveHour: 30, sevenDay: 100)).RateLimitedUntil);
        // Both full: the later reset, as the agent cannot go on before both have.
        Assert.Equal(Now.AddDays(2), Report(Limited(fiveHour: 100, sevenDay: 100)).RateLimitedUntil);
    }

    [Fact]
    public void A_window_that_reset_before_the_stop_is_not_the_one_that_stopped_it()
    {
        // Stopped at 13:50, but the full 5-hour window reset at 13:30: it is the 7-day one.
        var r = Report($$"""
            {"v":1,"agent":"claude","rateLimitedAt":{{Ms(Now.AddMinutes(-10))}},
             "limits":[{"name":"5h","minutes":300,"pct":100,"resetsAt":{{Ms(Now.AddMinutes(-30))}}},
                       {"name":"7d","minutes":10080,"pct":60,"resetsAt":{{Ms(Now.AddDays(2))}}}]}
            """);

        Assert.Equal(Now.AddDays(2), r.RateLimitedUntil);
    }

    [Fact]
    public void Without_a_stop_or_a_known_reset_there_is_no_time_and_never_a_guess()
    {
        Assert.Null(Report(Full).RateLimitedUntil); // limits, but never stopped
        var bare = Report($$"""{"v":1,"agent":"opencode","rateLimitedAt":{{Ms(Now.AddMinutes(-10))}}}""");
        Assert.Null(bare.RateLimitedUntil);
        Assert.True(bare.IsRateLimited(Now)); // stopped, time unknown: still rate limited
    }

    [Fact]
    public void Once_the_reset_time_passes_it_is_no_longer_rate_limited()
    {
        var r = Report(Limited());

        Assert.True(r.IsRateLimited(Now));
        Assert.False(r.IsRateLimited(Now.AddHours(1)));
    }

    // ---- The row and the details ------------------------------------------------------------

    [Fact]
    public void A_rate_limited_row_shows_until_when_in_place_of_its_age_and_says_it()
    {
        var clock = new MovingClock(Now);
        var row = new TerminalItemViewModel(WithReport(T(status: "done") with { Name = "api" }, Limited()), clock);

        Assert.Equal("until 3:00 PM", row.Age);
        Assert.Contains("rate limited until 3:00 PM", row.AccessibleName);
        Assert.Contains("\nrate limited until 3:00 PM", row.RowTip);

        clock.Now = Now.AddHours(1).AddMinutes(1);
        row.RefreshAge();

        Assert.DoesNotContain("until", row.Age);
        Assert.DoesNotContain("rate limited", row.AccessibleName);
        Assert.DoesNotContain("rate limited", row.RowTip);
    }

    [Fact]
    public void A_time_reads_the_same_on_every_os_with_a_plain_space_before_pm()
    {
        // ICU on Linux writes "3:00<U+202F>PM"; Windows writes a plain space. Build the Linux pattern here
        // so this holds on whichever OS runs it.
        var linuxLike = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.GetCultureInfo("en-US").Clone();
        linuxLike.DateTimeFormat.ShortTimePattern = "h:mm" + (char)0x202F + "tt";

        Assert.Equal("3:00 PM", AgentTexts.ShortTime(new DateTimeOffset(2026, 5, 1, 15, 0, 0, TimeSpan.Zero), linuxLike));
    }

    [Fact]
    public void The_details_say_since_when_and_until_when()
    {
        var details = AgentTexts.Details(Report(Limited()), new UtcClock(Now));

        Assert.Contains(("Rate limited", "since 1:50 PM, until 3:00 PM"), details);
    }

    // ---- The watch ----------------------------------------------------------------------------

    static AlertSubject Subject(string key, TerminalDisplayState state, AgentReport? report = null) =>
        new(key, key, state, state == TerminalDisplayState.NeedsYou ? "needs you: permission" : "working", report);

    [Fact]
    public void The_first_look_says_nothing_of_what_is_already_so()
    {
        var clock = new MovingClock(Now.AddHours(2)); // the reset is already past
        var watch = new AgentAlertWatch(clock);
        AlertSubject[] now = [Subject("a", TerminalDisplayState.NeedsYou), Subject("b", TerminalDisplayState.Done, Report(Limited()))];

        Assert.Empty(watch.Next(now));
        Assert.Empty(watch.Next(now));
    }

    [Fact]
    public void Terminals_arriving_after_the_first_look_bring_no_news_of_what_already_passed()
    {
        // Found live: the window looks before its computer's terminals have arrived.
        var clock = new MovingClock(Now.AddHours(2)); // the reset is already past
        var watch = new AgentAlertWatch(clock);
        Assert.Empty(watch.Next([]));

        Assert.Empty(watch.Next([Subject("b", TerminalDisplayState.Done, Report(Limited()))]));
    }

    [Fact]
    public void A_terminal_coming_to_need_you_is_said_once_each_time()
    {
        var watch = new AgentAlertWatch(new MovingClock(Now));
        watch.Next([Subject("a", TerminalDisplayState.Working)]);

        var said = Assert.Single(watch.Next([Subject("a", TerminalDisplayState.NeedsYou)]));
        Assert.Equal(new AgentAlert(AgentAlertKind.NeedsYou, "a", "a", "needs you: permission"), said);
        Assert.Empty(watch.Next([Subject("a", TerminalDisplayState.NeedsYou)]));

        watch.Next([Subject("a", TerminalDisplayState.Working)]);
        Assert.Single(watch.Next([Subject("a", TerminalDisplayState.NeedsYou)]));
    }

    [Fact]
    public void A_terminal_first_seen_needing_you_is_shown_not_announced()
    {
        var watch = new AgentAlertWatch(new MovingClock(Now));
        watch.Next([Subject("a", TerminalDisplayState.Working)]);

        // A computer coming back brings terminals already waiting: the sidebar shows them.
        Assert.Empty(watch.Next([Subject("a", TerminalDisplayState.Working), Subject("other/b", TerminalDisplayState.NeedsYou)]));
    }

    [Fact]
    public void What_came_to_need_you_while_out_of_sight_is_said_when_it_comes_back()
    {
        var clock = new MovingClock(Now);
        var watch = new AgentAlertWatch(clock);
        watch.Next([Subject("a", TerminalDisplayState.Working), Subject("b", TerminalDisplayState.NeedsYou), Subject("c", TerminalDisplayState.Working)]);

        // The phone's line to that computer is lost: its terminals leave the list.
        Assert.Empty(watch.Next([]));

        // Back: a came to need you meanwhile (said); b was already waiting when the line went (not said
        // again); c is still working.
        var said = Assert.Single(watch.Next([Subject("a", TerminalDisplayState.NeedsYou),
            Subject("b", TerminalDisplayState.NeedsYou), Subject("c", TerminalDisplayState.Working)]));
        Assert.Equal("a", said.Key);

        // b answered while away comes back done: its notification is taken back.
        watch.Next([]);
        watch.Next([Subject("b", TerminalDisplayState.Done)]);
        Assert.Equal(["b"], watch.Answered);

        // Away longer than a day, a terminal is new again: shown, not announced.
        watch.Next([Subject("d", TerminalDisplayState.Working)]);
        watch.Next([]);
        clock.Now += AgentAlertWatch.AwayFor + TimeSpan.FromMinutes(1);
        watch.Next([]);
        Assert.Empty(watch.Next([Subject("d", TerminalDisplayState.NeedsYou)]));
    }

    [Fact]
    public void A_new_terminal_at_an_address_seen_before_is_not_compared_with_the_old_one()
    {
        // Herdr Core started again while out of reach: its new t1 is another terminal, found already waiting.
        var watch = new AgentAlertWatch(new MovingClock(Now));
        watch.Next([Subject("t1", TerminalDisplayState.Working) with { Started = 1000 }]);
        watch.Next([]);
        Assert.Empty(watch.Next([Subject("t1", TerminalDisplayState.NeedsYou) with { Started = 2000 }]));

        // The same terminal back (its start unchanged) still is.
        watch.Next([Subject("t2", TerminalDisplayState.Working) with { Started = 3000 }]);
        watch.Next([]);
        Assert.Single(watch.Next([Subject("t2", TerminalDisplayState.NeedsYou) with { Started = 3000 }]));
    }

    [Fact]
    public void A_usage_limit_reset_is_said_once_when_its_time_passes()
    {
        var clock = new MovingClock(Now);
        var watch = new AgentAlertWatch(clock);
        AlertSubject[] limited = [Subject("a", TerminalDisplayState.Done, Report(Limited()))];
        Assert.Empty(watch.Next(limited));

        clock.Now = Now.AddMinutes(59);
        Assert.Empty(watch.Next(limited));

        clock.Now = Now.AddHours(1);
        var said = Assert.Single(watch.Next(limited));
        Assert.Equal(new AgentAlert(AgentAlertKind.LimitReset, "a", "a", "usage limit reset at 3:00 PM"), said);
        Assert.Empty(watch.Next(limited));

        // Stopped again later (15:05, the window now resetting at 16:00): a new stop, said again when it resets.
        AlertSubject[] again = [Subject("a", TerminalDisplayState.Done, Report($$"""
            {"v":1,"agent":"claude","rateLimitedAt":{{Ms(Now.AddMinutes(65))}},
             "limits":[{"name":"5h","minutes":300,"pct":100,"resetsAt":{{Ms(Now.AddHours(2))}}}]}
            """))];
        clock.Now = Now.AddMinutes(70);
        Assert.Empty(watch.Next(again));
        clock.Now = Now.AddHours(2);
        Assert.Single(watch.Next(again));
    }

    [Fact]
    public void A_reset_names_that_agents_sessions_worth_starting_fresh_the_largest_first()
    {
        var clock = new MovingClock(Now);
        var watch = new AgentAlertWatch(clock);
        AgentReport Sends(string agent, int used) => Report($$$"""{"v":1,"agent":"{{{agent}}}","ctx":{"used":{{{used}}},"pct":60}}""");
        AlertSubject[] subjects =
        [
            Subject("a", TerminalDisplayState.Done, Report(Limited())),
            new("pc/t2", "api", TerminalDisplayState.Done, "done", Sends("claude", 120_000), OffersFresh: true),
            new("pc/t3", "docs", TerminalDisplayState.Idle, "idle", Sends("claude", 171_000), OffersFresh: true),
            new("pc/t4", "small", TerminalDisplayState.Idle, "idle", Sends("claude", 30_000)),                   // no cue
            new("pc/t5", "other", TerminalDisplayState.Idle, "idle", Sends("codex", 190_000), OffersFresh: true), // another agent's quota
        ];
        watch.Next(subjects);

        clock.Now = Now.AddHours(1);

        var said = Assert.Single(watch.Next(subjects));
        Assert.Equal("usage limit reset at 3:00 PM; starting fresh would cut what each request sends: docs, api", said.Text);
    }

    // ---- Where alerts go ----------------------------------------------------------------------

    static readonly AgentAlert NeedsA = new(AgentAlertKind.NeedsYou, "pc/t1", "api", "needs you: permission");
    static readonly AgentAlert ResetB = new(AgentAlertKind.LimitReset, "pc/t2", "docs", "usage limit reset at 3:00 PM");

    [Fact]
    public void In_front_a_reset_is_a_notice_in_the_window_and_nothing_goes_to_the_system()
    {
        var (notice, system) = AgentAlertWatch.Route([NeedsA, ResetB], inFront: true, systemOn: true);

        Assert.Equal("docs: usage limit reset at 3:00 PM", notice);
        Assert.Empty(system);
    }

    [Fact]
    public void Out_of_sight_with_notifications_off_only_the_window_hears()
    {
        var (notice, system) = AgentAlertWatch.Route([NeedsA], inFront: false, systemOn: false);

        Assert.Null(notice); // needing you already shows in the window
        Assert.Empty(system);
    }

    [Fact]
    public void While_the_Pasture_shows_needing_you_is_said_in_the_window_too()
    {
        // PR-02: the Pasture shows needing you only as a picture, so the polite notice says it.
        var (notice, system) = AgentAlertWatch.Route([NeedsA, ResetB], inFront: true, systemOn: true, pastureShows: true);

        Assert.Equal("api: needs you: permission · docs: usage limit reset at 3:00 PM", notice);
        Assert.Empty(system);
    }

    [Fact]
    public void Out_of_sight_one_alert_names_its_terminal_and_replaces_its_last()
    {
        var (_, system) = AgentAlertWatch.Route([NeedsA], inFront: false, systemOn: true);

        Assert.Equal(new SystemNote("pc/t1", "api", "needs you: permission", "pc/t1"), Assert.Single(system));
    }

    [Fact]
    public void Several_at_once_are_each_a_notification_of_their_own_that_opens_its_terminal()
    {
        // Design 22d step 5: one notification for all, under one key, let the next look's replace an earlier still unanswered.
        var other = NeedsA with { Key = "pc/t3", Name = "web" };

        var (_, system) = AgentAlertWatch.Route([ResetB, NeedsA, other], inFront: false, systemOn: true);

        Assert.Equal(
        [
            new SystemNote("pc/t2#reset", "docs", "usage limit reset at 3:00 PM", null), // a reset opens none
            new SystemNote("pc/t1", "api", "needs you: permission", "pc/t1"),
            new SystemNote("pc/t3", "web", "needs you: permission", "pc/t3"),
        ], system);
    }

    [Fact]
    public void A_terminals_reset_never_replaces_its_needing_you()
    {
        Assert.NotEqual(AgentAlertWatch.SystemKey(AgentAlertKind.NeedsYou, "pc/t1"), AgentAlertWatch.SystemKey(AgentAlertKind.LimitReset, "pc/t1"));
    }

    [Fact]
    public void A_terminal_seen_no_longer_needing_you_is_answered_and_one_gone_from_view_is_not()
    {
        var watch = new AgentAlertWatch(new MovingClock(Now));
        watch.Next([Subject("a", TerminalDisplayState.NeedsYou), Subject("b", TerminalDisplayState.NeedsYou)]);
        Assert.Empty(watch.Answered); // the first look: nothing was seen changing

        watch.Next([Subject("a", TerminalDisplayState.Working)]); // a answered; b's computer out of reach
        Assert.Equal(["a"], watch.Answered);

        watch.Next([Subject("a", TerminalDisplayState.Working)]);
        Assert.Empty(watch.Answered); // said once
    }

    [Fact]
    public void A_service_that_failed_is_left_alone_for_a_while_then_tried_again()
    {
        var clock = new MovingClock(Now);
        var gate = new RetryGate(clock);
        Assert.True(gate.Open);

        gate.Failed();
        Assert.False(gate.Open);

        clock.Now = Now + RetryGate.Wait - TimeSpan.FromSeconds(1);
        Assert.False(gate.Open);
        clock.Now = Now + RetryGate.Wait;
        Assert.True(gate.Open);
    }

    sealed class Shown : ISystemNotifications
    {
        public int Count { get; private set; }
        public bool OnByDefault => true;
        public bool CanKeepRunning => true;
        public bool Blocked => false;
        public void Show(string key, string title, string body, string? open) => Count++;
        public void Withdraw(string key) { }
        public void KeepRunning(bool on) { }
        public void OpenSystemSettings() { }
    }

    [Fact]
    public void A_phone_back_in_front_sends_no_notification_before_the_window_hears_it_is()
    {
        // 22d #25: the platform sets Hidden at once; the window hears "in front" posted, after the work that
        // waited while the phone held its UI thread. That work's looks must not notify an app on screen.
        var shown = new Shown();
        var desk = new AlertDesk(() => shown, () => true);
        AlertSubject Row(TerminalDisplayState state) => new("c/t1", "t1", state, state.ToString(), null);
        desk.FromWindow([Row(TerminalDisplayState.Working)], inFront: true);
        desk.Hidden = true;
        desk.Hidden = false;

        desk.FromWindow([Row(TerminalDisplayState.NeedsYou)], inFront: false); // queued before the window heard
        Assert.Equal(0, shown.Count);

        // Caught up, then truly behind other windows: notified as before.
        desk.FromWindow([Row(TerminalDisplayState.Working)], inFront: true);
        desk.FromWindow([Row(TerminalDisplayState.NeedsYou)], inFront: false);
        Assert.Equal(1, shown.Count);
    }

    // ---- Settings ----------------------------------------------------------------------------

    sealed class Notifier(bool onByDefault, bool canKeepRunning, bool blocked = false) : ISystemNotifications
    {
        public bool OnByDefault => onByDefault;
        public bool CanKeepRunning => canKeepRunning;
        public bool Blocked => blocked;
        public int Opened { get; private set; }
        public void Show(string key, string title, string body, string? open) { }
        public void Withdraw(string key) { }
        public void KeepRunning(bool on) { }
        public void OpenSystemSettings() => Opened++;
    }

    [Fact]
    public void Notifications_the_phone_blocks_are_said_with_the_way_to_its_settings_only_while_they_are_on_here()
    {
        var blocked = new Notifier(onByDefault: true, canKeepRunning: true, blocked: true);
        var vm = new SettingsViewModel(new AppSettings(), _ => { }, onComputer: false, notifier: blocked);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.True(vm.NotifyBlocked);
        vm.OpenNotificationSettingsCommand.Execute(null);
        Assert.Equal(1, blocked.Opened);

        vm.Notify = false; // off here: nothing to warn about
        Assert.False(vm.NotifyBlocked);
        Assert.Contains(nameof(SettingsViewModel.NotifyBlocked), changed);

        var allowed = new SettingsViewModel(new AppSettings(), _ => { }, onComputer: false, notifier: new Notifier(true, true));
        Assert.False(allowed.NotifyBlocked);
        Assert.False(new SettingsViewModel(new AppSettings(), _ => { }).NotifyBlocked); // no notifications at all
    }

    [Fact]
    public void On_a_phone_notifications_are_on_until_turned_off()
    {
        var phone = new Notifier(onByDefault: true, canKeepRunning: true);
        var vm = new SettingsViewModel(new AppSettings(), _ => { }, onComputer: false, notifier: phone);

        Assert.True(vm.HasNotifications);
        Assert.True(vm.CanKeepRunning);
        Assert.True(vm.Notify);
        Assert.Null(vm.Build()!.Notifications); // the default, stored as no choice

        vm.Notify = false;
        vm.KeepRunning = true;
        var saved = vm.Build()!;
        Assert.Equal((false, true), (saved.Notifications, saved.KeepRunning));
        Assert.False(saved.NotificationsOn(phone.OnByDefault));
    }

    [Fact]
    public void On_a_computer_they_are_off_until_asked_for_and_nothing_keeps_running()
    {
        var desktop = new Notifier(onByDefault: false, canKeepRunning: false);
        var vm = new SettingsViewModel(new AppSettings { KeepRunning = true }, _ => { }, notifier: desktop);

        Assert.False(vm.Notify);
        Assert.False(vm.CanKeepRunning);

        vm.Notify = true;
        vm.KeepRunning = false; // whatever the hidden field holds
        var saved = vm.Build()!;
        Assert.True(saved.Notifications);
        Assert.True(saved.KeepRunning); // not offered here: kept as it was
    }

    [Fact]
    public void Where_there_are_none_the_section_hides_and_the_choice_stays()
    {
        var vm = new SettingsViewModel(new AppSettings { Notifications = false }, _ => { });

        Assert.False(vm.HasNotifications);
        Assert.False(vm.Build()!.Notifications);
    }
}
