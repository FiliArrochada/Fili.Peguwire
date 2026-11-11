using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// A phone's paired computers, for the sidebar: the one in use marked, a tap switches to another,
/// and + pairs one more. Empty and hidden where there is no computer pairing (the desktop).
/// </summary>
public sealed partial class ComputerListViewModel : ObservableObject
{
    readonly IComputerPairing? _pairing;
    readonly Action _pairAnother;

    public ComputerListViewModel(IComputerPairing? pairing, Action pairAnother)
    {
        (_pairing, _pairAnother) = (pairing, pairAnother);
        if (pairing is not null)
            pairing.Changed += Refresh;
        Refresh();
    }

    /// <summary>True on a phone: the section shows even before the first computer, with its +.</summary>
    public bool IsAvailable => _pairing is not null;

    public ObservableCollection<ComputerItemViewModel> Items { get; } = [];

    /// <summary>Lists the computers again (pairing changed, or the language did).</summary>
    public void Refresh()
    {
        Items.Clear();
        if (_pairing is null)
            return;
        var inUse = _pairing.Machine?.Id;
        foreach (var m in _pairing.Machines)
            Items.Add(new ComputerItemViewModel(m.Id, m.Name, $"{m.User}@{m.Host}", m.Id == inUse));
    }

    [RelayCommand]
    void Use(ComputerItemViewModel? item)
    {
        if (item is not null && !item.IsActive)
            _pairing?.Switch(item.Id);
    }

    [RelayCommand]
    void Add() => _pairAnother();
}

/// <summary>One paired computer in the sidebar.</summary>
public sealed record ComputerItemViewModel(string Id, string Name, string Detail, bool IsActive)
{
    /// <summary>What a screen reader says for the row: the name, where, and whether it is in use.</summary>
    public string AccessibleName => IsActive ? $"{Name}, {Detail}, {Tr.Main_InUse}" : Fmt(Tr.Main_UseComputer, Name);

    /// <summary>The word beside the in-use mark.</summary>
    public string InUseText => Tr.Main_InUse;
}
