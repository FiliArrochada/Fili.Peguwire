using System.Text;
using HerdrNet;
using HerdrNet.Transport;
using Renci.SshNet;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Transport.Ssh;

/// <summary>
/// The protocol over SSH: logs in to a paired computer with the phone's own key and runs
/// <c>hc connect</c> there (the computer forces that command whatever is asked). Only the server key
/// the pairing carried is accepted: a machine answering with another key is refused, as ssh does.
/// Once refused (either way), it does not dial again until <see cref="AllowAgain"/>: the supervisor
/// keeps its rhythm, but no failed login reaches the computer every few seconds.
/// </summary>
public sealed class SshCarrier(PairedMachine machine, string privateKey) : IHerdrTransport, IRefusingCarrier, IDialNotes
{
    // Which refusal, worded at each attempt: the first can come before the app has its language.
    volatile Func<string>? _refused;

    // No account name: a description reaches logs (HerdrNet logs it), and the account is the person's.
    public string Description => $"ssh {machine.Host}:{machine.Port}";

    public void AllowAgain() => _refused = null;

    public bool Refusing => _refused is not null;

    /// <summary>What the server said it is (<c>SSH-2.0-OpenSSH_9.5</c>): it answered, whatever came after.</summary>
    public string? LastNote { get; private set; }

    public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
    {
        if (_refused is { } why)
            throw new PairingRefusedException(why());
        // Every failure leaves as a HerdrConnectionException, in words: the supervisor retries or waits on
        // those, and anything else (SSH.NET's own exceptions) would end its loop with the state stuck.
        string algorithm;
        byte[] expected;
        PrivateKeyFile key;
        try
        {
            var parts = machine.HostKey.Split(' ');
            (algorithm, expected) = (parts[0], Convert.FromBase64String(parts[1]));
            using var keyStream = new MemoryStream(Encoding.UTF8.GetBytes(privateKey));
            key = new PrivateKeyFile(keyStream);
        }
        catch (Exception e) when (e is Renci.SshNet.Common.SshException or FormatException or IndexOutOfRangeException or ArgumentException)
        {
            throw new HerdrConnectionException(Fmt(Tr.Pair_NoKey, machine.Name), e);
        }

        var info = new ConnectionInfo(machine.Host, machine.Port, machine.User, new PrivateKeyAuthenticationMethod(machine.User, key))
        {
            Timeout = TimeSpan.FromSeconds(10),
        };
        // Offer only the pinned key's kind, so the server shows that key and not another of its keys.
        foreach (var other in info.HostKeyAlgorithms.Keys.Where(k => k != algorithm).ToList())
            info.HostKeyAlgorithms.Remove(other);

        var client = new SshClient(info);
        var hostKeyRefused = false;
        client.HostKeyReceived += (_, e) =>
        {
            e.CanTrust = e.HostKeyName == algorithm && e.HostKey.AsSpan().SequenceEqual(expected);
            hostKeyRefused = !e.CanTrust;
        };
        LastNote = null;
        try
        {
            await client.ConnectAsync(cancellationToken).ConfigureAwait(false);
            LastNote = info.ServerVersion;
        }
        catch (Exception e) when (e is Renci.SshNet.Common.SshException or System.Net.Sockets.SocketException or TimeoutException)
        {
            // Set once the server's banner arrived: it was reached, and what failed came after.
            LastNote = info.ServerVersion;
            client.Dispose();
            // A refused server key is not "nothing listens": say so in words.
            if (hostKeyRefused)
            {
                _refused = () => Fmt(Tr.Pair_ServerKeyChanged, machine.Name);
                throw new PairingRefusedException(_refused()) { OtherComputer = true };
            }
            // Nor is a key the computer no longer takes (it unpaired this device).
            if (e is Renci.SshNet.Common.SshAuthenticationException)
            {
                _refused = () => Fmt(Tr.Pair_KeyRefused, machine.Name);
                throw new PairingRefusedException(_refused(), e);
            }
            // Not answering, refusing, or an unknown name: said with what to check. Anything else is still
            // "not reached", never "the core stopped" (a supervisor would offer to start a core it never saw).
            throw Unreachable.ExplainAny(e, machine.Name, machine.Host, machine.Port, Tr.Pair_RefusedSsh);
        }

        try
        {
            var command = client.CreateCommand("hc connect");
            var running = command.BeginExecute();
            return new ChannelStream(client, command, command.OutputStream, command.CreateInputStream(), running);
        }
        catch (Exception e) when (e is Renci.SshNet.Common.SshException or System.Net.Sockets.SocketException or InvalidOperationException)
        {
            client.Dispose();
            throw new HerdrConnectionException(e.Message, e);
        }
    }

