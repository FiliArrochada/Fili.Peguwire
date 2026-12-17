using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Updates;
using HerdrNet;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

public sealed class UpdatesViewModelTests : IDisposable
{
    sealed class FakeClient : IUpdateClient
    {
        public string? Unavailable { get; set; }
        public string? CurrentVersion => "0.1.0";
        public string? Newer { get; set; }
        public string? Notes { get; set; }
        public Exception? Fails { get; set; }
        public int Checks, Downloads, Applies;
        public bool? Restarted;

        public Task<string?> CheckAsync(CancellationToken cancellationToken)
        {
            Checks++;
            return Fails is { } e ? Task.FromException<string?>(e) : Task.FromResult(Newer);
        }

        public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken)
        {
            Downloads++;
            progress(50);
            return Task.CompletedTask;
        }

        public void ApplyAfterExit(bool restart) => (Applies, Restarted) = (Applies + 1, restart);

        public List<string> Users { get; } = [];

        public IReadOnlyList<string> FolderUsers() => Users;

        public UpdateApply Apply { get; set; } = UpdateApply.Restart;
        public int AppliedNow;
        public Func<Task<string?>> Now { get; set; } = () => Task.FromResult<string?>(null);

        public Task<string?> ApplyNowAsync(CancellationToken cancellationToken)
        {
            AppliedNow++;
            return Now();
        }
    }

    readonly string _dir = Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("N"));
    readonly InlineDispatcher _ui = new();
    readonly FakeClient _client = new();

    SettingsStore Settings() => new(Path.Combine(_dir, "settings.json"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void The_first_check_waits_after_start_then_one_comes_every_hour()
    {
        new UpdatesViewModel(_client, Settings(), _ui).Start();
        Assert.Equal(UpdatesViewModel.FirstCheckDelay, Assert.Single(_ui.Due).Delay);
        Assert.Equal(0, _client.Checks);

        for (var hour = 1; hour <= 3; hour++)
        {
            _ui.FireDue();
            Assert.Equal(hour, _client.Checks);
            Assert.Equal(TimeSpan.FromHours(1), Assert.Single(_ui.Due).Delay);
        }

        _client.Fails = new HttpRequestException("offline"); // a failed check is not the last one
        _ui.FireDue();
        Assert.Equal(4, _client.Checks);
        Assert.Single(_ui.Due);
    }

    [Fact]
    public void Turning_checks_off_or_on_takes_effect_at_the_next_one()
    {
        var settings = Settings();
        settings.Update(s => s with { CheckForUpdates = false });
        new UpdatesViewModel(_client, settings, _ui).Start();

        _ui.FireDue();
        _ui.FireDue();
        Assert.Equal(0, _client.Checks);

        settings.Update(s => s with { CheckForUpdates = true });
        _ui.FireDue();
        Assert.Equal(1, _client.Checks);
    }

    [Fact]
    public void Once_an_update_is_ready_the_hourly_checks_stop()
    {
        _client.Newer = "0.2.0";
        var vm = new UpdatesViewModel(_client, Settings(), _ui);
        vm.Start();

        _ui.FireDue();

        Assert.True(vm.IsReady);
        Assert.Equal(1, _client.Checks);
        Assert.Empty(_ui.Due);
    }

    [Fact]
    public void A_build_that_cannot_update_schedules_nothing_and_says_why_when_asked()
    {
        _client.Unavailable = "Not an installed copy (a development build).";
        var vm = new UpdatesViewModel(_client, Settings(), _ui);

        vm.Start();
        Assert.Empty(_ui.Due);

        vm.CheckNowCommand.Execute(null);
        Assert.Contains("development build", vm.Message);
    }

    [Fact]
    public async Task A_newer_version_downloads_then_restart_waits_for_the_person()
    {
        _client.Newer = "0.2.0";
        var vm = new UpdatesViewModel(_client, Settings(), _ui);
        var restarts = 0;
        vm.RestartRequested += () => restarts++;

        await vm.CheckAsync(manual: false);

        Assert.True(vm.IsReady);
        Assert.Equal("Version 0.2.0 is ready.", vm.Message);
        Assert.Equal((1, 0, 0), (_client.Downloads, _client.Applies, restarts)); // nothing restarts on its own

        vm.RestartCommand.Execute(null);
        Assert.Equal((1, 1, true), (_client.Applies, restarts, _client.Restarted));

        vm.Closing(); // the restart's own close applies nothing twice
        Assert.Equal(1, _client.Applies);
    }

    [Fact]
    public async Task A_ready_update_offers_its_notes_and_one_without_offers_none()
    {
        var vm = new UpdatesViewModel(_client, Settings(), _ui);
        (string Version, string Notes)? shown = null;
        vm.NotesRequested += (version, notes) => shown = (version, notes);
        _client.Notes = "# 0.2.0\n\n- **Faster.** It starts sooner.";
        Assert.False(vm.HasNotes); // nothing found yet
        vm.ShowNotesCommand.Execute(null);
        Assert.Null(shown);

        _client.Newer = "0.2.0";
        await vm.CheckAsync(manual: false);
        Assert.True(vm.HasNotes);
        vm.ShowNotesCommand.Execute(null);
        Assert.Equal(("0.2.0", _client.Notes), shown);

        _client.Notes = null;
        var bare = new UpdatesViewModel(_client, Settings(), _ui);
        await bare.CheckAsync(manual: false);
        Assert.True(bare.IsReady);
        Assert.False(bare.HasNotes); // no button for notes the feed does not carry
    }

    [Fact]
    public async Task A_ready_update_nobody_restarted_for_applies_quietly_on_close()
    {
        var vm = new UpdatesViewModel(_client, Settings(), _ui);
        vm.Closing();
        Assert.Equal(0, _client.Applies); // nothing downloaded

        _client.Newer = "0.2.0";
        await vm.CheckAsync(manual: false);
        vm.Closing();
        Assert.Equal((1, false), (_client.Applies, _client.Restarted));
    }

    [Fact]
    public async Task A_process_working_in_the_install_folder_holds_the_update_back_and_is_named()
    {
        _client.Newer = "0.2.0";
        var vm = new UpdatesViewModel(_client, Settings(), _ui);
        var restarts = 0;
        vm.RestartRequested += () => restarts++;
        await vm.CheckAsync(manual: false);
        _client.Users.Add("hc.exe (4242)");

        vm.RestartCommand.Execute(null);
        Assert.Equal((0, 0), (_client.Applies, restarts)); // applying would fail half-way: Access denied on the rename
        Assert.Contains("hc.exe (4242)", vm.Message);
        Assert.True(vm.IsReady); // still offered

        vm.Closing(); // nor quietly, where nobody would see it fail
        Assert.Equal(0, _client.Applies);

        _client.Users.Clear(); // the person closed it: the same button now applies
        vm.RestartCommand.Execute(null);
        Assert.Equal((1, 1), (_client.Applies, restarts));
    }

    [Fact]
    public async Task An_automatic_check_is_quiet_unless_there_is_news()
    {
        var vm = new UpdatesViewModel(_client, Settings(), _ui);
        await vm.CheckAsync(manual: false);
        Assert.False(vm.HasMessage);

        _client.Fails = new HttpRequestException("offline");
        await vm.CheckAsync(manual: false);
        Assert.False(vm.HasMessage);

        await vm.CheckAsync(manual: true);
        Assert.Contains("offline", vm.Message);

        _client.Fails = null;
        await vm.CheckAsync(manual: true);
        Assert.Equal("Version 0.1.0 is the latest.", vm.Message);
    }

    [Theory]
    [InlineData(UpdateApply.Restart, Material.Icons.MaterialIconKind.Restart)]
    [InlineData(UpdateApply.Install, Material.Icons.MaterialIconKind.Download)]
    [InlineData(UpdateApply.Reload, Material.Icons.MaterialIconKind.Refresh)]
    [InlineData(UpdateApply.Store, Material.Icons.MaterialIconKind.StorefrontOutline)]
    public void The_apply_icon_shows_how_this_head_applies_an_update(UpdateApply apply, Material.Icons.MaterialIconKind icon)
    {
        _client.Apply = apply;
        Assert.Equal(icon, new UpdatesViewModel(_client, Settings(), _ui).ApplyIcon);
    }

    [Fact]
    public async Task A_phone_downloads_then_installs_only_when_asked_and_never_on_close()
    {
        _client.Apply = UpdateApply.Install;
        _client.Newer = "0.2.0";
        var vm = new UpdatesViewModel(_client, Settings(), _ui);
        var restarts = 0;
        vm.RestartRequested += () => restarts++;
        Assert.Equal("Install update", vm.ApplyLabel);

        await vm.CheckAsync(manual: false);
        Assert.Equal((true, 1, 0), (vm.IsReady, _client.Downloads, _client.AppliedNow));
        Assert.Equal("Version 0.2.0 is ready.", vm.Message);

        vm.Closing(); // no updater runs after a phone app closes
        Assert.Equal((0, 0), (_client.Applies, _client.AppliedNow));

        _client.Now = () => Task.FromResult<string?>("Allow Peguwire to install apps");
        await vm.RestartCommand.ExecuteAsync(null);
        Assert.Equal((1, 0, 0), (_client.AppliedNow, _client.Applies, restarts)); // the window stays: Android replaces the app
        Assert.Equal("Allow Peguwire to install apps", vm.Message);
        Assert.True(vm.IsReady); // the same button tries again

        _client.Now = () => Task.FromException<string?>(new IOException("disk full"));
        await vm.RestartCommand.ExecuteAsync(null);
        Assert.Equal(2, _client.AppliedNow);
        Assert.Equal("Could not update: disk full", vm.Message);
    }

    [Fact]
    public async Task A_page_offers_a_reload_with_nothing_to_download()
    {
        _client.Apply = UpdateApply.Reload;
        _client.Newer = "0.2.0";
        var vm = new UpdatesViewModel(_client, Settings(), _ui);
        Assert.Equal("Reload to update", vm.ApplyLabel);

        await vm.CheckAsync(manual: false);
        Assert.Equal((true, 0), (vm.IsReady, _client.Downloads));

        await vm.RestartCommand.ExecuteAsync(null);
        Assert.Equal((1, 0), (_client.AppliedNow, _client.Applies));
    }

    [Fact]
    public async Task A_store_platform_says_where_the_update_is_and_opens_the_store()
    {
        _client.Apply = UpdateApply.Store;
        _client.Newer = "0.2.0";
        var vm = new UpdatesViewModel(_client, Settings(), _ui);
        Assert.Equal("Open the store", vm.ApplyLabel);

        await vm.CheckAsync(manual: true);
        Assert.Equal(0, _client.Downloads);
        Assert.Equal("Version 0.2.0 is in the store.", vm.Message);

        await vm.RestartCommand.ExecuteAsync(null);
        Assert.Equal(1, _client.AppliedNow);
    }
}

public sealed class ChooseHcTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("N"));
    readonly HerdrOptions _options = new();
    readonly SettingsStore _settings;
    readonly ConnectionViewModel _vm;

    public ChooseHcTests()
    {
        Directory.CreateDirectory(_dir);
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        _vm = new ConnectionViewModel(new ConnectionSupervisor(_options), Options.Create(_options), _settings, new InlineDispatcher());
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void A_missing_file_or_another_program_is_refused_and_nothing_changes()
    {
        Assert.Equal("No file there.", _vm.UseHc(Path.Combine(_dir, "hc.exe")));

        var other = Path.Combine(_dir, "notepad.exe");
        File.WriteAllText(other, "");
        Assert.Contains("not hc", _vm.UseHc(other));

        Assert.Null(_options.HcPath);
        Assert.Null(_settings.Current.HcPath);
    }
}
