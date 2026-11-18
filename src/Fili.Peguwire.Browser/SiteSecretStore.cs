using System.Runtime.InteropServices.JavaScript;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.Browser;

/// <summary>
/// A page's pairing tokens, in the site's storage beside the settings. A browser has no store an app
/// could lock to itself: anything this site's pages run can read them, so they are as safe as the
/// site's own data in this browser (ADR-0019). The site is the gateway itself: only the computer's own
/// page runs here.
/// </summary>
sealed partial class SiteSecretStore : ISecretStore
{
    /// <summary>Each token's key (frozen once published).</summary>
    static string Key(string id) => $"Peguwire.secret.{id}";

    public string? Load(string id) => GetItem(Key(id));

    public void Save(string id, string secret)
    {
        if (!SetItem(Key(id), secret))
            throw new IOException("The site's storage refused the pairing (off or full).");
    }

    public void Delete(string id) => RemoveItem(Key(id));

    [JSImport("getItem", SiteStorageMedium.Module)]
    private static partial string? GetItem(string key);

    [JSImport("setItem", SiteStorageMedium.Module)]
    private static partial bool SetItem(string key, string value);

    [JSImport("removeItem", SiteStorageMedium.Module)]
    private static partial void RemoveItem(string key);
}
