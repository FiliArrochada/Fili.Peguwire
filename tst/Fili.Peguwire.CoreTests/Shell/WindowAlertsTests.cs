using Fili.Peguwire.Common;
using Fili.Peguwire.Sessions;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Microsoft.Extensions.Logging.Abstractions;
using static Fili.Peguwire.UnitTests.AgentReportTests;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

/// <summary>What the window says about the agents, and what the advice log keeps (docs/design/22, 27, 28).</summary>
public sealed class WindowAlertsTests : IDisposable
{
    readonly TempFolder _dir = new("peguwire-alerts-");
    readonly SettingsStore _settings;
    readonly List<string> _notices = [];
    readonly List<NoticeAction?> _offered = [];
    readonly List<string> _shown = [];
    readonly RecordingNotifications _phone = new(canKeepRunning: false);
    TerminalItemViewModel? _focused;
    string? _coreId; // none: nothing is logged (only a terminal on a known core is)

    public WindowAlertsTests()
    {
        _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));
    }

    public void Dispose() => _dir.Dispose();

    WindowAlerts Alerts() => new(_settings, NullLogger.Instance, new InlineDispatcher(), (notice, action) => { _notices.Add(notice); _offered.Add(action); },
        () => false, () => _focused, _ => _coreId,
        (first, second) => _shown.Add($"both {first.Address} {second.Address}"),
        item => { _shown.Add($"open {item.Address}"); return Task.CompletedTask; }) { Notifications = _phone };

    static TerminalItemViewModel Row(string status, int? sameFails = null, string address = "t1", string name = "api", string? tree = null)
    {
        var row = new TerminalItemViewModel(T(address, status: status) with { Name = name });
        row.Update(WithReport(row.Terminal, $$"""{"v":1,"agent":"claude"{{(sameFails is { } n ? $",\"sameFails\":{n}" : "")}}{{(tree is null ? "" : $",\"tree\":\"{tree}\"")}}}"""));
        return row;
    }

    [Fact]
    public async Task A_stuck_notice_offers_show_which_opens_that_terminal()
    {
        var alerts = Alerts();
        alerts.Check([Row("working")], showsPasture: false);

        alerts.Check([Row("working", sameFails: 4)], showsPasture: false);

        var action = Assert.Single(_offered.OfType<NoticeAction>());
        Assert.Equal(Fili.Peguwire.Localization.Texts.Tr.Ask_Show, action.Label);
        Assert.Empty(_shown); // offered, not done
        await action.Run();
        Assert.Equal(["open t1"], _shown);
    }

    [Fact]
    public async Task Two_agents_in_one_tree_offer_show_both_and_three_offer_nothing_to_pick()
    {
        const string Tree = "aaaa000011112222";
        var alerts = Alerts();
        TerminalItemViewModel[] Rows(string status, int count) =>
            new[] { ("t1", "api"), ("t2", "api 2"), ("t3", "api 3") }.Take(count).Select(r => Row(status, address: r.Item1, name: r.Item2, tree: Tree)).ToArray();
        alerts.Check(Rows("idle", 2), showsPasture: false);

        alerts.Check(Rows("working", 2), showsPasture: false);

        var action = Assert.Single(_offered.OfType<NoticeAction>());
        Assert.Equal(Fili.Peguwire.Localization.Texts.Tr.Notice_ShowBoth, action.Label);
        await action.Run();
        Assert.Equal(["both t1 t2"], _shown);

        // Three at once: said, with no pair to show.
        _offered.Clear();
        var three = Alerts();
        three.Check(Rows("idle", 3), showsPasture: false);
        three.Check(Rows("working", 3), showsPasture: false);
        Assert.Contains(_notices, n => n.Contains("api 3", StringComparison.Ordinal));
        Assert.Empty(_offered.OfType<NoticeAction>());
    }

    [Fact]
    public void An_agent_coming_to_need_you_is_a_system_notification_only_while_the_window_is_behind()
    {
        foreach (var inFront in new[] { false, true })
        {
            _phone.Shown.Clear();
            var alerts = Alerts();
            alerts.InFront = inFront;
            alerts.Check([Row("working")], showsPasture: false);

            alerts.Check([Row("blocked")], showsPasture: false);

            Assert.Equal(inFront ? 0 : 1, _phone.Shown.Count);
        }
    }

    [Fact]
    public void An_agent_that_came_to_look_stuck_is_said_once_in_the_window_never_the_system()
    {
        var alerts = Alerts();
        alerts.InFront = false;
        alerts.Check([Row("working")], showsPasture: false);

        alerts.Check([Row("working", sameFails: 4)], showsPasture: false);
        alerts.Check([Row("working", sameFails: 5)], showsPasture: false);

        Assert.Single(_notices, n => n.Contains("api", StringComparison.Ordinal) && n.Contains("stuck", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(_phone.Shown);
    }

    [Fact]
    public async Task Opening_a_terminal_while_it_shows_advice_is_logged_as_acted_on()
    {
        _coreId = "core1";
        var alerts = Alerts();
        alerts.Check([Row("working")], showsPasture: false); // advice is logged only when seen starting
        var row = Row("working", sameFails: 4);
        alerts.Check([row], showsPasture: false); // the advice shows; nothing is focused
        // Written off the caller's path; in use the person opens it later, so the shown entry is on disk first.
        await LoggedAsync(_ => true);

        _focused = row;
        alerts.NoteOpened();

        var entry = (await LoggedAsync(e => e.Acted is not null)).Entry;
        Assert.Equal((AdviceKinds.Stuck, AdviceEvents.Opened), (entry.Advice, entry.Acted));
    }

    async Task<(string CoreId, AdviceEntry Entry)> LoggedAsync(Func<AdviceEntry, bool> wanted)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        IReadOnlyList<(string CoreId, AdviceEntry Entry)> read;
        while (!(read = AdviceLog.ReadAll(_settings.Folder, ["core1"])).Any(e => wanted(e.Entry)) && DateTime.UtcNow < deadline)
            await Task.Delay(20);
        return Assert.Single(read, e => wanted(e.Entry));
    }
}
