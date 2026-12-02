using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Terminals;
using HerdrNet;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Alerts while a phone's app is out of sight (design 22 step 4; seen on Android 17: out of sight the
/// UI thread does no work, so only a look on another thread can tell anyone).
/// </summary>
public class HiddenAlertTests
{
    sealed class Phone : ISystemNotifications
    {
        public List<(string Key, string Title, string Body)> Shown { get; } = [];
        public bool OnByDefault => true;
        public bool CanKeepRunning => true;
        public List<string> Withdrawn { get; } = [];
        public void Show(string key, string title, string body, string? open) => Shown.Add((key, title, body));
        public void Withdraw(string key) => Withdrawn.Add(key);
        public void KeepRunning(bool on) { }
    }

    [Fact]
    public void A_terminal_answered_elsewhere_takes_its_notification_back()
    {
        var (desk, phone) = Desk();
        desk.Hidden = true;
        desk.FromHidden([Row("t1", "working")]);
        desk.FromHidden([Row("t1", "blocked")]);
        Assert.Single(phone.Shown);

        desk.FromHidden([Row("t1", "working")]); // answered on the computer

        Assert.Equal([phone.Shown[0].Key], phone.Withdrawn);
    }

    static AlertSubject Row(string address, string status) =>
        AlertDesk.Of(new TerminalItemViewModel(T(address, status: status)) { Owner = null });

    static (AlertDesk Desk, Phone Phone) Desk(bool on = true)
    {
        var phone = new Phone();
        return (new AlertDesk(() => phone, () => on), phone);
    }

    [Fact]
    public void Out_of_sight_an_agent_coming_to_need_the_person_is_one_system_notification()
    {
        var (desk, phone) = Desk();
        desk.Hidden = true;
        desk.FromHidden([Row("t1", "working")]);

        desk.FromHidden([Row("t1", "blocked")]);

        var shown = Assert.Single(phone.Shown);
        Assert.Equal(("/t1", "shell"), (shown.Key, shown.Title));
    }

    [Fact]
    public void Back_in_front_the_hidden_look_says_nothing_and_the_window_looks_again()
    {
        var (desk, phone) = Desk();
        desk.Hidden = true;
        desk.FromHidden([Row("t1", "working")]);
        desk.Hidden = false;

        desk.FromHidden([Row("t1", "blocked")]); // a look already under way when the app came back
        Assert.Empty(phone.Shown);

        Assert.Null(desk.FromWindow([Row("t1", "blocked")], inFront: true));
        Assert.Empty(phone.Shown); // in front: the sidebar says it
    }

    [Fact]
    public void While_hidden_the_window_looks_at_nothing_its_rows_stand_still()
    {
        var (desk, phone) = Desk();
        desk.FromWindow([Row("t1", "working")], inFront: true);
        desk.Hidden = true;

        desk.FromWindow([Row("t1", "blocked")], inFront: false); // rows a sync left behind, read on return
        Assert.Empty(phone.Shown);

        desk.FromHidden([Row("t1", "blocked")]);
        Assert.Single(phone.Shown);
    }

    [Fact]
    public void A_change_is_said_once_whoever_sees_it_first()
    {
        var (desk, phone) = Desk();
        desk.Hidden = true;
        desk.FromHidden([Row("t1", "working")]);
        desk.FromHidden([Row("t1", "blocked")]);
        desk.Hidden = false;

        // Back in front, the window's rows catch up to the same change: it was said already.
        desk.FromWindow([Row("t1", "blocked")], inFront: false);

        Assert.Single(phone.Shown);
    }

    [Fact]
    public void With_notifications_off_nothing_goes_to_the_system()
    {
        var (desk, phone) = Desk(on: false);
        desk.Hidden = true;
        desk.FromHidden([Row("t1", "working")]);

        desk.FromHidden([Row("t1", "blocked")]);

        Assert.Empty(phone.Shown);
    }

    [Fact]
    public void A_computers_terminals_are_seen_as_the_sidebar_names_them_and_ended_ones_left_out()
    {
        var terminals = new Dictionary<string, Terminal>
        {
            ["t1"] = T("t1", status: "blocked"),
            ["t2"] = T("t2", status: "done", state: TerminalStates.Finished),
        };

        var subjects = HiddenAlerts.Subjects(null, terminals, new Dictionary<string, string> { ["t1"] = "api" }).ToList();

        var only = Assert.Single(subjects);
        Assert.Equal(("/t1", "api", TerminalDisplayState.NeedsYou), (only.Key, only.Name, only.State));
    }

    [Theory]
    [InlineData(HerdrConnectionState.Disconnected, 5, true)]   // lost while out of sight, noticed on return
    [InlineData(HerdrConnectionState.Disconnected, 25, false)] // long after coming back: the person's to ask
    [InlineData(HerdrConnectionState.Connected, 5, false)]
    [InlineData(HerdrConnectionState.Disconnected, null, false)] // never went away
    public void A_loss_noticed_just_after_coming_back_is_dialled_again(HerdrConnectionState state, int? secondsAfter, bool retry)
    {
        var now = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        var change = new HerdrConnectionStateChange(state, state == HerdrConnectionState.Disconnected ? new IOException("lost") : null, 1, null);

        Assert.Equal(retry, ResumeReconnect.ShouldRetry(change, secondsAfter is { } s ? now.AddSeconds(-s) : null, now));
    }
}
