using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.Settings;

/// <summary>One shortcut row: the action and its gesture (blank: off).</summary>
public sealed partial class ChordRowViewModel(ChordAction action, string text, bool mac) : ObservableObject
{
    public string Id => action.Id;
    public string Title => action.Title;
    public string Default => action.DefaultFor(mac);

    [ObservableProperty] private string _text = text;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _hasError;

    [RelayCommand]
    private void Reset() => Text = Default;

    internal void SetError(string? error) => (Error, HasError) = (error ?? "", error is not null);
}

/// <summary>One saved connection: a name and the command that reaches that core.</summary>
public sealed partial class ConnectionRowViewModel(string name, string command, Action<ConnectionRowViewModel> remove, Action changed) : ObservableObject
{
    [ObservableProperty] private string _name = name;
    [ObservableProperty] private string _command = command;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _hasError;

    partial void OnNameChanged(string value) => changed();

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

    /// <param name="mac">macOS shortcut rules and defaults; null: this machine's.</param>
    public SettingsViewModel(AppSettings current, Action<AppSettings> save, bool? mac = null)
    {
        _original = current;
        _save = save;
        _mac = mac ?? Common.PlatformDefaults.IsMac;
        _theme = current.Theme is { } t && Themes.All.Contains(t) ? t : Themes.Dark;
        _fontFace = current.FontFace ?? "";
        _fontSize = (decimal?)current.FontSize;
        _hcPath = current.HcPath ?? "";
        _checkForUpdates = current.CheckForUpdates != false;
        foreach (var action in ChordMap.Actions)
            Chords.Add(new ChordRowViewModel(action, current.Chords.TryGetValue(action.Id, out var text) ? text : action.DefaultFor(_mac), _mac));
        foreach (var c in current.Connections)
            Connections.Add(NewRow(c.Name, c.Command));
        SyncStartChoices();
        _startWith = current.FindConnection(current.StartWith)?.Name ?? ThisMachine;
    }

    /// <summary>The <i>Start with</i> choice for this machine's own core.</summary>
    public const string ThisMachine = "This machine";

    /// <summary>Saved connections, in order.</summary>
    public ObservableCollection<ConnectionRowViewModel> Connections { get; } = [];

    /// <summary>What a plain start connects to: <see cref="ThisMachine"/>, then each connection's name.</summary>
    public ObservableCollection<string> StartChoices { get; } = [];

    [ObservableProperty] private string? _startWith;

    ConnectionRowViewModel NewRow(string name, string command) => new(name, command, row =>
    {
        Connections.Remove(row);
        SyncStartChoices();
    }, SyncStartChoices);

    [RelayCommand]
    private void AddConnection() => Connections.Add(NewRow("", ""));

    void SyncStartChoices()
    {
        var keep = StartWith;
        var names = Connections.Select(c => c.Name.Trim()).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase);
        StartChoices.SyncTo([ThisMachine, .. names]);
        StartWith = keep is not null && StartChoices.Contains(keep) ? keep : ThisMachine;
    }

    public IReadOnlyList<string> ThemeChoices => Themes.All;

    [ObservableProperty] private string _theme;
    [ObservableProperty] private string _fontFace;
    /// <summary>Points; null: the control's default.</summary>
    [ObservableProperty] private decimal? _fontSize;
    [ObservableProperty] private string _hcPath;
    [ObservableProperty] private bool _checkForUpdates;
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
                    error = $"Already used by {other}.";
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
            var command = row.Command.Trim();
            string? error = null;
            if (name.Length == 0)
                error = "Give it a name.";
            else if (name.Length > 32)
                error = "32 characters at most.";
            else if (name.Equals(ThisMachine, StringComparison.OrdinalIgnoreCase) || connections.Any(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                error = "That name is taken.";
            else if (Connection.CommandLine.Split(command) is null)
                error = command.Length == 0 ? "Give the command, such as ssh box hc connect." : "A quote is not closed.";
            row.SetError(error);
            ok &= error is null;
            if (error is null)
                connections.Add(new Connection.ConnectionProfile(name, command));
        }

        var hcPath = HcPath.Trim().Trim('"');
        var hcError = hcPath.Length > 0 && !File.Exists(hcPath) ? "No file there." : null;
        (HcPathError, HasHcPathError) = (hcError ?? "", hcError is not null);
        ok &= hcError is null;

        if (FontSize is { } size && (size < (decimal)MinFontSize || size > (decimal)MaxFontSize))
        {
            (Error, HasError) = ($"Font size goes from {MinFontSize} to {MaxFontSize}.", true);
            return null;
        }

        (Error, HasError) = ok ? ("", false) : ("Some fields need a look.", true);
        if (!ok)
            return null;

        return _original with
        {
            Theme = Theme,
            FontFace = FontFace.Trim() is { Length: > 0 } face ? face : null,
            FontSize = FontSize is { } s ? (double)s : null,
            HcPath = hcPath.Length > 0 ? hcPath : null,
            CheckForUpdates = CheckForUpdates ? null : false,
            Chords = chords,
            Connections = connections,
            StartWith = connections.FirstOrDefault(c => c.Name.Equals(StartWith, StringComparison.OrdinalIgnoreCase))?.Name,
        };
    }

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
