using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using HerdrNet;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// This computer's core started elevated turns the window away (ADR-0022): the banner says so and its
/// one button asks to restart it here, which only the view's confirmation goes on to do.
/// </summary>
public sealed class CoreLockoutTests
{
    sealed class FakeLockout(bool lockedOut) : ICoreLockout
    {
        public bool LockedOut { get; set; } = lockedOut;
        public List<string?> Restarted { get; } = [];
        public Exception? Fails { get; set; }

        public bool IsLockedOut(string? session) => LockedOut;

        public Task RestartHereAsync(string? session)
        {
            Restarted.Add(session);
            return Fails is { } e ? Task.FromException(e) : Task.CompletedTask;
        }
    }

    static ConnectionViewModel Create(FakeLockout lockout, ConnectionProfile? profile = null, string? session = "work")
    {
        var options = new HerdrOptions { Session = session, Command = profile?.Arguments };
        var dir = Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("n"));
        return new ConnectionViewModel(new ConnectionSupervisor(options), Options.Create(options), new SettingsStore(Path.Combine(dir, "settings.json")),
            new InlineDispatcher(), new ActiveConnection(profile), lockout: lockout);
    }

    static HerdrConnectionStateChange Refused(HerdrConnectionState state = HerdrConnectionState.Connecting) =>
        new(state, new UnauthorizedAccessException("Access to the path is denied."), 1, TimeSpan.FromSeconds(2));

    [Fact]
    public void A_locked_out_core_offers_to_restart_it_here_with_no_countdown()
    {
        var vm = Create(new FakeLockout(true));

        vm.Show(Refused());

        Assert.True(vm.IsLockedOut);
        Assert.Equal("Restart Herdr Core here", vm.ActionText);
        Assert.Equal("Herdr Core runs as administrator", vm.Footer);
        Assert.Contains("started as administrator", vm.Banner);
        Assert.DoesNotContain("again in", vm.Banner);
    }

    [Fact]
    public void Its_button_asks_the_view_and_restarts_nothing_itself()
    {
        var lockout = new FakeLockout(true);
        var vm = Create(lockout);
        var asked = 0;
        vm.RestartHereRequested += () => asked++;
        vm.Show(Refused());

        vm.RetryCommand.Execute(null);

        Assert.Equal(1, asked);
        Assert.Empty(lockout.Restarted);
    }

    [Fact]
    public async Task Once_confirmed_it_restarts_that_session_and_says_why_not_when_refused()
    {
        var lockout = new FakeLockout(true);
        var vm = Create(lockout);

        Assert.Null(await vm.RestartHereAsync());
        lockout.Fails = new InvalidOperationException("Windows' permission was refused.");
        Assert.Equal("Windows' permission was refused.", await vm.RestartHereAsync());
        Assert.Equal(["work", "work"], lockout.Restarted);
    }

    [Fact]
    public void A_core_that_lets_the_window_in_keeps_the_usual_banner()
    {
        var vm = Create(new FakeLockout(false));
        vm.Show(Refused());
        Assert.False(vm.IsLockedOut);
        Assert.Equal("Retry", vm.ActionText);
    }

    [Fact]
    public void Another_computer_is_never_this_computer_s_locked_core()
    {
        var vm = Create(new FakeLockout(true), new ConnectionProfile("vm", "ssh vm hc connect"));
        vm.Show(Refused());
        Assert.False(vm.IsLockedOut);
    }

    [Fact]
    public void Connected_is_never_locked_out_and_a_new_look_clears_it()
    {
        var lockout = new FakeLockout(true);
        var vm = Create(lockout);
        vm.Show(Refused());
        Assert.True(vm.IsLockedOut);

        lockout.LockedOut = false;
        vm.Show(Refused(HerdrConnectionState.Reconnecting));
        Assert.False(vm.IsLockedOut);
    }
}
