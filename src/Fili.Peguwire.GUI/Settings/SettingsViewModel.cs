using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using Fili.Peguwire.Shell;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Settings;

/// <summary>One shortcut row: the action and its gesture (blank: off).</summary>
public sealed partial class ChordRowViewModel(ChordAction action, string text, bool mac) : ObservableObject
{
    public string Id => action.Id;
    public string Title => action.Title;
    public string Default => action.DefaultFor(mac);
    /// <summary>What a screen reader says for this row's reset button: which shortcut it resets.</summary>
    public string ResetName => Fmt(Tr.Settings_ResetShortcut, action.Title);

    [ObservableProperty] private string _text = text;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _hasError;

    [RelayCommand]
    private void Reset() => Text = Default;

    internal void SetError(string? error) => (Error, HasError) = (error ?? "", error is not null);
}

/// <summary>
/// One saved connection: a name, the command that reaches that core, and its computer's badge (short
/// name and colour; blank and automatic: its initials on its own colour). A computer joined by a
/// pairing code (<paramref name="paired"/>, docs/design/17) has no command: where it is shows instead,
/// read-only, and Remove forgets it and its key when saved.
/// </summary>
public sealed partial class ConnectionRowViewModel(string name, string command, string? badge, int? accent, Action<ConnectionRowViewModel> remove,
    Transport.PairedMachine? paired = null, bool? linked = null) : ObservableObject
{
    [ObservableProperty] private string _name = name;

    readonly string _openedName = name;

    /// <summary>Its link stays confirmed only under the name it was linked by: a rename forgets the link.</summary>
    public bool? Linked(string savedName) => linked == true && string.Equals(savedName, _openedName, StringComparison.Ordinal) ? true : null;
    [ObservableProperty] private string _command = paired is { } p ? Fmt(Tr.Settings_PairedReach, p.Reach) : command;

    /// <summary>The pairing a joined computer is reached by; null for a typed command.</summary>
    public Transport.PairedMachine? Paired => paired;

    /// <summary>Joined by a code: the command box only says where it is.</summary>
    public bool IsPaired => paired is not null;
    [ObservableProperty] private string _badge = badge ?? "";
    [ObservableProperty] private AccentChoice _accent = AccentChoice.Of(accent);
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _hasError;

    /// <summary>Every colour a badge may take, automatic first.</summary>
    public IReadOnlyList<AccentChoice> AccentChoices => AccentChoice.All;

    [RelayCommand]
    private void Remove() => remove(this);

    internal void SetError(string? error) => (Error, HasError) = (error ?? "", error is not null);
}

