using Fili.Peguwire.Pairing;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport.Ssh;
using HerdrNet;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

/// <summary>A phone keeps every computer it paired with and uses one at a time.</summary>
public sealed class ComputerPairingTests : IAsyncDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-computers-").FullName;
    readonly MemorySecrets _secrets = new();
    readonly HerdrOptions _options = new() { ReconnectDelays = [TimeSpan.FromHours(1)] };
    readonly ConnectionSupervisor _supervisor;

    public ComputerPairingTests() => _supervisor = new ConnectionSupervisor(_options);

    SettingsStore Store() => new(Path.Combine(_dir, "settings.json"));

    ComputerPairing Pairing(SettingsStore store) =>
        new(store, _secrets, Options.Create(_options), _supervisor, [new SshTransport()], NullLogger<ComputerPairing>.Instance);

    // Port 1 on loopback: nothing answers, so the background attempts fail fast and touch nothing.
    static string Link(string id, string name, string user = "me") =>
        new PairingCode(name, "127.0.0.1", 1, user, "ssh-ed25519 AAAAhost", Key(id), id).ToLink();

    static string Key(string id) => $"-----BEGIN OPENSSH PRIVATE KEY-----\n{id}\n-----END OPENSSH PRIVATE KEY-----";

    [Fact]
    public void Pairing_adds_each_computer_and_uses_the_newest()
    {
        var pairing = Pairing(Store());

        Assert.Null(pairing.Pair(Link("a1", "desk")));
        Assert.Null(pairing.Pair(Link("b2", "laptop", user: "other")));

        Assert.Equal(["a1", "b2"], pairing.Machines.Select(m => m.Id));
        Assert.Equal("b2", pairing.Machine?.Id);
        Assert.Equal((Key("a1"), Key("b2")), (_secrets.Load("a1"), _secrets.Load("b2")));
    }

    [Fact]
    public void The_same_computer_and_account_paired_again_replaces_its_old_key()
    {
        var pairing = Pairing(Store());
        pairing.Pair(Link("a1", "desk"));
        pairing.Pair(Link("a2", "desk"));

        Assert.Equal(["a2"], pairing.Machines.Select(m => m.Id));
        Assert.Null(_secrets.Load("a1"));
    }

    [Fact]
    public void Switching_uses_the_other_computer_and_survives_a_restart()
    {
        var store = Store();
        var pairing = Pairing(store);
        pairing.Pair(Link("a1", "desk"));
        pairing.Pair(Link("b2", "laptop", user: "other"));
        var changed = 0;
        pairing.Changed += () => changed++;

        pairing.Switch("a1");

        Assert.Equal(("a1", 1), (pairing.Machine?.Id, changed));
        Assert.Equal("a1", Pairing(Store()).Machine?.Id);
    }

    [Fact]
    public void Forgetting_the_computer_in_use_falls_back_to_another_then_to_none()
    {
        var pairing = Pairing(Store());
        pairing.Pair(Link("a1", "desk"));
        pairing.Pair(Link("b2", "laptop", user: "other"));

        pairing.Forget("b2");
        Assert.Equal(("a1", 1), (pairing.Machine?.Id, pairing.Machines.Count));
        Assert.Null(_secrets.Load("b2"));

        pairing.Forget("a1");
        Assert.Null(pairing.Machine);
        Assert.Empty(pairing.Machines);
    }

    [Fact]
    public void A_single_computer_from_an_older_build_becomes_the_list()
    {
        var store = Store();
        var old = new PairingCode("desk", "127.0.0.1", 1, "me", "ssh-ed25519 AAAAhost", Key("a1"), "a1").ToMachine();
        store.Update(s => s with { Paired = old });
        _secrets.Save("a1", Key("a1"));

        var pairing = Pairing(store);

        Assert.Equal(("a1", "a1"), (pairing.Machines.Single().Id, pairing.Machine?.Id));
        Assert.Null(Store().Current.Paired);
    }

    sealed class MemorySecrets : ISecretStore
    {
        readonly Dictionary<string, string> _items = [];
        public void Save(string id, string secret) => _items[id] = secret;
        public string? Load(string id) => _items.GetValueOrDefault(id);
        public void Delete(string id) => _items.Remove(id);
    }

    public async ValueTask DisposeAsync()
    {
        await _supervisor.DisposeAsync();
        Directory.Delete(_dir, recursive: true);
    }
}