    /// <summary>
    /// The command's output to read and its input to write, as one stream; disposing it ends the SSH session.
    /// When the output ends because the command failed there, reading throws <see cref="HerdrCommandException"/>
    /// with what it last wrote to stderr and its exit status: the only account of why the computer's
    /// command (hc connect, or the helper an administrator's key runs) stopped.
    /// </summary>
    internal sealed class ChannelStream(SshClient? client, SshCommand? command, Stream output, Stream input, IAsyncResult? running,
        Func<(int? ExitStatus, string Stderr)>? ended = null) : Stream
    {
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        // SSH.NET says a dropped session with its own exceptions ("Client not connected."), which no
        // reader of a Stream expects: HerdrNet ends a connection on IOException, and anything else left
        // the call that hit it unhandled. Every use of the session below says it as an IOException.
        static IOException Lost(Exception e) => new(e.Message, e);

        static bool IsSessionGone(Exception e) => e is Renci.SshNet.Common.SshException or System.Net.Sockets.SocketException;

        public override int Read(byte[] buffer, int offset, int count)
        {
            try { return Checked(output.Read(buffer, offset, count)); }
            catch (Exception e) when (IsSessionGone(e)) { throw Lost(e); }
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            try { return Checked(await output.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)); }
            catch (Exception e) when (IsSessionGone(e)) { throw Lost(e); }
        }

        // The end of the output: a clean exit stays an end; a failure says why, in the command's own words.
        int Checked(int read)
        {
            if (read > 0)
                return read;
            var (status, stderr) = ended is not null ? ended() : Ended();
            if (status is null or 0 && stderr.Length == 0)
                return read;
            var tail = string.Join(Environment.NewLine, stderr.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Trim().Length > 0).TakeLast(20));
            // The message names no host or account (it reaches logs); the words go in Output, for the screen.
            throw new HerdrCommandException(status is { } code ? $"hc connect ended with exit code {code}." : "hc connect ended.", tail, status);
        }

        (int?, string) Ended() =>
            running is { IsCompleted: true } && command is not null ? (command.ExitStatus, command.Error) : (null, "");

        public override void Write(byte[] buffer, int offset, int count)
        {
            try { input.Write(buffer, offset, count); }
            catch (Exception e) when (IsSessionGone(e)) { throw Lost(e); }
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            try { await input.WriteAsync(buffer, cancellationToken).ConfigureAwait(false); }
            catch (Exception e) when (IsSessionGone(e)) { throw Lost(e); }
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush()
        {
            try { input.Flush(); }
            catch (Exception e) when (IsSessionGone(e)) { throw Lost(e); }
        }

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            try { await input.FlushAsync(cancellationToken).ConfigureAwait(false); }
            catch (Exception e) when (IsSessionGone(e)) { throw Lost(e); }
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // Closing stdin is hc connect's end of input; then the session goes. Each step may find the
                // session already dropped (the computer closed it): that is the end being asked for, not a fault.
                Quietly(input.Dispose);
                if (running is { IsCompleted: false } && command is not null)
                    Quietly(() => command.CancelAsync());
                if (command is not null)
                    Quietly(command.Dispose);
                if (client is not null)
                    Quietly(client.Dispose);
            }

            base.Dispose(disposing);
        }

        static void Quietly(Action step)
        {
            try { step(); }
            catch (Exception e) when (IsSessionGone(e) || e is IOException or ObjectDisposedException or InvalidOperationException) { }
        }
    }
}
