using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Connection;

/// <summary>The core's machines (<c>machine.list</c>, <c>machine.connect</c>); a seam for tests.</summary>
public interface IMachineSource
{
    /// <summary>The machines added to the connected core; null when not connected.</summary>
    Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Asks the core to dial a machine again; its line after the attempt.</summary>
    Task<MachineView> ConnectAsync(string machine, CancellationToken cancellationToken = default);
}

/// <summary>The connected core's machines, through the supervisor's current connection.</summary>
public sealed class CoreMachineSource(ConnectionSupervisor supervisor) : IMachineSource
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default) =>
        supervisor.Current is { } core ? (await core.Machines.ListAsync(cancellationToken).ConfigureAwait(false)).Machines : null;

    /// <inheritdoc />
    public Task<MachineView> ConnectAsync(string machine, CancellationToken cancellationToken = default) =>
        (supervisor.Current ?? throw new HerdrConnectionException("Not connected.")).Machines.ConnectAsync(machine, cancellationToken);
}

/// <summary>One machine in the sidebar: its name, the host it reached, and its line now.</summary>
public sealed partial class MachineItemViewModel : ObservableObject, IComputerLine
{
    /// <param name="reconnect">Asks the core to dial this machine again (<see cref="MachinesViewModel.ReconnectCommand"/>).</param>
    public MachineItemViewModel(string name, Func<MachineItemViewModel, Task> reconnect)
    {
        Name = name;
        Reconnect = new AsyncRelayCommand(() => reconnect(this));
    }

    public string Name { get; }

    public string? Note => LogoutNote is { Length: > 0 } note ? note : null;
    public bool NoteWarns => true;
    public System.Windows.Input.ICommand Reconnect { get; }
    public string ReconnectText => Tr.Main_Reconnect;
    public Material.Icons.MaterialIconKind ReconnectIcon => Material.Icons.MaterialIconKind.LinkVariant;

    [ObservableProperty] private string _detail = "";
    [ObservableProperty] private string _state = "";
    [ObservableProperty] private string _stateText = "";
    [ObservableProperty] private string _why = "";
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isTemporary;

    /// <summary>The id of the core it reached (the same id that core gives every client); empty until known.</summary>
    [ObservableProperty] private string _coreId = "";

    /// <summary>Its programs stop when its user's last login ends (<see cref="LogoutNotes"/>); empty otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Note))]
    private string _logoutNote = "";

    /// <summary>Not connected and not already trying: <i>Reconnect</i> makes sense.</summary>
    [ObservableProperty] private bool _canReconnect;

    internal void Apply(MachineView m)
    {
        State = m.State;
        IsConnected = m.State == MachineStates.Connected;
        CanReconnect = m.State is MachineStates.Unreachable or MachineStates.NeedsLogin;
        IsTemporary = m.Temporary;
        CoreId = m.Id ?? "";
        StateText = m.State switch
        {
            MachineStates.Connected => Tr.Machines_Connected,
            MachineStates.Connecting => Tr.Machines_Connecting,
            MachineStates.NeedsLogin => Tr.Machines_NeedsLogin,
            MachineStates.Unreachable => Tr.Machines_Unreachable,
            var other => other.Replace('_', ' '),
        };
        Detail = string.Join(" · ", new[] { m.Host is { Length: > 0 } h && h != m.Name ? h : "", StateText, m.Version is { Length: > 0 } v ? $"hc {v}" : "" }
            .Where(s => s.Length > 0));
        Why = m.Why ?? "";
        LogoutNote = LogoutNotes.For(m.KeepsRunningAfterLogout, m.LogoutLingerUser);
    }
}

/// <summary>The words <c>machine.list</c> uses for a machine's line (an open set: shown as given otherwise).</summary>
public static class MachineStates
{
    public const string Connecting = "connecting";
    public const string Connected = "connected";
    public const string NeedsLogin = "needs_login";
    public const string Unreachable = "unreachable";
}

