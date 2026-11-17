using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport.Web;

namespace Fili.Peguwire.Transport.Web.Host;

/// <summary>
/// The gateway's own TLS certificate: self-signed, made once on this computer and kept, key and all,
/// in the platform's secret store (DPAPI, the desktop keyring), never in a file of its own. Devices do
/// not trust it through a certificate authority: their pairing code carries its SHA-256 fingerprint,
/// and the carrier accepts that certificate and no other.
/// </summary>
public static class GatewayCertificate
{
    /// <summary>Its id in the secret store.</summary>
    public const string SecretId = "web-gateway-certificate";

    /// <summary>The certificate kept in <paramref name="secrets"/>, made and kept there the first time.</summary>
    public static X509Certificate2 LoadOrCreate(ISecretStore secrets)
    {
        if (secrets.Load(SecretId) is { } kept)
        {
            try
            {
                return X509CertificateLoader.LoadPkcs12(Convert.FromBase64String(kept), password: null);
            }
            catch (Exception e) when (e is FormatException or CryptographicException)
            {
                // Unreadable (another machine's, or damaged): a new one, which devices paired before will refuse.
            }
        }

        // Kept as made: a key loaded back is not exportable on Windows, so the bytes are stored first.
        var made = CreatePkcs12();
        secrets.Save(SecretId, Convert.ToBase64String(made));
        return X509CertificateLoader.LoadPkcs12(made, password: null);
    }

    /// <summary>A fresh self-signed certificate (P-256), loaded the way Kestrel can use its key on every OS.</summary>
    public static X509Certificate2 Create() => X509CertificateLoader.LoadPkcs12(CreatePkcs12(), password: null);

    /// <summary>
    /// A fresh self-signed certificate with its key, as PKCS#12 bytes: loaded from those, its key can
    /// serve TLS on Windows (SslStream refuses a key made only in memory).
    /// </summary>
    static byte[] CreatePkcs12()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Peguwire gateway", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false)); // server auth
        var now = DateTimeOffset.UtcNow;
        using var created = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(20));
        return created.Export(X509ContentType.Pkcs12);
    }

    /// <summary>What a pairing code carries for <paramref name="certificate"/>: its SHA-256, in hex.</summary>
    public static string Fingerprint(X509Certificate2 certificate) => WebCode.FingerprintOf(certificate.RawData);
}
