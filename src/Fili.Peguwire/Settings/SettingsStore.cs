using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Settings;

/// <summary>What Peguwire keeps on this machine. Never in the core: this is per device.</summary>
public sealed record AppSettings
{
    /// <summary>The hc session to connect to; null: <c>HC_SESSION</c>, else <c>default</c>.</summary>
    public string? Session { get; init; }

    /// <summary>The hc executable; null: found on PATH or in the installer's folder.</summary>
    public string? HcPath { get; init; }

    /// <summary>
    /// The workspace and tab shown last, per core id (ids mean something only on their core). Which tab
    /// this window shows is per device; the layout itself lives in the core (ADR-0006).
    /// </summary>
    public Dictionary<string, LastView> LastViewByCore { get; init; } = [];

    /// <summary>App theme: <see cref="Themes"/> word; null is dark.</summary>
    public string? Theme { get; init; }

    /// <summary>Terminal font family; null: the OS's default (<c>PlatformDefaults.TerminalFont</c>).</summary>
    public string? FontFace { get; init; }

    /// <summary>Terminal font size in points; null: the control's default (12).</summary>
    public double? FontSize { get; init; }

    /// <summary>Check for a new Peguwire shortly after start; null is yes.</summary>
    public bool? CheckForUpdates { get; init; }

    /// <summary>Shortcut overrides, action id → gesture (<c>ChordMap</c>); an empty value turns one off.</summary>
    public Dictionary<string, string> Chords { get; init; } = [];

    /// <summary>Cores reached through a command (<c>ssh box hc connect</c>), in the person's order.</summary>
    public List<Connection.ConnectionProfile> Connections { get; init; } = [];

    /// <summary>The profile a plain start connects to; null: this machine's core.</summary>
    public string? StartWith { get; init; }

    /// <summary>The profile called <paramref name="name"/> (case-insensitive), if any.</summary>
    public Connection.ConnectionProfile? FindConnection(string? name) =>
        name is null ? null : Connections.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>The app themes the settings offer.</summary>
public static class Themes
{
    public const string System = "system";
    public const string Light = "light";
    public const string Dark = "dark";

    /// <summary>In menu order.</summary>
    public static IReadOnlyList<string> All { get; } = [System, Light, Dark];
}

/// <summary>A workspace and one of its tabs, by id.</summary>
public sealed record LastView(string? Workspace, string? Tab);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;

/// <summary>Reads and writes <see cref="AppSettings"/> as JSON in the app-data folder (<c>Peguwire</c>, frozen once published).</summary>
public sealed class SettingsStore
{
    readonly string _path;
    readonly Lock _gate = new();
    AppSettings? _current;

    /// <summary>The store in <c>%AppData%\Peguwire</c> (or the OS's equivalent).</summary>
    public SettingsStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Peguwire", "settings.json")) { }

    /// <summary>A store at <paramref name="path"/> (tests).</summary>
    public SettingsStore(string path) => _path = path;

    /// <summary>The settings; defaults when the file is missing or unreadable.</summary>
    public AppSettings Current
    {
        get
        {
            lock (_gate)
                return _current ??= Load();
        }
    }

    /// <summary>
    /// Applies <paramref name="change"/> to the file as it is now and writes it back: each window is its
    /// own process (one per core), so another may have written since this one read it. A failed write
    /// keeps the change in memory.
    /// </summary>
    public void Update(Func<AppSettings, AppSettings> change)
    {
        lock (_gate)
        {
            _current = change(TryLoad() ?? _current ?? new AppSettings());
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                var temp = _path + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(_current, SettingsJsonContext.Default.AppSettings));
                File.Move(temp, _path, overwrite: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    AppSettings Load() => TryLoad() ?? new AppSettings();

    /// <summary>The file's settings; defaults when there is no file; null when it can't be read now.</summary>
    AppSettings? TryLoad()
    {
        try
        {
            if (!File.Exists(_path))
                return new AppSettings();
            // A file from an older build lacks newer keys, which then read as null, not as their defaults.
            if (JsonSerializer.Deserialize(File.ReadAllText(_path), SettingsJsonContext.Default.AppSettings) is { } read)
                return read with { LastViewByCore = read.LastViewByCore ?? [], Chords = read.Chords ?? [], Connections = read.Connections ?? [] };
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
        }

        return null;
    }
}
