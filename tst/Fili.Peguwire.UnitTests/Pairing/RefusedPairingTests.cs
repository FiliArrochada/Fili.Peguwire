using Fili.Peguwire.Connection;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Settings;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

/// <summary>A paired computer that turns this device away: no countdown, no dialling until the person asks.</summary>
public sealed class RefusedPairingTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("N"));
    readonly HerdrOptions _options = new();
    readonly ConnectionViewModel _vm;

    public RefusedPairingTests()
    {
        Directory.CreateDirectory(_dir);
        _vm = new ConnectionViewModel(new ConnectionSupervisor(_options), Options.Create(_options),
            new SettingsStore(Path.Combine(_dir, "settings.json")), new InlineDispatcher());
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData(HerdrConnectionState.Connecting)]
    [InlineData(HerdrConnectionState.Reconnecting)]
    public void A_refusal_says_so_with_no_countdown_and_the_footer_says_not_paired(HerdrConnectionState state)
    {
        _vm.Show(new HerdrConnectionStateChange(state,
            new PairingRefusedException("box no longer accepts this device's key: it was unpaired there. Pair again."), 3, TimeSpan.FromSeconds(5)));

        Assert.Equal("Cannot reach Herdr Core: box no longer accepts this device's key: it was unpaired there. Pair again.", _vm.Banner);
        Assert.Equal("Not paired", _vm.Footer);
    }

    [Fact]
    public void Another_failure_keeps_its_countdown_after_a_single_stop()
    {
        _vm.Show(new HerdrConnectionStateChange(HerdrConnectionState.Connecting,
            new HerdrConnectionException("No herdr-core is listening at ssh me@box."), 1, TimeSpan.FromSeconds(5)));

        Assert.Equal("Cannot reach Herdr Core: No herdr-core is listening at ssh me@box, next try in 5 s", _vm.Banner);
    }

    [Fact]
    public void A_computer_not_reached_says_why_what_to_check_and_when_it_tries_again()
    {
        var silent = Transport.Unreachable.Explain(new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.TimedOut),
            "box", "198.51.100.63", 22, Localization.Texts.Tr.Pair_RefusedSsh)!;

        _vm.Show(new HerdrConnectionStateChange(HerdrConnectionState.Connecting, silent, 1, TimeSpan.FromSeconds(5)));

        Assert.Equal("box did not answer at 198.51.100.63. Is this device on a network that reaches the computer? "
            + "Is the computer on and awake? Next try in 5 s.", _vm.Banner);
    }

    [Fact]
    public void Try_again_lets_a_refusing_carrier_dial_again()
    {
        var carrier = new RefusingCarrier();
        _options.Carrier = carrier;

        _vm.RetryCommand.Execute(null);

        Assert.True(carrier.Allowed);
    }

    [Fact]
    public void The_computer_in_use_says_in_use_only_while_connected()
    {
        var live = new ComputerItemViewModel("a", "box", "me@box", IsActive: true, Connected: true);
        var down = live with { Connected = false };

        Assert.True(live.IsLive);
        Assert.False(live.IsDown);
        Assert.Equal("in use", live.InUseText);
        Assert.False(down.IsLive);
        Assert.True(down.IsDown);
        Assert.Equal("not connected", down.InUseText);
        Assert.Equal("box, me@box, not connected", down.AccessibleName);
    }

    [Theory]
    [InlineData(false, "This phone is not paired", "scan its code with this phone's camera", Material.Icons.MaterialIconKind.QrcodeScan)]
    [InlineData(true, "This browser is not paired", "paste it here in Get access", Material.Icons.MaterialIconKind.ContentPaste)]
    public void A_device_with_no_computer_says_how_it_takes_a_code(bool browser, string starts, string ends, Material.Icons.MaterialIconKind icon)
    {
        var vm = new ConnectionViewModel(new ConnectionSupervisor(_options), Options.Create(_options),
            new SettingsStore(Path.Combine(_dir, "settings.json")), new InlineDispatcher(), pairing: new NoComputer(), browser: browser);

        Assert.StartsWith(starts, vm.Banner);
        Assert.EndsWith(ends + ".", vm.Banner);
        Assert.Equal("Not paired", vm.Footer);
        Assert.Equal(icon, vm.ActionIcon);
    }

    sealed class NoComputer : IComputerPairing
    {
        public PairedMachine? Machine => null;
        public IReadOnlyList<PairedMachine> Machines => [];
        public string? Pair(string link) => null;
        public Task<PairingCheckResult> CheckAsync(string link, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PairingCheckResult(true, null, null, null, ""));
        public void Switch(string id) { }
        public void Forget(string id) { }
        public event Action? Changed { add { } remove { } }
    }

    sealed class RefusingCarrier : IHerdrTransport, IRefusingCarrier
    {
        public bool Allowed { get; private set; }
        public string Description => "test";
        public void AllowAgain() => Allowed = true;
        public bool Refusing => !Allowed;
        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) => throw new PairingRefusedException("refused");
    }
}
