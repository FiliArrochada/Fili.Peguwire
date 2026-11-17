using System.Runtime.InteropServices.JavaScript;
using Fili.Peguwire.Settings;

namespace Fili.Peguwire.Browser;

/// <summary>
/// The settings in the site's storage (<c>localStorage</c>), which outlives a reload; the page's file
/// system does not. Per browser and per site, like the settings file is per machine.
/// </summary>
sealed partial class SiteStorageMedium : ISettingsMedium
{
    /// <summary>The module name <see cref="LoadAsync"/> registers <c>storage.js</c> under.</summary>
    internal const string Module = "peguwire-storage";

    /// <summary>The key the settings live under (frozen once published, like the app-data folder).</summary>
    const string Key = "Peguwire.settings";

    /// <summary>Loads <c>storage.js</c>; awaited before the first read.</summary>
    public static Task LoadAsync() => JSHost.ImportAsync(Module, "../storage.js");

    public string? Read() => GetItem(Key);

    public void Write(string text)
    {
        if (!SetItem(Key, text))
            throw new IOException("The site's storage refused the settings (off or full).");
    }

    public string KeepUnreadable()
    {
        var copy = $"{Key}.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}";
        return GetItem(Key) is { } text && SetItem(copy, text)
            ? $"The saved settings could not be read, so Peguwire uses its defaults. They were kept in this site's storage as {copy}."
            : "The saved settings could not be read, so Peguwire uses its defaults.";
    }

    [JSImport("getItem", Module)]
    private static partial string? GetItem(string key);

    [JSImport("setItem", Module)]
    private static partial bool SetItem(string key, string value);
}
