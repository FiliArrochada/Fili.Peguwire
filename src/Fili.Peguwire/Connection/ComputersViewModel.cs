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

    /// <summary>+: Pair (docs/design/17), or Settings › Connections where nothing pairs.</summary>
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
            if (e.PropertyName is nameof(ComputerRowViewModel.Detail) or nameof(ComputerRowViewModel.Problem))
                OnPropertyChanged(nameof(AccessibleName));
        };
        machine.Tree.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Workspaces.WorkspaceTreeViewModel.TerminalCount))
                OnCountChanged();
        };
    }

    void OnCountChanged()
    {
        OnPropertyChanged(nameof(TerminalCount));
        OnPropertyChanged(nameof(ShowsCount));
        OnPropertyChanged(nameof(CountWords));
        OnPropertyChanged(nameof(AccessibleName));
    }

    /// <summary>How many terminals the computer has, in a workspace or not.</summary>
    public int TerminalCount => Machine.Tree.TerminalCount;

    /// <summary>It says how many terminals it has, open or closed (owner, 2026-11-19); none shows no count.</summary>
    public bool ShowsCount => TerminalCount > 0;

    /// <summary>The count in words, for the tooltip and a screen reader.</summary>
    public string CountWords => Count(TerminalCount, Tr.Summary_TerminalsOne, Tr.Summary_TerminalsMany);

    public Machine Machine { get; }

    /// <summary>
    /// A line above it: another computer comes before it in the tree. With several computers the line
    /// is between them, never above a computer's loose terminals, which it would seem to hand to the next one.
    /// </summary>
    [ObservableProperty] private bool _startsAfterAnother;

    /// <summary>Its name, state and Reconnect, as in the computers list.</summary>
    public ComputerRowViewModel Row { get; }

    /// <summary>Its workspaces, then its terminals in no workspace, at the same level.</summary>
    public ObservableCollection<object> Nodes => Machine.Tree.Nodes;

    [ObservableProperty] private bool _isExpanded = true;

    /// <summary>The window shows this computer's workspace now.</summary>
    [ObservableProperty] private bool _isCurrent;

    /// <summary>What a screen reader says for the node: its name and state, and why it is not connected.</summary>
    public string AccessibleName => $"{Row.Name}, {Row.Detail}" + (Row.Problem is { } problem ? ", " + problem : "") + (ShowsCount ? ", " + CountWords : "");
}

/// <summary>One computer: its name, what its connection is doing, and Reconnect when it waits.</summary>
public sealed partial class ComputerRowViewModel : ObservableObject, IComputerLine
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

    /// <summary>
    /// Why it is not connected, shown under its name and said by a screen reader (UX-005): a tooltip
    /// alone never reaches a finger or a screen reader. Null while connected or with nothing to say.
    /// </summary>
    public string? Problem => !Machine.Connection.IsConnected && Machine.Connection.Banner is { Length: > 0 } banner ? banner : null;

    public bool IsConnected => Machine.Connection.IsConnected;

    /// <summary>Reconnect (or start its core) shows only while it is not connected.</summary>
    public bool CanReconnect => !Machine.Connection.IsConnected && Machine.Connection.HasAction;

    public string? Note => Problem;
    public bool NoteWarns => false;

    /// <summary>The connection's own button: reconnect, start its core, pair or restart it here, as its banner says.</summary>
    public System.Windows.Input.ICommand Reconnect => Machine.Connection.RetryCommand;
    public string ReconnectText => Machine.Connection.ActionText;
    public Material.Icons.MaterialIconKind ReconnectIcon => Machine.Connection.ActionIcon;

    void OnConnectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(Detail));
        OnPropertyChanged(nameof(Why));
        OnPropertyChanged(nameof(Problem));
        OnPropertyChanged(nameof(Note));
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(CanReconnect));
        OnPropertyChanged(nameof(ReconnectText));
        OnPropertyChanged(nameof(ReconnectIcon));
    }

    internal void Detach() => Machine.Connection.PropertyChanged -= OnConnectionChanged;
}
