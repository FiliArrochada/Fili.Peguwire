using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Connection;

/// <summary>
/// The sidebar's one Machines pane (owner, D99): the machines the core added, then the computers of this window
/// that are not connected, each with its reconnect. <see cref="Shell.MainViewModel"/> composes it and tells it
/// which computers are away (<see cref="SyncAway"/>); the core's machines it follows itself.
/// </summary>
public sealed partial class MachinesPaneViewModel : ObservableObject
{
    readonly MachinesViewModel _machines;
    HashSet<string> _awayCores = new(StringComparer.Ordinal);

    public MachinesPaneViewModel(MachinesViewModel machines)
    {
        _machines = machines;
        // Its header counts the core's machines that are down, so a change there changes it too.
        machines.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MachinesViewModel.HasMachines) or nameof(MachinesViewModel.Header))
                OnPaneChanged();
        };
    }

    /// <summary>
    /// The core's machines the pane lists: all but one that is also a computer of this window waiting below them
    /// (the same core id), which is listed once, as that computer, with its own Reconnect.
    /// </summary>
    public ObservableCollection<MachineItemViewModel> PaneMachines { get; } = [];

    /// <summary>
    /// The computers that are not connected (D99): listed below the core's machines with their state, why, and
    /// Reconnect, never in the sidebar's tree, whichever look it has.
    /// </summary>
    public ObservableCollection<ComputerRowViewModel> AwayComputers { get; } = [];

    [ObservableProperty] private bool _hasAwayComputers;

    partial void OnHasAwayComputersChanged(bool value) => OnPaneChanged();

    /// <summary>
    /// Whether the lines that are not connected show (owner, D109): hidden behind the heading's (i) button, which shows
    /// and hides them; the heading still counts them. Hidden at every start, never remembered (C14).
    /// </summary>
    [ObservableProperty] private bool _showsDown;

    partial void OnShowsDownChanged(bool value) => OnPaneChanged();

    [RelayCommand]
    void ToggleDown() => ShowsDown = !ShowsDown;

    /// <summary>The core's machines on show: the connected ones always, the rest only while <see cref="ShowsDown"/>.</summary>
    public ObservableCollection<MachineItemViewModel> ShownMachines { get; } = [];

    /// <summary>Whether any line is not connected, so the (i) button has something to show.</summary>
    public bool HasDown => PaneMachines.Any(m => !m.IsConnected) || HasAwayComputers;

    /// <summary>The (i) button's tooltip and spoken name: what pressing it does now.</summary>
    public string DownToggleName => ShowsDown ? Tr.Machines_HideDown : Tr.Machines_ShowDown;

    /// <summary>Shown when either list has a line.</summary>
    public bool ShowsMachinesPane => PaneMachines.Count > 0 || HasAwayComputers;

    /// <summary>The heading: how many of its lines are not connected, the core's machines and the computers together.</summary>
    public string MachinesPaneHeader =>
        PaneMachines.Count(m => !m.IsConnected) + AwayComputers.Count is var down and > 0 ? Fmt(Tr.Machines_HeaderDown, down) : Tr.Machines_Header;

    /// <summary>
    /// The computers that are not connected, in the sidebar's order, and the core ids they are known by. A core's
    /// machine with one of those ids is left out of <see cref="PaneMachines"/>. Called on every sidebar sync, so
    /// the heading follows a machine that came or went.
    /// </summary>
    public void SyncAway(IReadOnlyList<ComputerRowViewModel> away, IEnumerable<string> awayCores)
    {
        AwayComputers.SyncTo(away.ToList());
        HasAwayComputers = away.Count > 0;
        _awayCores = new HashSet<string>(awayCores, StringComparer.Ordinal);
        PaneMachines.SyncTo(_machines.Items.Where(m => m.CoreId is not { Length: > 0 } core || !_awayCores.Contains(core)).ToList());
        OnPaneChanged();
    }

    void OnPaneChanged()
    {
        ShownMachines.SyncTo(PaneMachines.Where(m => ShowsDown || m.IsConnected).ToList());
        OnPropertyChanged(nameof(HasDown));
        OnPropertyChanged(nameof(DownToggleName));
        OnPropertyChanged(nameof(ShowsMachinesPane));
        OnPropertyChanged(nameof(MachinesPaneHeader));
    }
}
