using Fili.Peguwire.Pairing;
using HerdrNet;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The document a device writes on arriving (<c>peguwire.dev.&lt;pairing id&gt;</c>, frozen once published, repo rule):
/// its name, and the ids Herdr Core's names (1 to 32 of a-z 0-9 - _ .) can carry after the 13-character prefix.
/// </summary>
public class DeviceArrivalTests
{
    [Theory]
    [InlineData("a", "peguwire.dev.a")]
    [InlineData("k3j9-x_2", "peguwire.dev.k3j9-x_2")]
    [InlineData("abcdefghij012345678", "peguwire.dev.abcdefghij012345678")] // 19: the name is 32, the core's longest
    public void A_pairings_document_is_named_after_it(string id, string expected)
    {
        var name = DeviceArrival.DocumentName(id);

        Assert.Equal(expected, name);
        Assert.True(name!.Length <= 32);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abcdefghij0123456789")] // 20: the name would pass the core's 32
    [InlineData("ABC")]                  // the core's names are lower case
    [InlineData("a.b")]                  // a dot would read as another level of name
    [InlineData("a/b")]
    [InlineData("a b")]
    [InlineData("é")]
    public void An_id_the_cores_names_refuse_has_no_document(string id) =>
        Assert.Null(DeviceArrival.DocumentName(id));

    const string Name = "peguwire.dev.k3j9";

    [Fact]
    public async Task Arriving_writes_when_it_first_came_as_a_number()
    {
        await using var core = new ScriptedCore();
        await using var connection = await core.ConnectAsync();
        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        await DeviceArrival.MarkAsync(connection, Name, new RecordingLogger());

        var (json, version) = Assert.NotNull(core.Document(Name));
        Assert.Equal(1UL, version);
        var at = long.Parse(json, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(at, before, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task Arriving_again_leaves_the_first_arrival_alone()
    {
        await using var core = new ScriptedCore();
        core.Put(Name, "1700000000000");
        await using var connection = await core.ConnectAsync();

        await DeviceArrival.MarkAsync(connection, Name, new RecordingLogger());

        Assert.Equal(("1700000000000", 1UL), core.Document(Name));
        Assert.DoesNotContain("doc.set", core.Calls);
    }

    static async Task<ConnectionSupervisor> SupervisedAsync(ScriptedCore core)
    {
        var supervisor = new ConnectionSupervisor(new HerdrOptions { Carrier = core.Transport, FirstAttempts = 1, MirrorTerminals = false });
        supervisor.Start();
        await WebGatewayTests.WaitAsync(() => supervisor.Current is not null);
        return supervisor;
    }

    [Fact]
    public async Task The_computer_waits_until_the_devices_document_is_there()
    {
        await using var core = new ScriptedCore();
        await using var supervisor = await SupervisedAsync(core);
        var every = CoreDeviceArrivals.Every;
        CoreDeviceArrivals.Every = TimeSpan.FromMilliseconds(20);
        try
        {
            var waiting = new CoreDeviceArrivals(supervisor).WaitAsync("k3j9", TestContext.Current.CancellationToken);
            // Asked twice and still waiting: it keeps asking while the document is not there. Waited for, not timed:
            // under a full run the first ask came later than a fixed 150 ms (seen 2026-12-14).
            bool AskedTwice()
            {
                lock (core.Calls)
                    return core.Calls.Count(c => c == "doc.get") >= 2;
            }
            await WebGatewayTests.WaitAsync(AskedTwice);
            Assert.False(waiting.IsCompleted, "it stopped waiting before the device arrived");

            core.Put(Name, "1700000000000");
            await waiting.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
        finally
        {
            CoreDeviceArrivals.Every = every;
        }
    }

    [Fact]
    public async Task A_device_announcing_itself_is_seen_by_the_computer_waiting_for_it()
    {
        await using var core = new ScriptedCore();
        var every = CoreDeviceArrivals.Every;
        CoreDeviceArrivals.Every = TimeSpan.FromMilliseconds(20);
        try
        {
            // One core for both ends: the device writes on connecting, the computer reads.
            var supervisor = new ConnectionSupervisor(new HerdrOptions { Carrier = core.Transport, FirstAttempts = 1, MirrorTerminals = false });
            await using (supervisor)
            {
                DeviceArrival.Announce(supervisor, () => "k3j9", new RecordingLogger());
                supervisor.Start();
                await WebGatewayTests.WaitAsync(() => supervisor.Current is not null);
                await new CoreDeviceArrivals(supervisor).WaitAsync("k3j9", TestContext.Current.CancellationToken)
                    .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
        }
        finally
        {
            CoreDeviceArrivals.Every = every;
        }
    }

    [Fact]
    public async Task An_id_with_no_document_waits_until_the_dialog_gives_up()
    {
        await using var core = new ScriptedCore();
        await using var supervisor = await SupervisedAsync(core);
        using var giveUp = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new CoreDeviceArrivals(supervisor).WaitAsync("NOT AN ID", giveUp.Token));
        Assert.DoesNotContain("doc.get", core.Calls);
    }

    [Fact]
    public async Task A_core_that_refuses_costs_the_arrival_nothing_but_a_line()
    {
        await using var core = new ScriptedCore { FailGets = "internal" };
        await using var connection = await core.ConnectAsync();
        var logger = new RecordingLogger();

        await DeviceArrival.MarkAsync(connection, Name, logger); // does not throw

        Assert.Null(core.Document(Name));
        Assert.Contains("Could not tell", logger.All, StringComparison.Ordinal);
    }
}
