using System.Net.Security;
using System.Security.Authentication;

namespace Fili.Peguwire.Transport.Relay;

/// <summary>
/// TLS to the computer inside the socket the relay joined, accepting the one certificate the pairing
/// named (<see cref="ComputerCertificate"/>'s SHA-256) and no other. The apps use
/// <see cref="SslRelayTls"/>; a page, which has no <see cref="SslStream"/>, brings its own.
/// </summary>
public interface IRelayTls
{
    /// <summary>
    /// The encrypted stream over <paramref name="socket"/>, which closes the socket with it. Throws
    /// <see cref="OtherCertificateException"/> when the computer shows another certificate; on any
    /// failure the caller closes the socket.
    /// </summary>
    ValueTask<Stream> ConnectAsync(Stream socket, string fingerprint, CancellationToken cancellationToken);
}

/// <summary>The computer showed a certificate other than the one its pairing code named.</summary>
public sealed class OtherCertificateException(Exception? inner = null)
    : IOException("The computer showed another certificate than its pairing code named.", inner);

/// <summary>The platform's TLS (<see cref="SslStream"/>): every app head.</summary>
public sealed class SslRelayTls : IRelayTls
{
    public async ValueTask<Stream> ConnectAsync(Stream socket, string fingerprint, CancellationToken cancellationToken)
    {
        var otherCertificate = false;
        var tls = new SslStream(socket, leaveInnerStreamOpen: false);
        try
        {
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "peguwire",
                RemoteCertificateValidationCallback = (_, certificate, _, _) => !(otherCertificate = !ComputerCertificate.Matches(certificate, fingerprint)),
            }, cancellationToken).ConfigureAwait(false);
            return tls;
        }
        catch (AuthenticationException e) when (otherCertificate)
        {
            await tls.DisposeAsync().ConfigureAwait(false);
            throw new OtherCertificateException(e);
        }
        catch
        {
            await tls.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
