using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using Fili.Peguwire.Settings;
using HerdrNet;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Connection;

/// <summary>The connection footer and, when something is wrong, the banner with its one action.</summary>
public sealed partial class ConnectionViewModel : ObservableObject
{
    /// <summary>Where Herdr Core's install instructions are (its README). Peguwire never installs it (ADR-0003).</summary>
    public const string InstallPage = "https://github.com/herdrdev/herdr-core";

    readonly ConnectionSupervisor _supervisor;
    readonly HerdrOptions _options;
    readonly SettingsStore _settings;
    readonly ConnectionProfile? _profile;
    readonly SshQuestions? _questions;

    /// <param name="options">The supervisor's own options: it reads <see cref="HerdrOptions.HcPath"/> on every attempt.</param>
    /// <param name="browser">Whether this is the browser head (null: ask the platform), which pastes a code rather than scanning one.</param>
    public ConnectionViewModel(ConnectionSupervisor supervisor, IOptions<HerdrOptions> options, SettingsStore settings, IUiDispatcher ui,
        ActiveConnection? active = null, CoreAccess? access = null, Pairing.IComputerPairing? pairing = null,
        SshQuestions? questions = null, bool? browser = null, ICoreLockout? lockout = null)
    {
        _supervisor = supervisor;
        _lockout = lockout;
        _browser = browser ?? OperatingSystem.IsBrowser();
        _questions = questions;
        _unavailable = access?.Unavailable;
        _pairing = pairing;
        if (pairing is not null)
            pairing.Changed += () => Show(supervisor.StateDetails);
        _options = options.Value;
        _settings = settings;
        _profile = active?.Profile;
        supervisor.StateChanged += change => ui.Post(() => Show(change));
        Show(supervisor.StateDetails);
    }

    /// <summary>No core answers and no hc was found: the banner offers install instructions and a file picker.</summary>
    [ObservableProperty] private bool _isNotInstalled;

    /// <summary>
    /// Uses the hc the person picked: kept in the settings and tried at once. Null when taken; else why
    /// not. Finding hc can still start nothing: only <c>hc connect</c> before a first connection may
    /// start a core, as on any start (ADR-0009).
    /// </summary>
    public string? UseHc(string path)
    {
        path = path.Trim().Trim('"');
        if (!File.Exists(path))
            return Tr.Common_NoFile;
        // The names the SDK's own search accepts.
        if (Path.GetFileNameWithoutExtension(path).ToLowerInvariant() is not ("hc" or "herdr-core"))
            return Tr.Conn_NotHc;
        _options.HcPath = path;
        _settings.Update(s => s with { HcPath = path });
        _supervisor.RetryNow();
        return null;
    }

    [ObservableProperty] private string _footer = "";
    [ObservableProperty] private string _banner = "";
    [ObservableProperty] private bool _hasBanner;
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private string _actionText = Tr.Conn_Retry;

    /// <summary>The connected core's programs stop when its user's last login ends (<see cref="LogoutNotes"/>); empty otherwise.</summary>
    [ObservableProperty] private string _logoutNote = "";

    /// <summary>The banner button's icon; <see cref="ActionText"/> is its tooltip and accessible name.</summary>
    [ObservableProperty] private Material.Icons.MaterialIconKind _actionIcon = Material.Icons.MaterialIconKind.Refresh;

    /// <summary>The banner's button: hidden where no attempt can succeed (<see cref="CoreAccess"/>).</summary>
    [ObservableProperty] private bool _hasAction = true;
    bool _mayStart;
    readonly string? _unavailable;
    readonly Pairing.IComputerPairing? _pairing;
    readonly bool _browser;

    /// <summary>The banner's button asks to pair (a phone with no computer yet): the view opens the dialog.</summary>
    public event Action? PairRequested;

    /// <summary>
    /// The button asks to connect a computer the person disconnected (<see cref="ConnectionProfile.Off"/>): the registry
    /// connects it again (<see cref="MachineRegistry.Turn"/>).
    /// </summary>
    public event Action? ConnectRequested;

    /// <summary>
    /// Whether there is a core to reach at all: false where this platform cannot reach one, and on a
    /// phone or a page paired with no computer, which has no core of its own (<see cref="CoreAccess.OnComputer"/>).
    /// </summary>
    public bool HasCore => _unavailable is null && _pairing is not { Machine: null };

    /// <summary>A phone or a page paired with no computer: <see cref="RetryCommand"/> asks to pair (D107's hint).</summary>
    public bool CanPair => _pairing is { Machine: null };

    /// <summary>The paired computer's name on a phone or a page; null elsewhere, or with none paired.</summary>
    public string? PairedName => _pairing?.Machine?.Name;

    readonly ICoreLockout? _lockout;

    /// <summary>
    /// This computer's core runs elevated and turns this window away (<see cref="ICoreLockout"/>): the
    /// banner's button asks to restart it here, which the view confirms first.
    /// </summary>
    [ObservableProperty] private bool _isLockedOut;