/// <summary>
/// The settings window: theme, terminal font, hc path, connections and shortcuts. Everything is local to this device
/// (<c>%AppData%\Peguwire</c>); nothing here is stored in the core.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    public const double MinFontSize = 6, MaxFontSize = 48;

    readonly AppSettings _original;
    readonly Action<AppSettings> _save;

    readonly bool _mac;

    /// <summary>The companion's chords when this run has no companion: not shown, but kept as stored and still taken.</summary>
    readonly IReadOnlyList<ChordAction> _hiddenChords;

    /// <summary>
    /// Settings › Agents (docs/design/22 §L step 3): setting each computer's agents up to report.
    /// Null where the app carries no reporter (a phone, a page): the tab is not shown then.
    /// </summary>
    public AgentSetup.AgentSetupViewModel? AgentSetup { get; init; }

    public bool HasAgentSetup => AgentSetup is not null;

    /// <summary>
    /// The system's notifications (docs/design/22 step 4, D15); null where the head has none: the section
    /// is not shown then and the stored choice is kept.
    /// </summary>
    public Common.ISystemNotifications? Notifier => _notifier;

    readonly Common.ISystemNotifications? _notifier;

    public bool HasNotifications => _notifier is not null;

    public bool CanKeepRunning => _notifier?.CanKeepRunning == true;

    /// <summary>Tell the person through the system when an agent needs them or a usage limit resets.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NotifyBlocked))] private bool _notify;

    /// <summary>Notifications are on here but the system shows none of them (Android: the permission refused).</summary>
    public bool NotifyBlocked => Notify && _notifier?.Blocked == true;

    /// <summary>Opens the system's settings for the app's notifications, where the person turns them back on.</summary>
    [RelayCommand]
    void OpenNotificationSettings() => _notifier?.OpenSystemSettings();

    /// <summary>Keep running while out of sight (Android).</summary>
    [ObservableProperty] private bool _keepRunning;

    /// <summary>The companion, whose page acts at once, not on Save; null where there is none, and then no page.</summary>
    public Companion.CompanionViewModel? Companion { get; init; }

    public bool HasCompanion => Companion is not null;

    /// <summary>Open at the companion's page (its panel's button) rather than the first.</summary>
    public bool AtCompanion { get; init; }

    /// <summary>
    /// This run's always-on log (docs/design/26; the desktop and Android); null where there is none (a page, a
    /// <c>--log</c> run): the Log section is not shown then and the stored choice is kept.
    /// </summary>
    public RunLog? Log { get; init; }

    public bool HasLog => Log is not null;

    /// <summary>Builds what *Copy diagnostics* copies; null where there is no log.</summary>
    public Func<string>? Diagnostics { get; init; }

    /// <summary>A detailed log, from now on (the run's log follows on Save).</summary>
    [ObservableProperty] private bool _detailedLog;

    /// <summary>What the log holds, or that this run's is detailed whatever the box says.</summary>
    public string LogNote => Log is { Forced: true } ? Tr.Settings_LogForced : Tr.Settings_LogNote;

    /// <param name="mac">macOS shortcut rules and defaults; null: this machine's.</param>
    /// <param name="onComputer">False on a phone or in a browser: the hc, connections and updates sections are hidden (their values are kept).</param>
    /// <param name="notifier">The system's notifications; null where the head has none.</param>
    /// <param name="keyboard">A keyboard is the usual way in, so the shortcuts page shows; null: this platform's (<see cref="Common.PlatformDefaults.HasKeyboard"/>).</param>
    public SettingsViewModel(AppSettings current, Action<AppSettings> save, bool? mac = null, bool onComputer = true,
        Common.ISystemNotifications? notifier = null, bool companion = false, bool? keyboard = null)
    {
        OnComputer = onComputer;
        HasKeyboard = keyboard ?? Common.PlatformDefaults.HasKeyboard;
        _notifier = notifier;
        _notify = notifier is not null && current.NotificationsOn(notifier.OnByDefault);
        _keepRunning = current.KeepRunning == true;
        _detailedLog = current.DetailedLog == true;
        _original = current;
        _save = save;
        _mac = mac ?? Common.PlatformDefaults.IsMac;
        _theme = Themes.Normalize(current.Theme);
        LanguageChoices =
        [
            new LanguageChoice(null, Localization.Localizer.Instance.Current.Settings_LanguageSystem),
            .. Localization.Localizer.Instance.Available.Select(l => new LanguageChoice(l.Iso6392, l.DisplayName, l.FlagCountry)),
        ];
        _language = LanguageChoices.FirstOrDefault(c => c.Code == current.Language) ?? LanguageChoices[0];
        _fontFace = current.FontFace ?? "";
        _fontSize = (decimal?)current.FontSize;
        _hcPath = current.HcPath ?? "";
        _checkForUpdates = current.CheckForUpdates != false;
        _pastureAtStart = current.PastureAtStart == true;
        _pastureQuiet = current.PastureQuiet == true;
        _pastureBleat = current.PastureBleat == true;
        SeasonChoices =
        [
            new SeasonChoice(null, Tr.Settings_SeasonsOff),
            new SeasonChoice(Pasture.PastureLooks.North, Tr.Settings_SeasonsNorth),
            new SeasonChoice(Pasture.PastureLooks.South, Tr.Settings_SeasonsSouth),
        ];
        _pastureSeasons = SeasonChoices.FirstOrDefault(c => c.Value == current.PastureSeasons) ?? SeasonChoices[0];
        ShirtChoices = ShirtChoice.All;
        _pastureShirt = ShirtChoices.FirstOrDefault(c => c.Value == current.PastureShirt) ?? ShirtChoices[0];
        RenderingChoices =
        [
            new RenderingChoice(null, Tr.Settings_RenderingAuto),
            new RenderingChoice(false, Tr.Settings_RenderingGpu),
            new RenderingChoice(true, Tr.Settings_RenderingCpu),
        ];
        _rendering = RenderingChoices.First(c => c.Value == current.SoftwareRendering);
        MotionChoices =
        [
            new MotionChoice(null, Tr.Settings_MotionSystem),
            new MotionChoice(true, Tr.Settings_MotionOn),
            new MotionChoice(false, Tr.Settings_MotionOff),
        ];
        _motion = MotionChoices.First(c => c.Value == current.Motion);
        MotionNote = MotionNoteFor(OperatingSystem.IsWindows(), OperatingSystem.IsLinux(), OperatingSystem.IsAndroid());
        _hiddenChords = [.. ChordMap.Actions.Where(a => !companion && ChordMap.IsCompanion(a.Id))];
        foreach (var action in ChordMap.Actions.Where(a => companion || !ChordMap.IsCompanion(a.Id)))
            Chords.Add(new ChordRowViewModel(action, current.Chords.TryGetValue(action.Id, out var text) ? text : action.DefaultFor(_mac), _mac));
        foreach (var c in current.Connections)
            Connections.Add(NewRow(c.Name, c.Command, c.Badge, c.Accent, c.Paired, c.Linked));
        _localBadge = current.LocalBadge ?? "";
        _localAccent = AccentChoice.Of(current.LocalAccent);
        _localName = current.LocalName ?? "";
        SidebarChoices =
        [
            new SidebarChoice(SidebarLooks.ByComputer, Tr.Settings_SidebarByComputer),
            new SidebarChoice(SidebarLooks.OneList, Tr.Settings_SidebarOneList),
        ];
        _sidebar = SidebarChoices.FirstOrDefault(c => c.Value == current.Sidebar) ?? SidebarChoices[0];
    }

    /// <summary>Whether this runs on a computer, which has a local hc, connection commands and self-update.</summary>
    public bool OnComputer { get; }

    /// <summary>Whether a keyboard is the usual way in, so the shortcuts page shows (its values are kept either way).</summary>
    public bool HasKeyboard { get; }

    /// <summary>What this machine's own core is called beside the connections.</summary>
    public static string ThisMachine => Tr.Settings_ThisMachine;

    /// <summary>Saved connections, in order.</summary>
    public ObservableCollection<ConnectionRowViewModel> Connections { get; } = [];

    ConnectionRowViewModel NewRow(string name, string command, string? badge = null, int? accent = null, Transport.PairedMachine? paired = null, bool? linked = null) =>
        new(name, command, badge, accent, row => Connections.Remove(row), paired, linked);

    [RelayCommand]
    private void AddConnection() => Connections.Add(NewRow("", ""));

    /// <summary>This computer's badge ("PC" when blank) and colour.</summary>
    [ObservableProperty] private string _localBadge;
    [ObservableProperty] private AccentChoice _localAccent;
    [ObservableProperty] private string _localBadgeError = "";
    [ObservableProperty] private bool _hasLocalBadgeError;

    /// <summary>What this computer is called in place of its hostname (blank: the hostname), here and in the codes it gives.</summary>
    [ObservableProperty] private string _localName;

    /// <summary>Every colour a badge may take, automatic first.</summary>
    public IReadOnlyList<AccentChoice> AccentChoices => AccentChoice.All;

    /// <summary>The sidebar with several computers: a node per computer, or one list of workspaces.</summary>
    public IReadOnlyList<SidebarChoice> SidebarChoices { get; }

    [ObservableProperty] private SidebarChoice _sidebar;

    /// <summary>Null when <paramref name="badge"/> is blank or up to three letters or digits; else what is wrong.</summary>
    internal static string? CheckBadge(string badge) =>
        badge.Trim() is var b && (b.Length == 0 || (b.Length <= 3 && b.All(char.IsLetterOrDigit))) ? null : Tr.Settings_BadgeShape;

    public IReadOnlyList<string> ThemeChoices => Themes.All;

    /// <summary>The system's language first, then every language by its own name.</summary>
    public IReadOnlyList<LanguageChoice> LanguageChoices { get; }

    [ObservableProperty] private LanguageChoice _language;

    [ObservableProperty] private string _theme;
    [ObservableProperty] private string _fontFace;
    /// <summary>Points; null: the control's default.</summary>
    [ObservableProperty] private decimal? _fontSize;
    [ObservableProperty] private string _hcPath;
    [ObservableProperty] private bool _checkForUpdates;
    /// <summary>The window opens on the Pasture rather than the panes (docs/design/20).</summary>
    [ObservableProperty] private bool _pastureAtStart;
    /// <summary>The Pasture is quiet: no ambling, no bleat.</summary>
    [ObservableProperty] private bool _pastureQuiet;
    /// <summary>A bleat when an agent comes to need the person while Peguwire is out of sight.</summary>
    [ObservableProperty] private bool _pastureBleat;
    /// <summary>Whose seasons the Pasture's field follows, if any.</summary>
    [ObservableProperty] private SeasonChoice _pastureSeasons;

    /// <summary>No seasons, or the north's or the south's.</summary>
    public IReadOnlyList<SeasonChoice> SeasonChoices { get; }
    /// <summary>The shepherd's shirt: undyed or a colour.</summary>
    public IReadOnlyList<ShirtChoice> ShirtChoices { get; }
    /// <summary>What the Pasture's shepherd wears, on this device.</summary>
    [ObservableProperty] private ShirtChoice _pastureShirt;
    /// <summary>Automatic, the graphics card or the processor; applies at the next start.</summary>
    [ObservableProperty] private RenderingChoice _rendering;

    /// <summary>Automatic first, then the graphics card, then the processor.</summary>
    public IReadOnlyList<RenderingChoice> RenderingChoices { get; }

    /// <summary>Moving state icons: as the system says, on, or off; applies when saved.</summary>
    [ObservableProperty] private MotionChoice _motion;

    /// <summary>As the system says first, then on, then off.</summary>
    public IReadOnlyList<MotionChoice> MotionChoices { get; }

    /// <summary>What moves, and what <i>As the system says</i> follows on this OS.</summary>
    public string MotionNote { get; }

    /// <summary>
    /// The note for an OS: the system's setting is read on Windows (Animation effects), Linux (the
    /// desktop's switch) and Android (Remove animations; <see cref="Common.PlatformDefaults.SystemAllowsMotion"/>);
    /// elsewhere (macOS, iOS, a browser) it is not, and the note says so rather than name a setting that does nothing.
    /// </summary>
    internal static string MotionNoteFor(bool windows, bool linux, bool android = false) =>
        $"{Tr.Settings_MotionNote} {(windows ? Tr.Settings_MotionFollowsWindows : linux ? Tr.Settings_MotionFollowsLinux : android ? Tr.Settings_MotionFollowsAndroid : Tr.Settings_MotionNotRead)}";

    /// <summary>What automatic does on this computer: "no graphics card found" once a start found none.</summary>
    public string RenderingNote => _original.NoGpuFound == true && _original.SoftwareRendering is null
        ? $"{Tr.Settings_RenderingNote} {Tr.Settings_RenderingNoGpu}"
        : Tr.Settings_RenderingNote;
    [ObservableProperty] private string _hcPathError = "";
    [ObservableProperty] private bool _hasHcPathError;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _hasError;

    /// <summary>Every shortcut, in <see cref="ChordMap.Actions"/> order.</summary>
    public ObservableCollection<ChordRowViewModel> Chords { get; } = [];

    /// <summary>Raised when the window should close.</summary>
    public event Action? Closed;

    /// <summary>Checks every field; the settings to store, or null with the errors shown.</summary>
    public AppSettings? Build()
    {
        var ok = true;
        var taken = new Dictionary<string, string>();
        var chords = new Dictionary<string, string>();
        foreach (var hidden in _hiddenChords)
        {
            // A run without the companion neither drops its chords nor lets another action take them.
            var stored = _original.Chords.TryGetValue(hidden.Id, out var kept) ? kept : null;
            if (stored is not null)
                chords[hidden.Id] = stored;
            if ((stored ?? hidden.DefaultFor(_mac)) is { Length: > 0 } text && ChordMap.Validate(text, out _, _mac) is { } gesture)
                taken[ChordMap.Format(gesture, _mac)] = hidden.Title;
        }
        foreach (var row in Chords)
        {
            var text = row.Text.Trim();
            string? error = null;
            if (text.Length == 0)
            {
                chords[row.Id] = ""; // off
            }
            else if (ChordMap.Validate(text, out error, _mac) is { } gesture)
            {
                var written = ChordMap.Format(gesture, _mac);
                if (taken.TryGetValue(written, out var other))
                    error = Fmt(Tr.Settings_UsedBy, other);
                else
                {
                    taken[written] = row.Title;
                    if (written != ChordMap.Format(Avalonia.Input.KeyGesture.Parse(row.Default), _mac))
                        chords[row.Id] = written;
                }
            }

            row.SetError(error);
            ok &= error is null;
        }

        var connections = new List<Connection.ConnectionProfile>();
        foreach (var row in Connections)
        {
            var name = row.Name.Trim();
            var command = row.IsPaired ? "" : row.Command.Trim();
            string? error = null;
            if (name.Length == 0)
                error = Tr.Settings_GiveName;
            else if (name.Length > 32)
                error = Tr.Settings_NameTooLong;
            else if (name.Equals(ThisMachine, StringComparison.OrdinalIgnoreCase) || connections.Any(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                error = Tr.Settings_NameTaken;
            else if (!row.IsPaired && Connection.CommandLine.Split(command) is null)
                error = command.Length == 0 ? Tr.Settings_GiveCommand : Tr.Settings_QuoteOpen;
            else
                error = CheckBadge(row.Badge);
            row.SetError(error);
            ok &= error is null;
            if (error is null)
                connections.Add(new Connection.ConnectionProfile(name, command) { Badge = Blank(row.Badge), Accent = row.Accent.Value, Paired = row.Paired, Linked = row.Linked(name) });
        }

        var localError = CheckBadge(LocalBadge);
        (LocalBadgeError, HasLocalBadgeError) = (localError ?? "", localError is not null);
        ok &= localError is null;

        var hcPath = HcPath.Trim().Trim('"');
        var hcError = hcPath.Length > 0 && !File.Exists(hcPath) ? Tr.Common_NoFile : null;
        (HcPathError, HasHcPathError) = (hcError ?? "", hcError is not null);
        ok &= hcError is null;

        if (FontSize is { } size && (size < (decimal)MinFontSize || size > (decimal)MaxFontSize))
        {
            (Error, HasError) = (Fmt(Tr.Settings_FontRange, MinFontSize, MaxFontSize), true);
            return null;
        }

        (Error, HasError) = ok ? ("", false) : (Tr.Settings_NeedsLook, true);
        if (!ok)
            return null;

        return _original with
        {
            Theme = Theme,
            Motion = Motion.Value,
            Language = Language.Code,
            FontFace = FontFace.Trim() is { Length: > 0 } face ? face : null,
            FontSize = FontSize is { } s ? (double)s : null,
            HcPath = hcPath.Length > 0 ? hcPath : null,
            CheckForUpdates = CheckForUpdates ? null : false,
            PastureAtStart = PastureAtStart ? true : null,
            PastureSeasons = PastureSeasons.Value,
            PastureShirt = PastureShirt.Value,
            PastureQuiet = PastureQuiet ? true : null,
            PastureBleat = PastureBleat ? true : null,
            // The head's default is stored as no choice, so a later default follows; no notifier keeps what was stored.
            Notifications = _notifier is null ? _original.Notifications : Notify == _notifier.OnByDefault ? null : Notify,
            KeepRunning = CanKeepRunning ? (KeepRunning ? true : null) : _original.KeepRunning,
            DetailedLog = HasLog ? (DetailedLog ? true : null) : _original.DetailedLog,
            SoftwareRendering = Rendering.Value,
            // A choice made again (Automatic included) checks the computer again at the next start.
            NoGpuFound = Rendering.Value == _original.SoftwareRendering ? _original.NoGpuFound : null,
            Chords = chords,
            Connections = connections,
            Sidebar = Sidebar.Value == SidebarLooks.ByComputer ? null : Sidebar.Value,
            LocalBadge = Blank(LocalBadge),
            LocalAccent = LocalAccent.Value,
            LocalName = Blank(LocalName),
        };
    }

    static string? Blank(string text) => text.Trim() is { Length: > 0 } t ? t.ToUpperInvariant() : null;

    /// <summary>True when the hc path differs from the one this run started with: it applies at the next start.</summary>
    public bool HcPathNeedsRestart => (HcPath.Trim().Trim('"') is { Length: > 0 } p ? p : null) != _original.HcPath;

    [RelayCommand]
    private void Save()
    {
        if (Build() is not { } settings)
            return;
        _save(settings);
        Closed?.Invoke();
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke();
}

/// <summary>
/// A language in the picker: its ISO 639-2 code (null: the system's), its name in itself, and its flag's country
/// (null for the system's, shown with a glyph instead).
/// </summary>
public sealed record LanguageChoice(string? Code, string Name, string? FlagCountry = null)
{
    public bool HasFlag => FlagCountry is not null;
}

/// <summary>A rendering choice in the picker: null automatic, false the graphics card, true the processor.</summary>
public sealed record RenderingChoice(bool? Value, string Name);

/// <summary>A motion choice in the picker: null as the system says, true on, false off.</summary>
public sealed record MotionChoice(bool? Value, string Name);

/// <summary>The Pasture's seasons in the picker: null none, else the hemisphere's word (<c>PastureLooks</c>).</summary>
public sealed record SeasonChoice(string? Value, string Name);

/// <summary>The shepherd's shirt in the picker: null undyed, else a dye's word (<c>PastureDyes.Shirts</c>).</summary>
public sealed record ShirtChoice(string? Value, string Name)
{
    /// <summary>Every shirt, undyed first, in the language shown now.</summary>
    public static IReadOnlyList<ShirtChoice> All =>
    [
        new(null, Tr.Settings_ShirtUndyed), new("blue", Tr.Settings_ShirtBlue), new("red", Tr.Settings_ShirtRed),
        new("green", Tr.Settings_ShirtGreen), new("brown", Tr.Settings_ShirtBrown),
    ];
}

/// <summary>A sidebar look in the picker (<see cref="SidebarLooks"/>) and its name.</summary>
public sealed record SidebarChoice(string Value, string Name);

/// <summary>A badge colour in the picker: 0-5 (null: automatic) and its name, for screen readers too.</summary>
public sealed record AccentChoice(int? Value, string Name)
{
    /// <summary>Automatic, then each colour.</summary>
    public static IReadOnlyList<AccentChoice> All =>
        [new(null, Tr.Settings_ColourAuto), .. Enumerable.Range(0, Connection.MachineBadge.Accents).Select(i => new AccentChoice(i, Fmt(Tr.Settings_ColourN, i + 1)))];

    /// <summary>The choice for a stored colour; automatic when none or out of range.</summary>
    public static AccentChoice Of(int? value) => All.FirstOrDefault(c => c.Value == value) ?? All[0];
}
