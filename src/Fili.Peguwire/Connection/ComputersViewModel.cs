using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Connection;

/// <summary>
/// The sidebar's computers on a desktop showing every computer (docs/design/16, phase B): this
/// computer and each saved connection, with what its connection is doing and its Reconnect. Phase C
/// puts each computer's workspaces under it.
/// </summary>
public sealed partial class ComputersViewModel : ObservableObject
{
    readonly MachineRegistry _registry;
    readonly Action _addComputer;

    public ComputersViewModel(MachineRegistry registry, Action addComputer)
    {
        (_registry, _addComputer) = (registry, addComputer);
        registry.Changed += Refresh;
        Refresh();
    }

    /// <summary>Shown only where the window shows every computer.</summary>
    public bool IsAvailable => _registry.ShowsComputers;

    public ObservableCollection<ComputerRowViewModel> Items { get; } = [];

    /// <summary>Lists the computers again (they came or went, or the language changed).</summary>
    public void Refresh()
    {
        foreach (var row in Items)
            row.Detach();
        Items.Clear();
        if (!IsAvailable)
            return;
        foreach (var machine in _registry.All)
            Items.Add(new ComputerRowViewModel(machine, _registry));
    }

    /// <summary>+: Pair a device (docs/design/17), or Settings › Connections where nothing pairs.</summary>
    [RelayCommand]
    void Add() => _addComputer();
}

/// <summary>
/// A computer at the top of the sidebar tree (docs/design/16, phase C): its row (state, Reconnect) and,
/// under it, its own workspaces with their terminals.
/// </summary>
public sealed partial class ComputerNodeViewModel : ObservableObject
{
    public ComputerNodeViewModel(Machine machine, MachineRegistry registry)
    {
        Machine = machine;
        Row = new ComputerRowViewModel(machine, registry);
        // A screen reader hears the state as it is now, not as it was when the node was made.
        Row.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ComputerRowViewModel.Detail))
                OnPropertyChanged(nameof(AccessibleName));
        };
    }

    public Machine Machine { get; }

    /// <summary>Its name, state and Reconnect, as in the computers list.</summary>
    public ComputerRowViewModel Row { get; }

    /// <summary>Its workspaces, then its unassigned terminals.</summary>
    public ObservableCollection<Workspaces.WorkspaceGroupViewModel> Groups => Machine.Tree.Groups;

    [ObservableProperty] private bool _isExpanded = true;

    /// <summary>The window shows this computer's workspace now.</summary>
    [ObservableProperty] private bool _isCurrent;

    /// <summary>What a screen reader says for the node: its name and state.</summary>
    public string AccessibleName => $"{Row.Name}, {Row.Detail}";
}

/// <summary>One computer: its name, what its connection is doing, and Reconnect when it waits.</summary>
public sealed partial class ComputerRowViewModel : ObservableObject
{
    readonly MachineRegistry _registry;

    public ComputerRowViewModel(Machine machine, MachineRegistry registry)
    {
        (Machine, _registry) = (machine, registry);
        machine.Connection.PropertyChanged += OnConnectionChanged;
    }

    public Machine Machine { get; }

    public string Name => Machine.Name;

    /// <summary>This computer's own core (a different icon from the others).</summary>
    public bool IsLocal => Machine.Key == global::Fili.Peguwire.Connection.Machine.LocalKey;

    /// <summary>What its connection is doing (the core and hc version, Connecting…), or that it reaches a core listed above.</summary>
    public string Detail => _registry.DuplicateOf(Machine) is { } first ? Fmt(Tr.Main_SameCoreAs, first.Name) : Machine.Connection.Footer;

    /// <summary>The row's tooltip: why it is not connected (the banner's words for this computer), else the detail.</summary>
    public string Why => Machine.Connection.Banner is { Length: > 0 } banner ? banner : Detail;

    public bool IsConnected => Machine.Connection.IsConnected;

    /// <summary>Reconnect (or start its core) shows only while it is not connected.</summary>
    public bool CanReconnect => !Machine.Connection.IsConnected && Machine.Connection.HasAction;

    void OnConnectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(Detail));
        OnPropertyChanged(nameof(Why));
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(CanReconnect));
    }

    internal void Detach() => Machine.Connection.PropertyChanged -= OnConnectionChanged;
}
