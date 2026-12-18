using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;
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
        new(store, _secrets, Options.Create(_options), _supervisor, [new SshTransport()], NullLogger<ComputerPairing>.Instance, new InlineDispatcher());

    // Port 1 on loopback: nothing answers, so the background attempts fail fast and touch nothing.
    static string Link(string id, string name, string user = "me") =>
        new SshCode(name, "127.0.0.1", 1, user, "ssh-ed25519 AAAAhost", Key(id), id).ToLink();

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
    public void A_key_that_cannot_be_kept_says_so_and_leaves_the_pairing_already_there()
    {
        var pairing = Pairing(Store());
        pairing.Pair(Link("a1", "desk"));
        _secrets.Refuses = true;

        // The same computer again, as after its key was replaced there: the old one must not go first.
        var said = pairing.Pair(Link("a2", "desk"));

        Assert.Equal(Localization.Texts.Fmt(Localization.Texts.Tr.Pair_KeyNotKept, "the store is locked"), said);
        Assert.Equal(["a1"], pairing.Machines.Select(m => m.Id));
        Assert.Equal(Key("a1"), _secrets.Load("a1"));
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
    public void A_computer_that_says_it_unpaired_this_device_is_forgotten()
    {
        var hearing = new HearingTransport();
        var pairing = new ComputerPairing(Store(), _secrets, Options.Create(_options), _supervisor, [hearing],
            NullLogger<ComputerPairing>.Instance, new InlineDispatcher());
        pairing.Pair(Link("a1", "desk"));
        pairing.Pair(Link("b2", "laptop", user: "other"));
        PairedMachine? removed = null;
        pairing.Removed += m => removed = m;

        // A carrier no longer in use (the computer before the switch) is not listened to.
        hearing.Carriers.First(c => c.Id == "a1").SayUnpaired();
        Assert.Equal((2, null), (pairing.Machines.Count, removed));

        hearing.Carriers.Last(c => c.Id == "b2").SayUnpaired();

        Assert.Equal(("a1", "b2"), (pairing.Machine?.Id, removed?.Id));
        Assert.Equal(["a1"], pairing.Machines.Select(m => m.Id));
        Assert.Null(_secrets.Load("b2"));
    }

    /// <summary>SSH codes, with carriers the test can make say "unpaired".</summary>
    sealed class HearingTransport : IPairingTransport
    {
        readonly SshTransport _ssh = new();
        public List<Hearing> Carriers { get; } = [];
        public string Kind => _ssh.Kind;
        public JoinCode? Read(string link) => _ssh.Read(link);

        public HerdrNet.Transport.IHerdrTransport Carrier(PairedMachine machine, string secret)
        {
            var carrier = new Hearing(machine.Id);
            Carriers.Add(carrier);
            return carrier;
        }
    }

    sealed class Hearing(string id) : HerdrNet.Transport.IHerdrTransport, IUnpairingCarrier
    {
        public string Id => id;
        public event Action? Unpaired;
        public void SayUnpaired() => Unpaired?.Invoke();
        public string Description => "test";
        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) => throw new HerdrCoreUnavailableException(Description);
    }

    sealed class MemorySecrets : ISecretStore
    {
        readonly Dictionary<string, string> _items = [];

        /// <summary>Saving fails from then on, as a locked keyring or a full disk does.</summary>
        public bool Refuses { get; set; }

        public void Save(string id, string secret)
        {
            if (Refuses)
                throw new IOException("the store is locked");
            _items[id] = secret;
        }
        public string? Load(string id) => _items.GetValueOrDefault(id);
        public void Delete(string id) => _items.Remove(id);
    }

    public async ValueTask DisposeAsync()
    {
        await _supervisor.DisposeAsync();
        Directory.Delete(_dir, recursive: true);
    }
}
