using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using Fili.Peguwire.Settings;
using HerdrNet;
using Microsoft.Extensions.Options;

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

    /// <param name="options">The supervisor's own options: it reads <see cref="HerdrOptions.HcPath"/> on every attempt.</param>
    public ConnectionViewModel(ConnectionSupervisor supervisor, IOptions<HerdrOptions> options, SettingsStore settings, IUiDispatcher ui,
        ActiveConnection? active = null)
    {
        _supervisor = supervisor;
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
            return "No file there.";
        // The names the SDK's own search accepts.
        if (Path.GetFileNameWithoutExtension(path).ToLowerInvariant() is not ("hc" or "herdr-core"))
            return "That is not hc: pick the hc executable from Herdr Core's install folder.";
        _options.HcPath = path;
        _settings.Update(s => s with { HcPath = path });
        _supervisor.RetryNow();
        return null;
    }

    [ObservableProperty] private string _footer = "";
    [ObservableProperty] private string _banner = "";
    [ObservableProperty] private bool _hasBanner;
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private string _actionText = "Retry";
    bool _mayStart;

    /// <summary>The connection this window uses, for its title; null for this machine's core.</summary>
    public string? ProfileName => _profile?.Name;

    /// <summary>
    /// Skips the wait and connects now. When the core was stopped, or a command's line dropped, that
    /// attempt may start Herdr Core: the person asked, and the banner said so.
    /// </summary>
    [RelayCommand]
    private void Retry() => _supervisor.RetryNow(startCore: _mayStart);

    internal void Show(HerdrConnectionStateChange change)
    {
        IsConnected = change.State == HerdrConnectionState.Connected;
        _mayStart = change.State is HerdrConnectionState.CoreStopped or HerdrConnectionState.Disconnected;
        IsNotInstalled = change.State == HerdrConnectionState.NotInstalled && _profile is null;
        ActionText = change.State switch
        {
            HerdrConnectionState.CoreStopped => "Start Herdr Core",
            HerdrConnectionState.Disconnected => "Reconnect",
            _ => "Retry",
        };
        var next = change.NextAttemptIn is { } wait ? $", next try in {wait.TotalSeconds:0.#} s" : "";
        var where = _profile is { } p ? $"{p.Name}" : "Herdr Core";
        (Footer, Banner) = change.State switch
        {
            HerdrConnectionState.Connected when _supervisor.Current is { } core =>
                ($"● {core.Hello.Core.Name} · hc {core.Hello.Version}{(_profile is { } via ? $" · via {via.Name}" : "")}", ""),
            HerdrConnectionState.Connecting when _profile is not null =>
                ($"Connecting to {where}…", change.Error is null ? "" : $"Cannot reach {where}: {change.Error.Message}{next}. Its command must log in without asking (an SSH key or agent)."),
            HerdrConnectionState.Disconnected => ($"Disconnected from {where}",
                $"Lost the connection to {where}{(change.Error is { } e ? $" ({e.Message})" : "")}. Terminals there keep running. "
                + "Peguwire does not reconnect on its own: from here a dropped line and a stopped core look the same, and reconnecting starts Herdr Core there if it was stopped."),
            HerdrConnectionState.Connecting => ("Connecting…", change.Error is null ? "" : $"Cannot reach Herdr Core: {change.Error.Message}{next}"),
            HerdrConnectionState.Reconnecting => ("Reconnecting…", $"Lost the connection to Herdr Core. Reconnecting (attempt {change.Attempt}{next}). Terminals keep running."),
            HerdrConnectionState.NotInstalled => ("Herdr Core not found",
                "Peguwire needs Herdr Core (hc) on this machine and found no hc. Install it (the instructions open in your browser), or show Peguwire where hc is."),
            HerdrConnectionState.Incompatible => ("Incompatible core", $"{change.Error?.Message} Update hc or Peguwire, then Retry."),
            HerdrConnectionState.CoreStopped => ("Herdr Core stopped",
                "Herdr Core is not running: it was stopped. Peguwire reconnects when it runs again, and never starts it on its own. Terminals kept with keep come back as fresh shells."),
            HerdrConnectionState.Stopped => ("Not connected", ""),
            _ => ("", ""),
        };
        HasBanner = Banner.Length > 0;
    }
}