/// <summary>
/// The sidebar's <i>Machines</i>: the other machines this core added (<c>hc machine add</c>), whose
/// terminals appear in the list as <c>machine/tN</c>. The protocol announces no machine changes, so the
/// list is read on connecting and then every few seconds while connected. Peguwire adds, renames and
/// removes no machine (that is <c>hc machine</c>); it only asks the core to dial one again, on request.
/// </summary>
public sealed partial class MachinesViewModel : ObservableObject
{
    /// <summary>How often the list is read while connected.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    readonly IMachineSource _source;
    readonly IUiDispatcher _ui;
    readonly ILogger _logger;
    IDisposable? _next;
    int _generation;

    public MachinesViewModel(IMachineSource source, ConnectionSupervisor supervisor, IUiDispatcher ui, ILogger<MachinesViewModel> logger)
        : this(source, ui, logger)
    {
        supervisor.StateChanged += change => ui.Post(() => ConnectionChanged(change.State == HerdrConnectionState.Connected));
        if (supervisor.State == HerdrConnectionState.Connected)
            ConnectionChanged(true);
    }

    internal MachinesViewModel(IMachineSource source, IUiDispatcher ui, ILogger logger)
    {
        _source = source;
        _ui = ui;
        _logger = logger;
    }

    /// <summary>The machines, in the core's order.</summary>
    public ObservableCollection<MachineItemViewModel> Items { get; } = [];

    [ObservableProperty] private bool _hasMachines;
    [ObservableProperty] private string _header = Tr.Machines_Header;

    /// <summary>Why the last <i>Reconnect</i> failed; empty otherwise.</summary>
    [ObservableProperty] private string _error = "";

    /// <summary>Connected: read now, then keep reading. Not connected: stop, and keep the last list (greyed by the window).</summary>
    internal void ConnectionChanged(bool connected)
    {
        _generation++;
        _next?.Dispose();
        _next = null;
        if (connected)
            _ = RefreshAsync(_generation);
    }

    /// <summary>Reads the list once (and schedules the next read while this connection lasts).</summary>
    internal async Task RefreshAsync(int generation)
    {
        try
        {
            if (await _source.ListAsync() is { } machines && generation == _generation)
                Apply(machines);
        }
        catch (HerdrException e)
        {
            _logger.LogDebug("machine.list failed: {Kind}", e.GetType().Name);
        }
        finally
        {
            if (generation == _generation)
                _next = _ui.PostAfter(PollInterval, () => _ = RefreshAsync(generation));
        }
    }

    /// <summary>Which machines there are, or which core one reached, changed (the window lists their terminals once).</summary>
    public event Action? CoresChanged;

    string CoresKey => string.Join("\n", Items.Select(m => m.Name + "=" + m.CoreId));

    internal void Apply(IReadOnlyList<MachineView> machines)
    {
        var before = CoresKey;
        var known = Items.ToDictionary(m => m.Name);
        var wanted = new List<MachineItemViewModel>();
        foreach (var m in machines)
        {
            var item = known.GetValueOrDefault(m.Name) ?? new MachineItemViewModel(m.Name, ReconnectCommand.ExecuteAsync);
            item.Apply(m);
            wanted.Add(item);
        }

        Items.SyncTo(wanted);
        HasMachines = Items.Count > 0;
        var down = Items.Count(m => !m.IsConnected);
        Header = down > 0 ? Fmt(Tr.Machines_HeaderDown, down) : Tr.Machines_Header;
        if (CoresKey != before)
            CoresChanged?.Invoke();
    }

    /// <summary>Asks the core to dial the machine again now. The person's explicit action.</summary>
    [RelayCommand]
    private async Task ReconnectAsync(MachineItemViewModel item)
    {
        Error = "";
        try
        {
            item.Apply(await _source.ConnectAsync(item.Name));
        }
        catch (HerdrException e)
        {
            Error = $"{item.Name}: {e.Message}";
        }

        Header = Items.Count(m => !m.IsConnected) is var down and > 0 ? Fmt(Tr.Machines_HeaderDown, down) : Tr.Machines_Header;
    }
}