    /// <summary>The banner's button asks to restart a locked-out core here: the view confirms, then calls <see cref="RestartHereAsync"/>.</summary>
    public event Action? RestartHereRequested;

    /// <summary>
    /// Restarts this computer's core as this user, once the person confirmed (ADR-0022), and connects to
    /// the new one. Null when done; else why not, in words.
    /// </summary>
    public async Task<string?> RestartHereAsync()
    {
        if (_lockout is null)
            return null;
        try
        {
            await _lockout.RestartHereAsync(_options.Session);
        }
        catch (InvalidOperationException e)
        {
            return e.Message;
        }
        finally
        {
            // Whatever happened, look again now: a core that did stop and start is there to connect to.
            _supervisor.RetryNow(startCore: true);
        }

        return null;
    }

    /// <summary>
    /// Skips the wait and connects now. When the core was stopped, or a command's line dropped, that
    /// attempt may start Herdr Core: the person asked, and the banner said so.
    /// </summary>
    [RelayCommand]
    private void Retry()
    {
        if (_pairing is { Machine: null })
        {
            PairRequested?.Invoke();
            return;
        }

        if (IsLockedOut)
        {
            RestartHereRequested?.Invoke();
            return;
        }

        if (_profile?.Off == true)
        {
            ConnectRequested?.Invoke();
            return;
        }

        // The person asks again: a question about this connection they declined is shown again, and a
        // computer that turned this device away is dialled again.
        if (_profile is { } profile)
            _questions?.Reset(profile.Name);
        Transport.Carriers.Find<Transport.IRefusingCarrier>(_options.Carrier)?.AllowAgain();
        _supervisor.RetryNow(startCore: _mayStart);
    }

    /// <summary>
    /// The connected core's name as shown: this computer's own goes by the name the person gave it
    /// (settings <c>LocalName</c>) when there is one; another computer's core by its own.
    /// </summary>
    string CoreName(string reported) => ShownCoreName(reported, _settings.Current.LocalName, thisComputer: _profile is null && _pairing is null);

    internal static string ShownCoreName(string reported, string? localName, bool thisComputer) =>
        thisComputer && localName?.Trim() is { Length: > 0 } name ? name : reported;

    /// <summary>Says the current state again (after a language change, or a new name for this computer).</summary>
    public void RefreshText() => Show(_supervisor.StateDetails);

