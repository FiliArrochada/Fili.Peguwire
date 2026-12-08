using System.Runtime.InteropServices.JavaScript;
using Fili.Peguwire.Companion.Store;

namespace Fili.Peguwire.Browser;

/// <summary>
/// The site's storage (<c>localStorage</c>) for the companion's store (<see cref="KeyValueMedium"/>), through
/// <c>storage.js</c>: only keys under the store's prefix are listed, and a refused write keeps the old value.
/// </summary>
sealed partial class SiteKeyValueStorage : IKeyValueStorage
{
    public string? Get(string key) => GetItem(key);

    public bool Set(string key, string value) => SetItem(key, value);

    public void Remove(string key) => RemoveItem(key);

    public IReadOnlyList<string> Keys() => KeysOf(KeyValueMedium.Prefix).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [JSImport("getItem", SiteStorageMedium.Module)]
    private static partial string? GetItem(string key);

    [JSImport("setItem", SiteStorageMedium.Module)]
    private static partial bool SetItem(string key, string value);

    [JSImport("removeItem", SiteStorageMedium.Module)]
    private static partial void RemoveItem(string key);

    [JSImport("keys", SiteStorageMedium.Module)]
    private static partial string KeysOf(string prefix);
}
