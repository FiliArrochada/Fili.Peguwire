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
    readonly string _dir = Path.Combine(Path.GetTempPath(), "peguwire-alerts-" + Guid.NewGuid().ToString("N"));
    readonly SettingsStore _settings;
    readonly List<string> _notices = [];
    readonly Phone _phone = new();
    TerminalItemViewModel? _focused;
    string? _coreId; // none: nothing is logged (only a terminal on a known core is)

    public WindowAlertsTests()
    {
        Directory.CreateDirectory(_dir);
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    sealed class Phone : ISystemNotifications
    {
        public List<string> Shown { get; } = [];
        public bool OnByDefault => true;
        public bool CanKeepRunning => false;
        public void Show(string key, string title, string body, string? open) => Shown.Add(title);
        public void Withdraw(string key) { }
        public void KeepRunning(bool on) { }
    }

    WindowAlerts Alerts() => new(_settings, NullLogger.Instance, new InlineDispatcher(), _notices.Add, () => false,
        () => _focused, _ => _coreId) { Notifications = _phone };

    static TerminalItemViewModel Row(string status, int? sameFails = null)
    {
        var row = new TerminalItemViewModel(T("t1", status: status) with { Name = "api" });
        row.Update(WithReport(row.Terminal, $$"""{"v":1,"agent":"claude"{{(sameFails is { } n ? $",\"sameFails\":{n}" : "")}}}"""));
        return row;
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
