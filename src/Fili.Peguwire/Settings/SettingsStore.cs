using System.Text.Json;
using System.Text.Json.Serialization;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Settings;

/// <summary>What Peguwire keeps on this machine. Never in the core: this is per device.</summary>
public sealed record AppSettings
{
    /// <summary>
    /// New terminal › Agent's last start per computer (a machine key): the agent, its options and folder, so the
    /// next is two taps (design 33 §4.4). This device's memory, never shared.
    /// </summary>
    public Dictionary<string, AgentStartMemory>? AgentStarts { get; init; }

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

    /// <summary>
    /// Moving state icons (working circles, needs-you hops): true on, false off, null as the system says
    /// (<c>PlatformDefaults.SystemAllowsMotion</c>).
    /// </summary>
    public bool? Motion { get; init; }

    /// <summary>Whether icons move with these settings on this system.</summary>
    public bool MotionAllowed(Func<bool> system) => Motion ?? system();

    /// <summary>The app's language, an ISO 639-2 code (<c>por</c>); null: the system's (English when it has none of them).</summary>
    public string? Language { get; init; }

    /// <summary>Terminal font family; null: the OS's default (<c>PlatformDefaults.TerminalFont</c>).</summary>
    public string? FontFace { get; init; }

    /// <summary>Terminal font size in points; null: the platform's (<c>PlatformDefaults.TerminalFontSize</c>).</summary>
    public double? FontSize { get; init; }

    /// <summary>Check for a new Peguwire shortly after start; null is yes.</summary>
    public bool? CheckForUpdates { get; init; }

    /// <summary>
    /// True: draw on the processor; false: on the graphics card; null: automatic (<see cref="Settings.Rendering"/>).
    /// Read once, at start. Measured on Windows: ~100 MB less memory, ~50 % more of the app's processor
    /// time while terminals print in a maximised window.
    /// </summary>
    public bool? SoftwareRendering { get; init; }

    /// <summary>
    /// Set by an automatic start that found the graphics drawn by a software renderer (no GPU): later
    /// automatic starts draw on the processor. Cleared when the person picks a rendering choice again.
    /// </summary>
    public bool? NoGpuFound { get; init; }

    /// <summary>
    /// True: the log keeps everything (Debug, with exceptions' messages), to send to whoever helps;
    /// null or false: the small everyday log (warnings, and how connections went). Read once, at start
    /// (<c>AppLog</c>); <c>--log-level detailed</c> does the same for one run.
    /// </summary>
    public bool? DetailedLog { get; init; }

    /// <summary>The sidebar's width in pixels on a wide view, set by dragging its edge; null: the default (<c>SidebarWidths</c>).</summary>
    public double? SidebarWidth { get; init; }

    /// <summary>The sidebar hidden on a wide view (its button beside the search; the bar's menu button shows it again).</summary>
    public bool? SidebarHidden { get; init; }

    /// <summary>
    /// The one-time tips already shown on this device (design 19 §4 D, <c>Shell/Tips</c>'s words, frozen); null: none.
    /// A tip is never shown again once here.
    /// </summary>
    public List<string>? TipsSeen { get; init; }

    /// <summary>
    /// The *Get started* steps done on this device (design 19 §4 A, <c>Shell/GetStarted</c>'s words, frozen); null: none.
    /// </summary>
    public List<string>? GetStartedDone { get; init; }

    /// <summary>Terminals seen running, which step 2 waits to see again after a restart (<c>FlockDocument.NewId</c>); null: none yet.</summary>
    public List<string>? GetStartedTerminals { get; init; }

    /// <summary>*Don't show again* pressed on the *Get started* card; the palette brings it back. Null: shown.</summary>
    public bool? GetStartedHidden { get; init; }

    /// <summary>
    /// Usage readings of the agents' windows longer than a day, the last 25 hours' (<c>Terminals/UsagePace</c>,
    /// design 34): what the forecast's day of pace is taken from. Numbers and names only; null: none.
    /// </summary>
    public List<Terminals.UsageReading>? UsageReadings { get; init; }

    /// <summary>The sidebar's tree folded to its heading (computers or workspaces); null is open.</summary>
    public bool? SidebarTreeFolded { get; init; }

    /// <summary>The sidebar's agents folded to their heading; null is open.</summary>
    public bool? SidebarAgentsFolded { get; init; }

    /// <summary>
    /// The window opens on the Pasture rather than the panes (docs/design/20); null is no. A file from an
    /// older build may still hold <c>pastureOnTop</c> and <c>pasturePlace</c>, for the Pasture's own window
    /// that is gone (owner, 2026-12-01): they are ignored, and dropped at the next save.
    /// </summary>
    public bool? PastureAtStart { get; init; }

