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
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownRect))]
    private UnitRect _rect = new(0, 0, 1, 1);

    /// <summary>One pane at a time (a phone): only the focused pane shows, over the whole area.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown), nameof(ShownRect), nameof(ShowsHeader))]
    private bool _onePane;

    /// <summary>
    /// The title bar (name, address, state, close): on every pane, a lone one included, so what is shown
    /// is always said where it is. One pane at a time (a phone) the switcher bar says it instead, unless
    /// the pane has tabs: their strip is how to reach them.
    /// </summary>
    public bool ShowsHeader => !OnePane || HasTabs;

    /// <summary>Where the pane is drawn: its place in the split, or the whole area one pane at a time.</summary>
    public UnitRect ShownRect => OnePane ? new UnitRect(0, 0, 1, 1) : Rect;

    /// <summary>Drawn at all: every pane in a split, the focused one alone one pane at a time.</summary>
    public bool IsShown => !OnePane || IsFocused;

    /// <summary>The terminal shown, if any.</summary>
    public string? Address => Pane?.Address;

    /// <summary>
    /// What the document's pane holds (<see cref="PaneRef"/>): a bare address on the shown computer's
    /// core, or another core's terminal. Null: an empty pane.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private string? _ref;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Address), nameof(View))]
    private TerminalPaneViewModel? _pane;

    /// <summary>The terminal's view, none for an empty pane (a path through a null pane would be logged).</summary>
    public Avalonia.Controls.Control? View => Pane?.View;

    /// <summary>The terminal's sidebar row, when the list has it.</summary>
    [ObservableProperty] private TerminalItemViewModel? _item;

    /// <summary>
    /// The computer the terminal is on when that is not this computer: the pane says when it is not
    /// connected and offers its Reconnect (docs/design/16, phase D). Null for this computer's own.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AwayText))]
    private Connection.Machine? _away;

    /// <summary>"scratch-b is not connected", for the card over the pane while it is away.</summary>
    public string AwayText => Away is { } m ? Localization.Texts.Fmt(Localization.Texts.Tr.Pane_Away, m.Name) : "";

    /// <summary>The computer whose connection the shown terminal is attached through.</summary>
    internal Connection.Machine? Computer { get; set; }

    /// <summary>The colours and font size its terminal was attached with: another means attaching again.</summary>
    internal (string? Scheme, double? FontSize) Look { get; set; }

    /// <summary>A pane holding a terminal of a computer this window does not have; empty otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    private string _note = "";

    public bool HasNote => Note.Length > 0;

    /// <summary>One of several panes: its card's border shows focus (a lone pane needs no pointer).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsFocus))]
    private bool _isSplit;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsFocus), nameof(IsShown))]
    private bool _isFocused;

    /// <summary>The card's border takes the accent: the focused pane of a split (a lone pane needs no pointer).</summary>
    public bool ShowsFocus => IsSplit && IsFocused;

    [ObservableProperty] private string _title = "";

    /// <summary>For screen readers: what the pane shows and where it is.</summary>
    [ObservableProperty] private string _accessibleName = "";

    /// <summary>No terminal in this pane.</summary>
    public bool IsEmpty => Ref is null;

    /// <summary>The pane's terminals in tab order (ADR-0020), the shown one among them; one or none without tabs.</summary>
    public System.Collections.ObjectModel.ObservableCollection<PaneTabViewModel> Tabs { get; } = [];

    /// <summary>Two or more terminals: the header is a tab strip.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsHeader), nameof(ShowsTitle))]
    private bool _hasTabs;

    /// <summary>The single terminal's title, icon and state word: a header without tabs.</summary>
    public bool ShowsTitle => !HasTabs;
}

/// <summary>
/// One tab of a pane: a terminal in its stack, shown or hidden. A hidden one still shows its state art and
/// unread mark from its sidebar row, so a terminal that needs the person is never out of sight (ADR-0020).
/// </summary>
public sealed partial class PaneTabViewModel(PaneSlotViewModel slot, string reference) : ObservableObject
{
    /// <summary>The pane it is in.</summary>
    public PaneSlotViewModel Slot { get; } = slot;

    /// <summary>The pane value (<see cref="PaneRef"/>).</summary>
    public string Ref { get; } = reference;

    /// <summary>Its sidebar row, when the list has it.</summary>
    [ObservableProperty] private TerminalItemViewModel? _item;

    /// <summary>The name on the tab.</summary>
    [ObservableProperty] private string _title = "";

    /// <summary>Its address beside the name, dimmed, as the sidebar shows it: names are often all "shell".</summary>
    [ObservableProperty] private string _address = "";

    /// <summary>Name, place in the strip, state and unread, for screen readers and the tooltip.</summary>
    [ObservableProperty] private string _accessibleName = "";

    /// <summary>The tab on screen.</summary>
    [ObservableProperty] private bool _isShown;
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
