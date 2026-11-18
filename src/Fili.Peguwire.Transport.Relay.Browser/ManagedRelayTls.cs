using Org.BouncyCastle.Security;
using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto.Impl.BC;

namespace Fili.Peguwire.Transport.Relay.Browser;

/// <summary>
/// TLS 1.3 (or 1.2) to the computer in managed code, for a page: BouncyCastle's client in its
/// non-blocking mode, so no thread ever waits (a page has one, and it must not block). The computer's
/// side is unchanged: its <see cref="System.Net.Security.SslStream"/> sees an ordinary client. It
/// accepts the one certificate the pairing named, and BouncyCastle still checks the handshake's
/// signature with that certificate's key, so only the computer holding it can answer.
/// </summary>
public sealed class ManagedRelayTls : IRelayTls
{
    public async ValueTask<Stream> ConnectAsync(Stream socket, string fingerprint, CancellationToken cancellationToken)
    {
        var client = new PinnedClient(fingerprint);
        var tls = new ManagedTlsStream(socket);
        try
        {
            await tls.HandshakeAsync(client, cancellationToken).ConfigureAwait(false);
            return tls;
        }
        catch (TlsFatalAlert e) when (client.OtherCertificate)
        {
            throw new OtherCertificateException(e);
        }
    }

    sealed class PinnedClient(string fingerprint) : DefaultTlsClient(new BcTlsCrypto(new SecureRandom()))
    {
        public bool OtherCertificate { get; private set; }

        string Fingerprint => fingerprint;

        protected override ProtocolVersion[] GetSupportedVersions() => ProtocolVersion.TLSv13.DownTo(ProtocolVersion.TLSv12);

        public override TlsAuthentication GetAuthentication() => new Pinned(this);

        sealed class Pinned(PinnedClient owner) : TlsAuthentication
        {
            public void NotifyServerCertificate(TlsServerCertificate serverCertificate)
            {
                var chain = serverCertificate.Certificate;
                if (chain.IsEmpty || !string.Equals(ComputerCertificate.FingerprintOf(chain.GetCertificateAt(0).GetEncoded()),
                        owner.Fingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    owner.OtherCertificate = true;
                    throw new TlsFatalAlert(AlertDescription.bad_certificate);
                }
            }

            // The computer asks for no client certificate: the token, inside, says who the device is.
            public TlsCredentials? GetClientCredentials(CertificateRequest certificateRequest) => null;
        }
    }
}

/// <summary>
/// The TLS stream over the joined socket. BouncyCastle's protocol object is not thread-safe, and the
/// protocol above reads and writes at once: every call into it holds <see cref="_gate"/>, and records
/// leave in the order they were made under <see cref="_sending"/>, an async gate a page can wait on.
/// </summary>
sealed class ManagedTlsStream(Stream socket) : Stream
{
    readonly TlsClientProtocol _protocol = new();
    readonly Lock _gate = new();
    readonly SemaphoreSlim _sending = new(1, 1);
    readonly byte[] _incoming = new byte[16 * 1024];
    int _closed;

    public async Task HandshakeAsync(TlsClient client, CancellationToken cancellationToken)
    {
        lock (_gate)
            _protocol.Connect(client);
        await SendAsync(cancellationToken).ConfigureAwait(false);
        while (Handshaking())
            if (!await ReceiveAsync(cancellationToken).ConfigureAwait(false))
                throw new IOException("The computer closed the connection during the TLS handshake.");
    }

    bool Handshaking()
    {
        lock (_gate)
            return _protocol.IsHandshaking;
    }

    // Whatever the protocol has made (records, alerts, handshake replies), in order.
    async Task SendAsync(CancellationToken cancellationToken)
    {
        await _sending.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            byte[] output;
            lock (_gate)
            {
                var length = _protocol.GetAvailableOutputBytes();
                if (length == 0)
                    return;
                output = new byte[length];
                _protocol.ReadOutput(output, 0, length);
            }
            await socket.WriteAsync(output, cancellationToken).ConfigureAwait(false);
            await socket.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sending.Release();
        }
    }

    // One read from the socket handed to the protocol; false at its end.
    async Task<bool> ReceiveAsync(CancellationToken cancellationToken)
    {
        var read = await socket.ReadAsync(_incoming, cancellationToken).ConfigureAwait(false);
        if (read == 0)
            return false;
        lock (_gate)
            _protocol.OfferInput(_incoming, 0, read);
        await SendAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (buffer.IsEmpty)
            return 0;
        while (true)
        {
            lock (_gate)
            {
                var available = _protocol.GetAvailableInputBytes();
                if (available > 0)
                {
                    var take = Math.Min(available, buffer.Length);
                    var chunk = new byte[take];
                    _protocol.ReadInput(chunk, 0, take);
                    chunk.CopyTo(buffer);
                    return take;
                }
                if (_protocol.IsClosed)
                    return 0;
            }
            if (!await ReceiveAsync(cancellationToken).ConfigureAwait(false))
                return 0;
        }
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (buffer.IsEmpty)
            return;
        var data = buffer.ToArray();
        lock (_gate)
            _protocol.WriteApplicationData(data, 0, data.Length);
        await SendAsync(cancellationToken).ConfigureAwait(false);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public override void Flush() { }

    // Never synchronously: a page's one thread cannot wait for the socket.
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("Read asynchronously.");

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("Write asynchronously.");

    public override bool CanRead => true;
    public override bool CanWrite => true;
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();

    // Says goodbye (close_notify) and closes the socket, without blocking.
    public override async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 0)
        {
            try
            {
                lock (_gate)
                    _protocol.Close();
                await SendAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or System.Net.WebSockets.WebSocketException)
            {
                // The other end is gone already.
            }
            await socket.DisposeAsync().ConfigureAwait(false);
            _sending.Dispose();
        }
        GC.SuppressFinalize(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && Interlocked.Exchange(ref _closed, 1) == 0)
        {
            try
            {
                lock (_gate)
                    _protocol.Close();
            }
            catch (IOException)
            {
            }
            socket.Dispose();
            _sending.Dispose();
        }
        base.Dispose(disposing);
    }
}