    /// <summary>The companion's brain by kind (design 29: <c>br5</c>, <c>agent.claude</c>); null is BR5.</summary>
    public string? CompanionBrain { get; init; }

    /// <summary>
    /// The companion's paths the person turned on (D28): brain kind → the destination they saw and the data
    /// classes it may carry (<c>Consent.DataClasses</c> as a number). A changed destination is asked again.
    /// </summary>
    public Dictionary<string, CompanionPathConsent>? CompanionPaths { get; init; }

    /// <summary>Alerts spoken while the window is not in front (F5, design 29 phase 5); null is off.</summary>
    public bool? SpeakAlerts { get; init; }

    /// <summary>Nothing of the companion's leaves this device (FR-14); null is off.</summary>
    public bool? CompanionLocalOnly { get; init; }

    /// <summary>The model server the person runs (BR3): its address (up to <c>/v1</c>) and model; null: none set.</summary>
    public CompanionServer? CompanionServer { get; init; }

    /// <summary>
    /// The provider reached with the person's own key (BR2): its address (up to <c>/v1</c> or the provider's
    /// OpenAI-compatible root) and model; null: none set. The key itself is never here, only in the secret store (NFR-7).
    /// </summary>
    public CompanionServer? CompanionKeyed { get; init; }

    /// <summary>The Pasture's field follows the seasons of <c>north</c> or <c>south</c> (<c>PastureLooks</c>); null: no seasons.</summary>
    public string? PastureSeasons { get; init; }

    /// <summary>The Pasture's shepherd wears this shirt, a dye's word (<c>PastureDyes.Shirts</c>); null: undyed.</summary>
    public string? PastureShirt { get; init; }

    /// <summary>The Pasture is quiet: no sheep ambles and nothing bleats; facts still show. Null is no.</summary>
    public bool? PastureQuiet { get; init; }

    /// <summary>A bleat when an agent comes to need the person while no Peguwire window is active; null is no (off by default).</summary>
    public bool? PastureBleat { get; init; }

    /// <summary>
    /// System notifications when an agent needs the person or a usage limit resets (docs/design/22 step
    /// 4, D15): true on, false off, null the head's default (<c>ISystemNotifications.OnByDefault</c>: off on
    /// a computer, on on a phone).
    /// </summary>
    public bool? Notifications { get; init; }

    /// <summary>Keep running while out of sight, so notifications still arrive (Android's foreground service, D15); null is no.</summary>
    public bool? KeepRunning { get; init; }

    /// <summary>Whether system notifications are on with these settings, given the head's default.</summary>
    public bool NotificationsOn(bool onByDefault) => Notifications ?? onByDefault;

    /// <summary>Shortcut overrides, action id → gesture (<c>ChordMap</c>); an empty value turns one off.</summary>
    public Dictionary<string, string> Chords { get; init; } = [];

    /// <summary>Cores reached through a command (<c>ssh box hc connect</c>), in the person's order.</summary>
    public List<Connection.ConnectionProfile> Connections { get; init; } = [];


    /// <summary>
    /// The computer whose workspace the window showed last (a <c>Machine</c> key, docs/design/16); null:
    /// this computer.
    /// </summary>
    public string? LastComputer { get; init; }

    /// <summary>
    /// Each computer's core id as last seen (by <c>Machine</c> key), so a pane showing a terminal on
    /// another computer finds that computer while it is away (docs/design/16, phase D).
    /// </summary>
    public Dictionary<string, string> CoreIds { get; init; } = [];

    /// <summary>
    /// The *Agents* window's project names, by <c>&lt;core id&gt;/&lt;project id&gt;</c> (design 25 Q1): a
    /// folder's last name where this computer's salt told which folder an id is, else what the person
    /// named it. Per device, as the ids are known here only; never a path.
    /// </summary>
    public Dictionary<string, string> ProjectNames { get; init; } = [];

    /// <summary>
    /// How the sidebar lists workspaces when the window shows several computers (docs/design/16):
    /// <see cref="SidebarLooks.ByComputer"/> (null) or <see cref="SidebarLooks.OneList"/>.
    /// </summary>
    public string? Sidebar { get; init; }

    /// <summary>This computer's badge: up to three letters or digits; null: "PC".</summary>
    public string? LocalBadge { get; init; }

    /// <summary>
    /// What this computer is called, in place of its core's name (the hostname): in its status line
    /// and in the pairing codes it gives, so other devices show it too. Null: the hostname.
    /// </summary>
    public string? LocalName { get; init; }

    /// <summary>The name this computer goes by: <see cref="LocalName"/>, else its hostname in lowercase.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string ComputerName => LocalName?.Trim() is { Length: > 0 } name ? name : Environment.MachineName.ToLowerInvariant();

    /// <summary>This computer's badge colour, 0–5; null: its own by default.</summary>
    public int? LocalAccent { get; init; }

