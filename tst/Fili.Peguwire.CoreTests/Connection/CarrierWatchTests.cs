using Fili.Peguwire.Connection;
using HerdrNet;
using HerdrNet.Transport;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A computer reached through an open Remote Desktop session is dialled again when the session opens,
/// once per opening, while the app would otherwise wait for the person (ADR-0011's exception).
/// </summary>
public sealed class CarrierWatchTests
{
    static CancellationToken Token => TestContext.Current.CancellationToken;

    public CarrierWatchTests() => CarrierWatch.Every = TimeSpan.FromMilliseconds(20);

    /// <summary>Never connects; counts its attempts and says whether it could be reached.</summary>
    sealed class AwayCarrier : IHerdrTransport, Transport.IReachableCarrier
    {
        int _attempts;
        int _looksAway;

        public volatile bool Here;

        public int Attempts => Volatile.Read(ref _attempts);

        /// <summary>How often the watch looked and found it away.</summary>
        public int LooksAway => Volatile.Read(ref _looksAway);

        public bool Reachable
        {
            get
            {
                if (!Here)
                    Interlocked.Increment(ref _looksAway);
                return Here;
            }
        }

        /// <summary>
        /// Comes within reach once the watch has seen it away. The state says the supervisor waits just before
        /// the watch starts, and a computer reachable from the watch's first look is left to the person; so a
        /// test that opened it at once could miss the opening it means to test.
        /// </summary>
        public async Task OpensAfterSeenAwayAsync()
        {
            var before = LooksAway;
            await Eventually.WaitAsync(() => LooksAway > before);
            Here = true;
        }

        public string Description => "away";

        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _attempts);
            throw new HerdrConnectionException("away");
        }
    }

    static async Task<ConnectionSupervisor> StartAsync(AwayCarrier carrier)
    {
        var supervisor = new ConnectionSupervisor(new HerdrOptions
        {
            Carrier = carrier,
            FirstAttempts = 1,
            ReconnectDelays = [TimeSpan.FromMilliseconds(10)],
        });
        CarrierWatch.For(supervisor, carrier);
        supervisor.Start();
        await Eventually.WaitAsync(() => CarrierWatch.WaitsForPerson(supervisor.StateDetails) && carrier.Attempts == 1);
        return supervisor;
    }

    [Fact]
    public async Task A_computer_that_becomes_reachable_is_dialled_once_by_itself()
    {
        var carrier = new AwayCarrier();
        await using var supervisor = await StartAsync(carrier);
        await Task.Delay(100, Token);
        Assert.Equal(1, carrier.Attempts);

        await carrier.OpensAfterSeenAwayAsync();
        await Eventually.WaitAsync(() => carrier.Attempts == 2);

        // Still there and still failing: it waits for the person, it does not loop.
        await Task.Delay(300, Token);
        Assert.Equal(2, carrier.Attempts);
    }

    [Fact]
    public async Task A_computer_reachable_all_along_is_left_to_the_person()
    {
        var carrier = new AwayCarrier { Here = true };
        await using var supervisor = await StartAsync(carrier);

        await Task.Delay(300, Token);

        Assert.Equal(1, carrier.Attempts);
    }

    [Fact]
    public async Task Each_new_opening_dials_once_more()
    {
        var carrier = new AwayCarrier();
        await using var supervisor = await StartAsync(carrier);
        await carrier.OpensAfterSeenAwayAsync();
        await Eventually.WaitAsync(() => carrier.Attempts == 2);
        await Eventually.WaitAsync(() => CarrierWatch.WaitsForPerson(supervisor.StateDetails));

        carrier.Here = false;
        await carrier.OpensAfterSeenAwayAsync();

        await Eventually.WaitAsync(() => carrier.Attempts == 3);
        // Once per opening: open and failing, it waits for the person, it does not dial again.
        await Task.Delay(300, Token);
        Assert.Equal(3, carrier.Attempts);
    }

    [Fact]
    public async Task A_joined_computers_carrier_is_watched_as_made_at_its_first_dial_not_as_its_stand_in()
    {
        // The stand-in answers before the first dial (DeferredCarrier); after it, only the real one knows.
        var real = new AwayCarrier();
        var deferred = new Transport.DeferredCarrier(new AwayCarrier(), () => real, () => new Transport.NoCarrier("x"));
        var supervisor = new ConnectionSupervisor(new HerdrOptions
        {
            Carrier = deferred,
            FirstAttempts = 1,
            ReconnectDelays = [TimeSpan.FromMilliseconds(10)],
        });
        await using var _ = supervisor;
        Assert.NotNull(CarrierWatch.For(supervisor, deferred));
        supervisor.Start();
        await Eventually.WaitAsync(() => CarrierWatch.WaitsForPerson(supervisor.StateDetails) && real.Attempts == 1);

        real.Here = true;
        await Eventually.WaitAsync(() => real.Attempts == 2);
    }

    [Fact]
    public void A_carrier_that_cannot_be_watched_gets_no_watch()
    {
        var carrier = new Transport.NoCarrier("x");
        var supervisor = new ConnectionSupervisor(new HerdrOptions { Carrier = carrier });

        Assert.Null(CarrierWatch.For(supervisor, carrier));
    }

    [Theory]
    [InlineData(HerdrConnectionState.Disconnected, false, false, true)]
    [InlineData(HerdrConnectionState.Connecting, true, false, true)]
    [InlineData(HerdrConnectionState.Connecting, true, true, false)]
    [InlineData(HerdrConnectionState.Connecting, false, false, false)]
    [InlineData(HerdrConnectionState.Connected, false, false, false)]
    [InlineData(HerdrConnectionState.Stopped, false, false, false)]
    public void It_watches_only_while_the_supervisor_waits_for_the_person(HerdrConnectionState state, bool failed, bool attemptComing, bool watches) =>
        Assert.Equal(watches, CarrierWatch.WaitsForPerson(new HerdrConnectionStateChange(state, failed ? new IOException("x") : null, 1,
            attemptComing ? TimeSpan.FromSeconds(1) : null)));
}
