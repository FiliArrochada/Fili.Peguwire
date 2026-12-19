using Fili.Peguwire.Common;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>What Settings keeps when the person saves, and the project names this device keeps.</summary>
public sealed class SettingsFlowTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "peguwire-settingsflow-" + Guid.NewGuid().ToString("N"));
    readonly SettingsStore _settings;

    public SettingsFlowTests()
    {
        Directory.CreateDirectory(_dir);
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    SettingsFlow Flow() => new(_settings, () => [], joins: null, links: () => null);

    /// <summary>Every field the settings window shows, each away from its default.</summary>
    static AppSettings EveryField(AppSettings s) => s with
    {
        Language = "por", Theme = "light", Motion = false, SoftwareRendering = true, NoGpuFound = true,
        FontFace = "Cascadia Mono", FontSize = 14, HcPath = "hc-here", CheckForUpdates = false,
        Chords = new Dictionary<string, string> { ["palette"] = "Ctrl+K" }, Sidebar = "tree", LocalBadge = "PC", LocalAccent = 3,
        LocalName = "desk", PastureAtStart = true, PastureSeasons = "winter", PastureShirt = "red", PastureQuiet = true,
        PastureBleat = false, Notifications = true, KeepRunning = true, DetailedLog = true,
    };

    /// <summary>
    /// The settings the window does not write: kept by the rest of the app, or by the window through its own path
    /// (<see cref="SettingsFlow.SavedConnections"/>). Every other property of <see cref="AppSettings"/> is the window's.
    /// </summary>
    static readonly HashSet<string> NotTheWindows =
    [
        nameof(AppSettings.Connections), nameof(AppSettings.AgentStarts), nameof(AppSettings.Session), nameof(AppSettings.LastViewByCore),
        nameof(AppSettings.SidebarWidth), nameof(AppSettings.SidebarHidden), nameof(AppSettings.TipsSeen), nameof(AppSettings.GetStartedDone),
        nameof(AppSettings.GetStartedTerminals), nameof(AppSettings.GetStartedHidden), nameof(AppSettings.UsageReadings),
        nameof(AppSettings.SidebarTreeFolded), nameof(AppSettings.SidebarAgentsFolded), nameof(AppSettings.CompanionBrain),
        nameof(AppSettings.CompanionPaths), nameof(AppSettings.SpeakAlerts), nameof(AppSettings.CompanionLocalOnly),
        nameof(AppSettings.CompanionServer), nameof(AppSettings.CompanionKeyed), nameof(AppSettings.LastComputer), nameof(AppSettings.CoreIds),
        nameof(AppSettings.ProjectNames), nameof(AppSettings.Computers), nameof(AppSettings.ActiveComputer), nameof(AppSettings.AdminDevices),
        nameof(AppSettings.WebDevices), nameof(AppSettings.WebGatewayPort), nameof(AppSettings.RelayAddress), nameof(AppSettings.RelayRoom),
        nameof(AppSettings.RelayDevices), nameof(AppSettings.RdpComputer), nameof(AppSettings.RdpDevices),
    ];

    static IEnumerable<System.Reflection.PropertyInfo> WindowFields() =>
        typeof(AppSettings).GetProperties().Where(p => p.CanWrite && p.Name != "EqualityContract" && !NotTheWindows.Contains(p.Name));

    static string Json(object? value) => System.Text.Json.JsonSerializer.Serialize(value);

    [Fact]
    public void Saving_keeps_every_field_the_window_shows()
    {
        var opened = _settings.Current;
        var saved = EveryField(opened);
        // A new setting is either the window's, and then changed above, or listed in NotTheWindows.
        foreach (var p in WindowFields())
            Assert.True(Json(p.GetValue(saved)) != Json(p.GetValue(opened)), $"{p.Name}: set it in EveryField or list it in NotTheWindows");

        Flow().Save(opened.Connections, saved, log: null);

        foreach (var p in WindowFields())
            Assert.True(Json(p.GetValue(saved)) == Json(p.GetValue(_settings.Current)), $"{p.Name} was not saved");
    }

    [Fact]
    public void Saving_leaves_what_the_window_does_not_show_as_it_is_now()
    {
        var opened = _settings.Current;
        _settings.Update(s => s with { SidebarWidth = 300 }); // the window moved on while Settings was open

        Flow().Save(opened.Connections, EveryField(opened), log: null);

        Assert.Equal(300, _settings.Current.SidebarWidth);
    }

    [Fact]
    public void Only_a_new_font_face_or_size_says_the_panes_attach_again()
    {
        var flow = Flow();
        var now = _settings.Current;

        Assert.False(flow.Save(now.Connections, now with { Theme = "light" }, log: null));
        Assert.True(flow.Save(now.Connections, _settings.Current with { FontSize = 15 }, log: null));
        Assert.True(flow.Save(now.Connections, _settings.Current with { FontFace = "Other Mono" }, log: null));
    }

    [Fact]
    public void A_detailed_log_follows_at_once()
    {
        var log = new RunLog(Path.Combine(_dir, "run.log"), detailed: false);

        Flow().Save(_settings.Current.Connections, _settings.Current with { DetailedLog = true }, log);

        Assert.True(log.Detailed);
    }

    [Fact]
    public void A_project_name_is_kept_and_a_cleared_one_goes()
    {
        var flow = Flow();

        flow.SaveProjectName("core1|p1", "Peguwire");
        flow.SaveProjectName("core1|p2", "Other");
        flow.SaveProjectName("core1|p2", null);

        Assert.Equal(new Dictionary<string, string> { ["core1|p1"] = "Peguwire" }, _settings.Current.ProjectNames);
    }
}