    /// <summary>
    /// A phone's computers (scanned or pasted pairing links), in pairing order: each reached by the
    /// transport of its kind, its key in the phone's encrypted store, never here. Null on a computer, or a phone not paired yet.
    /// </summary>
    public List<Transport.PairedMachine>? Computers { get; init; }

    /// <summary>The id of the computer in use (one of <see cref="Computers"/>).</summary>
    public string? ActiveComputer { get; init; }

    /// <summary>
    /// Devices let in through Windows' <c>administrators_authorized_keys</c> (an administrator account):
    /// that file is readable only elevated, so the computer lists them from here. Null: none.
    /// </summary>
    public List<Transport.PairedDevice>? AdminDevices { get; init; }

    /// <summary>
    /// Devices let in through this computer's web gateway: each with the SHA-256 of its token, never
    /// the token, which leaves this computer only in the pairing link. Null: none.
    /// </summary>
    public List<Transport.TokenDevice>? WebDevices { get; init; }

    /// <summary>The port the web gateway listens on while a device is let in that way; null: the default.</summary>
    public int? WebGatewayPort { get; init; }

    /// <summary>
    /// The relay this computer waits on, as the person typed it (ADR-0019, step 3); null: none set up.
    /// Its key is in the secret store, never here.
    /// </summary>
    public string? RelayAddress { get; init; }

    /// <summary>This computer's room on its relay, made once at random; null until the first relay pairing.</summary>
    public string? RelayRoom { get; init; }

    /// <summary>Devices let in through the relay, each with the SHA-256 of its token, as <see cref="WebDevices"/>. Null: none.</summary>
    public List<Transport.TokenDevice>? RelayDevices { get; init; }

    /// <summary>
    /// This computer's id on its Remote Desktop channels (ADR-0019, step 4), made once at random; null
    /// until the first Remote Desktop pairing. A device finds this computer's channels by it.
    /// </summary>
    public string? RdpComputer { get; init; }

    /// <summary>Devices let in through Remote Desktop, each with the SHA-256 of its token, as <see cref="WebDevices"/>. Null: none.</summary>
    public List<Transport.TokenDevice>? RdpDevices { get; init; }

    /// <summary>The profile called <paramref name="name"/> (case-insensitive), if any.</summary>
    public Connection.ConnectionProfile? FindConnection(string? name) =>
        name is null ? null : Connections.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>The sidebar's two looks with several computers (settings <c>sidebar</c>).</summary>
public static class SidebarLooks
{
    /// <summary>A node per computer, its workspaces under it (the default).</summary>
    public const string ByComputer = "computers";

    /// <summary>Every computer's workspaces in one list, each with its computer's badge.</summary>
    public const string OneList = "unified";
}

/// <summary>The app themes the settings and the tab bar's theme menu offer.</summary>
public static class Themes
{
    public const string System = "system";
    public const string Light = "light";
    public const string Dark = "dark";

    /// <summary>The theme's high-contrast variant: white on black, every line and glyph at full strength.</summary>
    public const string HighContrast = "high-contrast";

    /// <summary>In menu order.</summary>
    public static IReadOnlyList<string> All { get; } = [System, Light, Dark, HighContrast];

    /// <summary>A stored word as one of <see cref="All"/>: missing or unknown (a newer Peguwire's) is dark.</summary>
    public static string Normalize(string? theme) => theme is { } t && All.Contains(t) ? t : Dark;
}

/// <summary>A workspace and one of its tabs, by id.</summary>
public sealed record LastView(string? Workspace, string? Tab);

/// <summary>An agent started from its template on one computer: which (its reporting name), its options and folder.</summary>
public sealed record AgentStartMemory(string Agent, string? Options, string? Folder);

/// <summary>A companion path the person turned on: the destination they saw, and the data classes it may carry.</summary>
public sealed record CompanionPathConsent(string Destination, int Classes);

/// <summary>A model server (BR3): where it is and which model it runs. No key: a key goes only to BR2, from the secret store.</summary>
public sealed record CompanionServer(string Address, string Model);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;

/// <summary>
/// Where the settings text lives: a file on a computer or phone, the site's storage in a browser
/// (whose file system is in memory and gone on reload).
/// </summary>
public interface ISettingsMedium
{
    /// <summary>The saved text; null when nothing is saved yet. Throws <see cref="IOException"/> when it can't be read now.</summary>
    string? Read();

    /// <summary>Replaces the saved text. Throws <see cref="IOException"/> when it can't be written now.</summary>
    void Write(string text);

    /// <summary>
    /// Keeps a copy of the saved text, which could not be read as settings, before the next save
    /// writes the defaults over it, and says what happened and where the copy is.
    /// </summary>
    string KeepUnreadable();
}

/// <summary>Settings in a JSON file (<c>%AppData%\Peguwire\settings.json</c> or a path given to it).</summary>
public sealed class FileSettingsMedium(string path) : ISettingsMedium
{
    /// <summary>The file.</summary>
    public string Path => path;

