using System.Text;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;
using HerdrNet;
using HerdrNet.Transport;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A paired computer for hc (<c>hc machine add --via "… bridge desk"</c>): through its own way in, whatever
/// it is, carrying bytes both ways; and saying why not when it cannot.
/// </summary>
public class ComputerBridgeTests
{
    const string Kind = "test";

    /// <summary>What hc sends a --via command, from Unix and from Windows (seen live, hc 0.1.21).</summary>
    const string UnixLine = """sh -c 'p=$(command -v herdr-core) || p=$HOME/.local/bin/herdr-core; [ -x "$p" ] || { echo "herdr-core is not installed here" >&2; exit 127; }; exec "$p" connect'""";
    const string WindowsLine = """cmd /d /c "if exist .\AppData\Local\Programs\herdr-core\herdr-core.exe (.\AppData\Local\Programs\herdr-core\herdr-core.exe connect) else (echo herdr-core is not installed here 1>&2 & exit /b 127)" """;

    readonly MemorySecrets _secrets = new();
    readonly FakeTransport _transport = new();

    static ConnectionProfile Joined(string name, string id = "d1") =>
        new(name, "") { Paired = new PairedMachine(name, "host", 0, "me", "fingerprint", id, Kind), Linked = true };

    async Task<(int Code, string Out, string Error)> Run(string? computer, string? line, IReadOnlyList<ConnectionProfile> connections, string input = "",
        ISecretStore? secrets = null)
    {
        var output = new MemoryStream();
        var error = new StringWriter();
        var code = await ComputerBridge.RunAsync(computer, line, connections, secrets ?? _secrets, [_transport],
            new HeldOpen(Encoding.UTF8.GetBytes(input)), output, error);
        return (code, Encoding.UTF8.GetString(output.ToArray()), error.ToString().Trim());
    }

    [Fact]
    public async Task Bytes_go_both_ways_through_the_computers_own_way_in_with_its_kept_secret()
    {
        _secrets.Save("d1", "the-token");
        _transport.Answer = "{\"id\":1,\"result\":{}}\n";

        var (code, output, error) = await Run("DESK", WindowsLine, [Joined("other", "o1"), Joined("desk")], "{\"id\":1,\"method\":\"hello\"}\n");

        Assert.Equal((ComputerBridge.Ended, ""), (code, error));
        Assert.Equal("{\"id\":1,\"result\":{}}\n", output);
        Assert.Equal(("desk", "the-token"), (_transport.Machine!.Name, _transport.Secret));
        Assert.StartsWith("{\"id\":1,\"method\":\"hello\"}", Encoding.UTF8.GetString(_transport.Remote!.Sent.ToArray()));
    }

    [Theory]
    [InlineData(UnixLine)]
    [InlineData(WindowsLine)]
    [InlineData("hc connect")]
    [InlineData("herdr-core connect --session work")]
    [InlineData("""sh -c 'exec "$p" connect --session=work'""")]
    public void Every_line_that_starts_the_connection_is_carried(string line) =>
        Assert.True(ComputerBridge.AsksForConnection(line));

    [Theory]
    [InlineData("echo ok")]
    [InlineData("""sh -c 'cat > ~/.local/bin/herdr-core.new'""")]
    [InlineData("hc connections")]
    [InlineData("herdr-core --version")]
    public void Any_other_command_is_refused(string line) =>
        Assert.False(ComputerBridge.AsksForConnection(line));

    [Fact]
    public async Task Another_command_is_refused_before_anything_is_dialled()
    {
        var (code, _, error) = await Run("desk", "herdr-core --version", [Joined("desk")]);

        Assert.Equal((ComputerBridge.NotConnect, Fmt(Tr.Bridge_OnlyConnect, "desk")), (code, error));
        Assert.Null(_transport.Machine);
    }

    [Fact]
    public async Task A_dial_to_a_computer_whose_link_was_never_confirmed_here_is_refused()
    {
        _secrets.Save("d1", "the-token");
        var unmarked = Joined("desk") with { Linked = null };

        var (code, _, error) = await Run("desk", WindowsLine, [unmarked]);

        Assert.Equal((ComputerBridge.Usage, Fmt(Tr.Bridge_NotLinked, "desk")), (code, error));
        Assert.Null(_transport.Machine);
    }

    [Fact]
    public async Task A_computer_not_paired_here_names_the_ones_that_are()
    {
        var (code, _, error) = await Run("nope", null, [Joined("desk"), new ConnectionProfile("typed", "ssh box hc connect")]);
        Assert.Equal((ComputerBridge.Usage, Fmt(Tr.Bridge_NoComputer, "nope", "desk")), (code, error));

        (code, _, error) = await Run("nope", null, []);
        Assert.Equal(Fmt(Tr.Bridge_NoComputer, "nope", Tr.Bridge_NoneJoined), error);
    }

    [Fact]
    public async Task No_computer_named_says_how_to_use_it()
    {
        var (code, _, error) = await Run(null, null, [Joined("desk")]);
        Assert.Equal((ComputerBridge.Usage, Tr.Bridge_Usage), (code, error));
    }

    [Fact]
    public async Task A_computer_out_of_reach_says_what_its_carrier_says()
    {
        _secrets.Save("d1", "the-token");
        _transport.Fails = new HerdrConnectionException("desk is not reachable");

        var (code, _, error) = await Run("desk", null, [Joined("desk")]);

        Assert.Equal((ComputerBridge.Unreachable, "desk is not reachable"), (code, error));
    }

    [Fact]
    public async Task No_kept_secret_says_to_pair_again()
    {
        var (code, _, error) = await Run("desk", null, [Joined("desk")]);
        Assert.Equal((ComputerBridge.Unreachable, Fmt(Tr.Pair_NoKey, "desk")), (code, error));
    }

    sealed class FakeTransport : IPairingTransport
    {
        public string Kind => ComputerBridgeTests.Kind;
        public string Answer { get; set; } = "";
        public Exception? Fails { get; set; }
        public PairedMachine? Machine { get; private set; }
        public string? Secret { get; private set; }
        public FakeRemote? Remote { get; private set; }

        public JoinCode? Read(string link) => null;

        public IHerdrTransport Carrier(PairedMachine machine, string secret)
        {
            (Machine, Secret) = (machine, secret);
            return new FakeCarrier(this);
        }

        sealed class FakeCarrier(FakeTransport owner) : IHerdrTransport
        {
            public string Description => "test";

            public ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
            {
                if (owner.Fails is { } e)
                    throw e;
                owner.Remote = new FakeRemote(Encoding.UTF8.GetBytes(owner.Answer));
                return ValueTask.FromResult<Stream>(owner.Remote);
            }
        }
    }

    sealed class MemorySecrets : ISecretStore
    {
        readonly Dictionary<string, string> _secrets = [];

        public void Save(string id, string secret) => _secrets[id] = secret;

        public string? Load(string id) => _secrets.GetValueOrDefault(id);

        public void Delete(string id) => _secrets.Remove(id);
    }

    /// <summary>The far side: answers with fixed bytes, then ends; keeps what it was sent.</summary>
    sealed class FakeRemote(byte[] answer) : MemoryStream(answer)
    {
        public MemoryStream Sent { get; } = new();

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => Sent.WriteAsync(buffer, cancellationToken);
    }

    /// <summary>hc's side: its bytes, then held open (as hc keeps its pipe) until the bridge stops reading.</summary>
    sealed class HeldOpen(byte[] first) : Stream
    {
        bool _given;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_given && first.Length > 0)
            {
                _given = true;
                first.CopyTo(buffer);
                return first.Length;
            }

            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
