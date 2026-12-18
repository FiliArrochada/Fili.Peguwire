using Fili.Peguwire.Connection;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport.Ssh;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>A desktop joins computers by pairing code (docs/design/17): each becomes a saved connection over SSH.</summary>
public sealed class JoinedComputersTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-joined-").FullName;
    readonly MemorySecrets _secrets = new();
    readonly SettingsStore _settings;
    readonly JoinedComputers _joins;

    public JoinedComputersTests()
    {
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        _joins = new JoinedComputers(_settings, _secrets, [new SshTransport()], NullLogger<JoinedComputers>.Instance, new InlineDispatcher());
    }

    static string Link(string id, string name, string host = "10.0.0.5", string user = "me") =>
        new SshCode(name, host, 22, user, "ssh-ed25519 AAAAhost", Key(id), id).ToLink();

    static string Key(string id) => $"-----BEGIN OPENSSH PRIVATE KEY-----\n{id}\n-----END OPENSSH PRIVATE KEY-----";

    [Fact]
    public void Joining_adds_a_connection_with_the_pairing_and_keeps_the_key_out_of_the_settings()
    {
        var changed = 0;
        _joins.Changed += () => changed++;

        Assert.Null(_joins.Pair(Link("a1", "box")));

        var profile = Assert.Single(new SettingsStore(Path.Combine(_dir, "settings.json")).Current.Connections);
        Assert.Equal(("box", "", "10.0.0.5", "a1"), (profile.Name, profile.Command, profile.Paired!.Host, profile.Paired.Id));
        Assert.Null(profile.Arguments);                                   // never a command, never this machine's core
        Assert.Equal(Key("a1"), _secrets.Load("a1"));
        Assert.DoesNotContain("PRIVATE KEY", File.ReadAllText(Path.Combine(_dir, "settings.json")));
        Assert.Equal(1, changed);
        Assert.Null(_joins.Machine);                                      // nothing "in use": the window shows them all
    }

    [Fact]
    public void The_same_computer_joined_again_replaces_its_key_and_keeps_its_name_and_badge()
    {
        _joins.Pair(Link("a1", "box"));
        _settings.Update(s => s with { Connections = [s.Connections[0] with { Name = "homelab", Badge = "HL" }] });

        _joins.Pair(Link("b2", "box"));

        var profile = Assert.Single(_settings.Current.Connections);
        Assert.Equal(("homelab", "HL", "b2"), (profile.Name, profile.Badge, profile.Paired!.Id));
        Assert.Null(_secrets.Load("a1"));
        Assert.Equal(Key("b2"), _secrets.Load("b2"));
    }

    [Fact]
    public void A_name_already_taken_gets_a_number()
    {
        _settings.Update(s => s with { Connections = [new ConnectionProfile("box", "ssh box hc connect")] });

        _joins.Pair(Link("a1", "box"));

        Assert.Equal(["box", "box 2"], _settings.Current.Connections.Select(c => c.Name));
    }

    [Fact]
    public void Forgetting_removes_the_connection_and_its_key()
    {
        _joins.Pair(Link("a1", "box"));
        var forgotten = new List<string>();
        _joins.Forgotten += forgotten.Add;

        _joins.Forget("a1");

        Assert.Empty(_settings.Current.Connections);
        Assert.Null(_secrets.Load("a1"));
        Assert.Equal(["box"], forgotten); // by its name, so this core's link to it goes too
    }

    [Fact]
    public void A_key_that_cannot_be_kept_pairs_nothing()
    {
        _secrets.Refuse = true;

        var why = _joins.Pair(Link("a1", "box"));

        Assert.StartsWith(Fmt(Tr.Pair_KeyNotKept, ""), why);
        Assert.Empty(_settings.Current.Connections);
    }

    [Fact]
    public void Not_a_code_is_said_so()
    {
        Assert.Equal(Tr.Pair_NotACode, _joins.Pair("hello"));
        Assert.Empty(_settings.Current.Connections);
    }

    [Fact]
    public async Task A_joined_computer_goes_over_ssh_and_without_its_key_says_so()
    {
        _joins.Pair(Link("a1", "box"));
        var profile = _settings.Current.Connections[0];

        var carrier = _joins.For(profile.Paired!);
        Assert.IsType<SshCarrier>(Carriers.Find<SshCarrier>(carrier));
        // A key SSH cannot read fails as a connection error in words, which the supervisor waits on;
        // SSH.NET's own exception would end its loop and leave the computer "connecting" for good.
        var unreadable = await Assert.ThrowsAsync<HerdrNet.HerdrConnectionException>(async () => await carrier.OpenAsync());
        Assert.Equal(Fmt(Tr.Pair_NoKey, "box"), unreadable.Message);

        _secrets.Delete("a1");
        var none = _joins.For(profile.Paired!);
        var failed = await Assert.ThrowsAsync<HerdrNet.HerdrConnectionException>(async () => await none.OpenAsync());
        Assert.Equal(Fmt(Tr.Pair_NoKey, "box"), failed.Message);
    }

    [Fact]
    public async Task A_joined_computers_key_is_read_when_it_dials_not_when_the_window_lists_it()
    {
        // A locked keyring answers a read with an unlock prompt: on the UI thread that froze the window.
        _joins.Pair(Link("a1", "box"));
        var reads = _secrets.Loads;

        var carrier = _joins.For(Assert.Single(_joins.Machines));
        Assert.Equal(reads, _secrets.Loads);
        Assert.NotNull(Carriers.Find<IRefusingCarrier>(carrier)); // what it can do is known all the same

        // The dialler gets control back while the read waits: a read made on its thread would hold it here.
        using var unlocked = new ManualResetEventSlim();
        _secrets.OnLoad = () => unlocked.Wait(TimeSpan.FromSeconds(5));
        var dial = carrier.OpenAsync();
        Assert.False(dial.IsCompleted);
        unlocked.Set();
        await Assert.ThrowsAsync<HerdrNet.HerdrConnectionException>(async () => await dial);
        Assert.Equal(reads + 1, _secrets.Loads);
        await Assert.ThrowsAsync<HerdrNet.HerdrConnectionException>(async () => await carrier.OpenAsync());
        Assert.Equal(reads + 1, _secrets.Loads); // read once, then kept
    }

    [Fact]
    public async Task A_key_a_locked_keyring_would_not_give_is_read_again_at_the_next_dial()
    {
        // The unlock prompt went unanswered: that dial fails, and once the keyring is unlocked, Reconnect works.
        _joins.Pair(Link("a1", "box"));
        var carrier = _joins.For(Assert.Single(_joins.Machines));
        var deferred = Carriers.Find<DeferredCarrier>(carrier)!;
        _secrets.Locked = true;
        var reads = _secrets.Loads;

        await Assert.ThrowsAnyAsync<Exception>(async () => await carrier.OpenAsync());
        Assert.False(deferred.IsMade);

        _secrets.Locked = false;
        await Assert.ThrowsAsync<HerdrNet.HerdrConnectionException>(async () => await carrier.OpenAsync());
        Assert.Equal(reads + 2, _secrets.Loads);
        Assert.True(deferred.IsMade);
    }

    [Fact]
    public void Settings_keep_a_joined_computers_pairing_and_ask_no_command_for_it()
    {
        _joins.Pair(Link("a1", "box"));
        AppSettings? saved = null;
        var dialog = new SettingsViewModel(_settings.Current, s => saved = s);
        var row = Assert.Single(dialog.Connections);
        Assert.True(row.IsPaired);
        Assert.Equal(Fmt(Tr.Settings_PairedReach, "me@10.0.0.5"), row.Command);

        row.Name = "homelab";
        dialog.SaveCommand.Execute(null);

        var profile = Assert.Single(saved!.Connections);
        Assert.Equal(("homelab", "", "a1"), (profile.Name, profile.Command, profile.Paired!.Id));
    }

    [Fact]
    public void A_confirmed_link_survives_settings_saved_unchanged_but_not_a_rename()
    {
        // hc's link names the computer, so a renamed one is no longer what the person confirmed.
        _joins.Pair(Link("a1", "box"));
        _settings.Update(s => s with { Connections = [s.Connections[0] with { Linked = true }] });
        AppSettings? saved = null;

        new SettingsViewModel(_settings.Current, s => saved = s).SaveCommand.Execute(null);
        Assert.True(Assert.Single(saved!.Connections).Linked);

        var dialog = new SettingsViewModel(_settings.Current, s => saved = s);
        dialog.Connections[0].Name = "homelab";
        dialog.SaveCommand.Execute(null);
        Assert.Null(Assert.Single(saved.Connections).Linked);
    }

    [Fact]
    public async Task A_computer_that_says_it_unpaired_this_desktop_is_forgotten_unless_joined_again_since()
    {
        var hearing = new HearingTransport();
        var posted = new List<Action>();
        var joins = new JoinedComputers(_settings, _secrets, [hearing], NullLogger<JoinedComputers>.Instance, new QueuedDispatcher(posted));
        joins.Pair(Link("a1", "box"));
        joins.Pair(Link("b2", "laptop", host: "10.0.0.6"));
        var changed = 0;
        joins.Changed += () => changed++;
        var carriers = joins.Machines.Select(joins.For).ToList();
        // Each dials once (its key is read then): the real carriers are the ones that hear.
        hearing.Carriers.Clear();
        foreach (var carrier in carriers)
            await Assert.ThrowsAsync<HerdrNet.HerdrCoreUnavailableException>(async () => await carrier.OpenAsync());

        // Joined again since, with another key: the old key's "unpaired" forgets nothing.
        _secrets.Save("a1", "a newer key");
        hearing.Carriers[0].SayUnpaired();
        posted.ForEach(a => a());
        Assert.Equal(["box", "laptop"], _settings.Current.Connections.Select(c => c.Name));

        // Heard off the UI thread, acted on there: the computer and its key go, the window is told.
        posted.Clear();
        hearing.Carriers[1].SayUnpaired();
        Assert.Equal(2, _settings.Current.Connections.Count);
        posted.ForEach(a => a());
        Assert.Equal(["box"], _settings.Current.Connections.Select(c => c.Name));
        Assert.Null(_secrets.Load("b2"));
        Assert.Equal(1, changed);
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
            var carrier = new Hearing();
            Carriers.Add(carrier);
            return carrier;
        }
    }

    sealed class Hearing : HerdrNet.Transport.IHerdrTransport, IUnpairingCarrier
    {
        public event Action? Unpaired;
        public void SayUnpaired() => Unpaired?.Invoke();
        public string Description => "test";
        public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default) => throw new HerdrNet.HerdrCoreUnavailableException(Description);
    }

    sealed class MemorySecrets : ISecretStore
    {
        readonly Dictionary<string, string> _items = [];
        public bool Refuse { get; set; }

        public void Save(string id, string secret)
        {
            if (Refuse)
                throw new InvalidOperationException("no keyring");
            _items[id] = secret;
        }

        public int Loads { get; private set; }
        public Action? OnLoad { get; set; }

        /// <summary>A keyring whose unlock prompt went unanswered: reads give nothing, as the desktop's store does.</summary>
        public bool Locked { get; set; }

        public string? Load(string id)
        {
            Loads++;
            OnLoad?.Invoke();
            return Locked ? null : _items.GetValueOrDefault(id);
        }
        public void Delete(string id) => _items.Remove(id);
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void A_code_of_a_kind_this_build_cannot_carry_is_refused_and_leaves_nothing()
    {
        var joins = new JoinedComputers(_settings, _secrets, [], NullLogger<JoinedComputers>.Instance, new InlineDispatcher());

        Assert.Equal(Tr.Pair_NotACode, joins.Pair(Link("a1", "box")));
        Assert.Empty(_settings.Current.Connections);
        Assert.Null(_secrets.Load("a1"));
    }

    [Fact]
    public void A_joined_computer_is_carried_by_the_transport_of_its_kind()
    {
        Assert.Null(_joins.Pair(Link("a1", "box")));
        var machine = Assert.Single(_joins.Machines);

        Assert.IsType<SshCarrier>(Carriers.Find<SshCarrier>(_joins.For(machine)));
        Assert.IsType<NoCarrier>(new JoinedComputers(_settings, _secrets, [], NullLogger<JoinedComputers>.Instance, new InlineDispatcher()).For(machine));
    }
}