    public string? Read() => File.Exists(path) ? File.ReadAllText(path) : null;

    public void Write(string text)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, path, overwrite: true);
    }

    public string KeepUnreadable()
    {
        var copy = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!,
            $"{System.IO.Path.GetFileNameWithoutExtension(path)}.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}{System.IO.Path.GetExtension(path)}");
        try
        {
            File.Copy(path, copy, overwrite: false);
            return $"The settings file could not be read, so Peguwire uses its defaults. It was kept as {System.IO.Path.GetFileName(copy)}, in {System.IO.Path.GetDirectoryName(copy)}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"The settings file could not be read, so Peguwire uses its defaults ({path}).";
        }
    }
}

/// <summary>Reads and writes <see cref="AppSettings"/> as JSON through an <see cref="ISettingsMedium"/> (by default the app-data folder, <c>Peguwire</c>, frozen once published).</summary>
public sealed class SettingsStore
{
    readonly ISettingsMedium _medium;
    readonly Lock _gate = new();
    AppSettings? _current;

    /// <summary>The store in <c>%AppData%\Peguwire</c> (or the OS's equivalent).</summary>
    public SettingsStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Peguwire", "settings.json")) { }

    /// <summary>A store in the file at <paramref name="path"/>.</summary>
    public SettingsStore(string path) : this(new FileSettingsMedium(path)) { }

    /// <summary>A store in <paramref name="medium"/> (the browser's site storage).</summary>
    public SettingsStore(ISettingsMedium medium) => _medium = medium;

    /// <summary>The folder the settings file is in, where this run keeps its other files; null where they are not in a file (a page).</summary>
    public string? Folder => _medium is FileSettingsMedium file ? Path.GetDirectoryName(Path.GetFullPath(file.Path)) : null;

    /// <summary>The settings; defaults when nothing is saved or it is unreadable.</summary>
    public AppSettings Current
    {
        get
        {
            lock (_gate)
                return _current ??= Load();
        }
    }

    /// <summary>
    /// Applies <paramref name="change"/> to the settings as saved now and writes them back: each window
    /// is its own process (one per core), so another may have written since this one read them. A
    /// failed write keeps the change in memory, and until a write succeeds again every change builds on
    /// memory, not on the file: the file no longer holds what this window changed, and reading it back
    /// would drop those changes one by one (a relay set up, then lost when its first device was let in).
    /// The first failure sets <see cref="Problem"/>; the next good write clears it.
    /// </summary>
    public void Update(Func<AppSettings, AppSettings> change)
    {
        string? problem;
        lock (_gate)
        {
            _current = change((_unsaved ? _current : null) ?? TryLoad() ?? _current ?? new AppSettings());
            problem = Problem;
            try
            {
                _medium.Write(JsonSerializer.Serialize(_current, SettingsJsonContext.Default.AppSettings));
                if (_unsaved)
                {
                    _unsaved = false;
                    Problem = null;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (!_unsaved)
                    Problem = Fmt(Tr.Settings_NotSaved, e.Message);
                _unsaved = true;
            }

            if (Problem == problem)
                return;
        }

        ProblemChanged?.Invoke();
    }

    /// <summary>The last write failed: <see cref="_current"/> holds changes the medium does not.</summary>
    bool _unsaved;

    /// <summary><see cref="Problem"/> changed after a write (on the thread that changed the settings).</summary>
    public event Action? ProblemChanged;

    AppSettings Load() => TryLoad() ?? new AppSettings();

    /// <summary>The saved settings; defaults when nothing is saved; null when they can't be read now.</summary>
    AppSettings? TryLoad()
    {
        try
        {
            if (_medium.Read() is not { } text)
                return new AppSettings();
            // A file from an older build lacks newer keys, which then read as null, not as their defaults.
            if (JsonSerializer.Deserialize(text, SettingsJsonContext.Default.AppSettings) is { } read)
                return read with { LastViewByCore = read.LastViewByCore ?? [], Chords = read.Chords ?? [], Connections = read.Connections ?? [], CoreIds = read.CoreIds ?? [], ProjectNames = read.ProjectNames ?? [] };
        }
        catch (JsonException)
        {
            // Not a passing lock but text that will never read: keep it before the next save writes
            // the defaults over it (the window saves its view often), and say so once.
            Problem ??= _medium.KeepUnreadable();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        return null;
    }

    /// <summary>
    /// Set when the saved text could not be read as settings (what happened and where its copy is; the
    /// app runs on defaults meanwhile), or when changes could not be saved (they last until the app
    /// closes). Null when all is well.
    /// </summary>
    public string? Problem { get; private set; }
}
