using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.TerminalPane;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Shell;

/// <summary>Something the pane area places by a rectangle in fractions of its size.</summary>
public interface IUnitPlaced
{
    UnitRect Rect { get; }
}

/// <summary>
/// One pane of the visible tab: a terminal, or empty. A slot follows its terminal when panes are
/// removed and the others move down an index, so its view is never moved to another container.
/// </summary>
public sealed partial class PaneSlotViewModel(int index) : ObservableObject, IUnitPlaced
{
    /// <summary>Pane index in the tab's layout.</summary>
    [ObservableProperty] private int _index = index;

    /// <summary>Where the pane is, in fractions of the pane area.</summary>
    [ObservableProperty] private UnitRect _rect = new(0, 0, 1, 1);

    /// <summary>The terminal shown, if any.</summary>
    public string? Address => Pane?.Address;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Address), nameof(IsEmpty))]
    private TerminalPaneViewModel? _pane;

    /// <summary>The terminal's sidebar row, when the list has it.</summary>
    [ObservableProperty] private TerminalItemViewModel? _item;

    /// <summary>Title bars only in splits (P9): a single pane shows nothing but the terminal.</summary>
    [ObservableProperty] private bool _isSplit;

    [ObservableProperty] private bool _isFocused;

    [ObservableProperty] private string _title = "";

    /// <summary>For screen readers: what the pane shows and where it is.</summary>
    [ObservableProperty] private string _accessibleName = "";

    /// <summary>No terminal in this pane.</summary>
    public bool IsEmpty => Pane is null;
}

/// <summary>A draggable divider between two sides of a split.</summary>
public sealed class DividerViewModel(SplitDivider divider) : IUnitPlaced
{
    public SplitDivider Divider { get; } = divider;

    /// <summary>A row's divider stands upright; a column's lies flat.</summary>
    public bool IsVertical => Divider.Dir == SplitDirections.Row;

    /// <summary>The divider's line, zero-thick: the panel gives it its grip width.</summary>
    public UnitRect Rect => IsVertical
        ? new UnitRect(Divider.Position, Divider.Area.Y, 0, Divider.Area.H)
        : new UnitRect(Divider.Area.X, Divider.Position, Divider.Area.W, 0);
}
