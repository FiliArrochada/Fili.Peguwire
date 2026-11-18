using Fili.Peguwire.Transport;
using Foundation;
using Security;

namespace Fili.Peguwire.iOS;

/// <summary>
/// Secrets in the iOS Keychain: encrypted by the system, readable only by this app, only on this
/// device (never in a backup that moves to another), and only after the first unlock since a restart.
/// </summary>
sealed class KeychainSecretStore : ISecretStore
{
    const string Service = "com.filiarrochada.peguwire.pairing";

    public void Save(string id, string secret)
    {
        Delete(id);
        var status = SecKeyChain.Add(new SecRecord(SecKind.GenericPassword)
        {
            Service = Service,
            Account = id,
            ValueData = NSData.FromString(secret, NSStringEncoding.UTF8),
            Accessible = SecAccessible.AfterFirstUnlockThisDeviceOnly,
        });
        if (status != SecStatusCode.Success)
            throw new InvalidOperationException($"The Keychain refused the key ({status}).");
    }

    public string? Load(string id)
    {
        var match = SecKeyChain.QueryAsRecord(Query(id), out var status);
        return status == SecStatusCode.Success && match?.ValueData is { } data ? data.ToString(NSStringEncoding.UTF8) : null;
    }

    public void Delete(string id) => SecKeyChain.Remove(Query(id));

    static SecRecord Query(string id) => new(SecKind.GenericPassword) { Service = Service, Account = id };
}