    internal void Show(HerdrConnectionStateChange change)
    {
        if (_unavailable is not null)
        {
            // This platform cannot reach a core: say why, once, and offer nothing that cannot work.
            (Footer, Banner, HasBanner, HasAction, IsConnected) = (Tr.Conn_NotConnected, _unavailable, true, false, false);
            return;
        }

        if (_pairing is { Machine: null })
        {
            // A phone or a page reaches a core only through a computer it is paired with: a phone scans
            // the code with its camera, a page has the code pasted.
            (Footer, Banner, HasBanner, HasAction, IsConnected, ActionText) =
                (Tr.Conn_NotPaired, _browser ? Tr.Conn_NotPairedNoteBrowser : Tr.Conn_NotPairedNote, true, true, false, Tr.Conn_Pair);
            ActionIcon = _browser ? Material.Icons.MaterialIconKind.ContentPaste : Material.Icons.MaterialIconKind.QrcodeScan;
            return;
        }

        if (_profile?.Off == true)
        {
            // Disconnected by the person (D124): never dialled, so no state of the supervisor's to tell; Connect brings it back.
            (Footer, Banner, HasBanner, HasAction, IsConnected, ActionText) = (Tr.Conn_TurnedOff, Tr.Conn_TurnedOffNote, true, true, false, Tr.Conn_Connect);
            ActionIcon = Material.Icons.MaterialIconKind.LanConnect;
            return;
        }

        HasAction = true;

        IsConnected = change.State == HerdrConnectionState.Connected;
        _mayStart = change.State is HerdrConnectionState.CoreStopped or HerdrConnectionState.Disconnected;
        IsNotInstalled = change.State == HerdrConnectionState.NotInstalled && _profile is null;
        ActionText = change.State switch
        {
            HerdrConnectionState.CoreStopped => Tr.Conn_StartCore,
            HerdrConnectionState.Disconnected => Tr.Main_Reconnect,
            _ => Tr.Conn_Retry,
        };
        ActionIcon = change.State switch
        {
            HerdrConnectionState.CoreStopped => Material.Icons.MaterialIconKind.Play,
            HerdrConnectionState.Disconnected => Material.Icons.MaterialIconKind.LinkVariant,
            _ => Material.Icons.MaterialIconKind.Refresh,
        };
        // Turned away by the paired computer: trying again changes nothing until the person acts, so no countdown.
        var refused = change.Error is Transport.PairingRefusedException;
        var next = !refused && change.NextAttemptIn is { } wait ? Fmt(Tr.Conn_NextTry, wait.TotalSeconds.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo(Tr.CultureName))) : "";
        // The reason is a sentence of its own; whatever follows it in the banner brings its own stop.
        // An error with no words of its own (a browser's socket error can be one) still gives one.
        var said = change.Error?.Message.TrimEnd().TrimEnd('.');
        var reason = change.Error is null ? "" : string.IsNullOrWhiteSpace(said) ? Tr.Conn_NoReasonGiven : said;
        var where = _profile is { } p ? $"{p.Name}" : _pairing?.Machine is { } m ? m.Name : "Herdr Core";
        (Footer, Banner) = change.State switch
        {
            HerdrConnectionState.Connected when _supervisor.Current is { } core =>
                ($"{CoreName(core.Hello.Core.Name)} · hc {core.Hello.Version}{(_profile is { } via ? Fmt(Tr.Conn_Via, via.Name) : "")}", ""),
            HerdrConnectionState.Connecting when _profile is not null =>
                (Fmt(Tr.Conn_ConnectingTo, where), change.Error is null ? "" : Fmt(Tr.Conn_CannotReachVia, where, reason, next)),
            HerdrConnectionState.Disconnected => (Fmt(Tr.Conn_DisconnectedFrom, where),
                Fmt(Tr.Conn_Lost, where, change.Error is null ? "" : Fmt(Tr.Conn_Because, reason))),
            HerdrConnectionState.Connecting => (Tr.Conn_Connecting, change.Error is null ? "" : Fmt(Tr.Conn_CannotReach, reason, next.Length > 0 ? next : ".")),
            HerdrConnectionState.Reconnecting => (Tr.Conn_Reconnecting, Fmt(Tr.Conn_ReconnectingNote, change.Attempt, next)),
            HerdrConnectionState.NotInstalled => (Tr.Conn_NotFound, Tr.Conn_NotFoundNote),
            HerdrConnectionState.Incompatible => (Tr.Conn_Incompatible, Fmt(Tr.Conn_IncompatibleNote, change.Error?.Message)),
            HerdrConnectionState.CoreStopped => (Tr.Conn_Stopped, Tr.Conn_StoppedNote),
            HerdrConnectionState.Stopped => (Tr.Conn_NotConnected, ""),
            _ => ("", ""),
        };
        // Never reached, and no next attempt (a computer given a few tries, docs/design/16): it waits for
        // the person, so it no longer says it is connecting.
        if (change.State is HerdrConnectionState.Connecting or HerdrConnectionState.Reconnecting
            && change.Error is not null && change.NextAttemptIn is null)
            Footer = Fmt(Tr.Conn_NoAnswer, where);
        // A refusal is not silence: the footer says the device is not paired (there) any more.
        if (refused)
        {
            Footer = Tr.Conn_NotPaired;
            if (change.State == HerdrConnectionState.Reconnecting)
                Banner = Fmt(Tr.Conn_CannotReach, reason, ".");
        }
        // A computer not reached says why and what to check, in its own sentences, the countdown after them.
        if (change.Error is Transport.UnreachableException unreachable
            && change.State is HerdrConnectionState.Connecting or HerdrConnectionState.Reconnecting or HerdrConnectionState.Disconnected)
        {
            Banner = $"{unreachable.Message} {unreachable.Hint}";
            if (change.NextAttemptIn is { } after)
                Banner += " " + Fmt(Tr.Conn_NextTryAlone, after.TotalSeconds.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo(Tr.CultureName)));
        }
        // A command that ended there (a saved connection's, or hc connect on a paired computer): why, from its own words.
        if (CommandFailure.In(change.Error) is { } command
            && change.State is HerdrConnectionState.Connecting or HerdrConnectionState.Reconnecting or HerdrConnectionState.Disconnected)
        {
            Banner = CommandFailure.Explain(command, where, paired: _profile is null || _profile.Paired is not null);
            if (change.NextAttemptIn is { } after)
                Banner += " " + Fmt(Tr.Conn_NextTryAlone, after.TotalSeconds.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo(Tr.CultureName)));
        }

        // This computer's core runs elevated and turns this window away: trying again changes nothing, so
        // no countdown; the one thing that helps is restarting it here (ADR-0022).
        IsLockedOut = _lockout is not null && _profile is null && _pairing is null && change.Error is not null
            && change.State is HerdrConnectionState.Connecting or HerdrConnectionState.Reconnecting or HerdrConnectionState.CoreStopped
            && _lockout.IsLockedOut(_options.Session);
        if (IsLockedOut)
        {
            (Footer, Banner, ActionText, ActionIcon) = (Tr.Conn_LockedOut, Tr.Conn_LockedOutNote, Tr.Conn_RestartHere, Material.Icons.MaterialIconKind.Restart);
        }
        HasBanner = Banner.Length > 0;
        // Said at hello; kept while the line is down (the last word heard), replaced on the next hello.
        if (change.State == HerdrConnectionState.Connected && _supervisor.Current is { } connected)
            LogoutNote = LogoutNotes.For(connected.Hello.KeepsRunningAfterLogout, connected.Hello.LogoutLingerUser);
    }
}
