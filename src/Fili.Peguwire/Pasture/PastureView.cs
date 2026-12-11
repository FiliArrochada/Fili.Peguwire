using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>How large a paddock draws its sheep, and when it collapses them (docs/design/20 §4).</summary>
public static class PastureLayout
{
    /// <summary>A paddock with more sheep than this shows them as a row of state pictures.</summary>
    public const int MostDrawn = 40;

    /// <summary>Screen pixels to an art pixel's share, by how many sheep share the paddock.</summary>
    static readonly (int Scale, int UpTo)[] Scales = [(3, 8), (2, 24), (1, MostDrawn)];

    /// <summary>
    /// The scale for <paramref name="count"/> sheep on spots <paramref name="spotWidth"/> art pixels wide, with
    /// <paramref name="frame"/> art pixels round them (a fence), in <paramref name="width"/>: the largest allowed for
    /// that many that still fits four to a row (or all of them, when fewer); null when none does, or past
    /// <see cref="MostDrawn"/>: the paddock collapses to state pictures, as the sidebar shows them. A width
    /// not yet known (0) does not count.
    /// </summary>
    public static int? ScaleFor(int count, double width, int spotWidth, int frame = 0)
    {
        var perRow = Math.Clamp(count, 1, 4);
        foreach (var (scale, upTo) in Scales)
            if (count <= upTo && (width <= 0 || width >= (perRow * spotWidth + frame) * scale))
                return scale;
        return null;
    }

    /// <summary>The spot size (<see cref="SheepView.SpotSizeProperty"/>) for the code-drawn Pasture's spots: <see cref="ScaleFor"/> of its own.</summary>
    public static double? SpotSizeFor(int count, double width) => ScaleFor(count, width, SheepView.SpotWidth) * SheepView.SpotWidth;
}

/// <summary>
/// Places a paddock's sheep by their spots (<see cref="SheepViewModel.Spot"/>), left to right then
/// down, as many to a row as fit. A spot left empty stays empty, so no sheep moves when another leaves.
/// </summary>
public sealed class PaddockPanel : Panel
{
    static int SpotOf(Control child) => child.DataContext switch
    {
        SheepViewModel sheep => sheep.Spot,
        ValleySheepReport report => report.Spot,
        _ => 0,
    };

    Size _cell;

    int Columns(double width) =>
        _cell.Width <= 0 || double.IsInfinity(width) ? Math.Max(1, Children.Count) : Math.Max(1, (int)(width / _cell.Width));

    protected override Size MeasureOverride(Size availableSize)
    {
        _cell = default;
        foreach (var child in Children)
        {
            child.Measure(Size.Infinity);
            _cell = new Size(Math.Max(_cell.Width, child.DesiredSize.Width), Math.Max(_cell.Height, child.DesiredSize.Height));
        }
        if (Children.Count == 0)
            return default;
        var columns = Columns(availableSize.Width);
        var rows = Children.Max(SpotOf) / columns + 1;
        return new Size(Math.Min(columns, Children.Max(SpotOf) + 1) * _cell.Width, rows * _cell.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = Columns(finalSize.Width);
        foreach (var child in Children)
        {
            var spot = SpotOf(child);
            child.Arrange(new Rect(new Point(spot % columns * _cell.Width, spot / columns * _cell.Height), _cell));
        }
        return finalSize;
    }
}

/// <summary>
/// A sheep as a button: a click or Enter opens its card (<see cref="SheepCard"/>), whose first action opens
/// its terminal in the main window, as its sidebar row does. It says what the row says, then its paddock;
/// it never ends, removes or marks anything read.
/// Dragged with a mouse it carries its terminal as a sidebar row does, to another paddock, or to the
/// main window's sidebar or panes. A touch press never drags (a finger scrolls the field).
/// </summary>
public sealed class SheepButton : Button
{
    const double DragThreshold = 6;

    readonly SheepViewModel _sheep;
    readonly IPastureHost _host;
    PointerPressedEventArgs? _press;
    Point _start;
    bool _dragged;

    protected override Type StyleKeyOverride => typeof(Button);

    public SheepButton(SheepViewModel sheep, IPastureHost host)
    {
        _sheep = sheep;
        _host = host;
        Picture();
        ActualThemeVariantChanged += (_, _) => Picture();
        Padding = default;
        BorderThickness = default;
        Background = Brushes.Transparent;
        MinWidth = MinHeight = 24; // a target, however small the art (WCAG 2.5.8)
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Bottom;
        // A click or Enter opens its card (design 23 §J), focus on Open terminal; again, while it shows, closes it.
        // A press that became a drag never also opens it when it lets go.
        Click += (_, _) =>
        {
            if (_flyout is { } open)
                open.Hide();
            else if (!_dragged)
                ShowCard();
            _dragged = false;
        };
        AddHandler(PointerPressedEvent, OnPress, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnMove, RoutingStrategies.Tunnel);
        Say();
    }

    /// <summary>
    /// The second press of a double-click on the sheep: straight to its terminal (owner, 2026-11-29). The card the
    /// first click opened closes, and this press never becomes a click that would open it again.
    /// </summary>
    bool OpenedByDoubleClick(PointerPressedEventArgs e)
    {
        if (e.ClickCount < 2 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return false;
        _press = null;
        _flyout?.Hide();
        _host.Open(_sheep.Item);
        e.Handled = true;
        return true;
    }

    void OnPress(object? sender, PointerPressedEventArgs e)
    {
        if (OpenedByDoubleClick(e))
            return;
        _dragged = false;
        _press = e.Pointer.Type != PointerType.Touch && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ? e : null;
        _start = e.GetPosition(this);
    }

    async void OnMove(object? sender, PointerEventArgs e)
    {
        if (_press is not { } press)
            return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _press = null;
            return;
        }
        var moved = e.GetPosition(this) - _start;
        if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
            return;
        _press = null;
        if (_host.PaneRefOf(_sheep.Item) is not { } pane)
            return; // a computer never reached: nothing to carry, it only opens
        _dragged = true;
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(Shell.MainView.TerminalFormat, $"{pane}\n"));
        await DragDrop.DoDragDropAsync(press, data, DragDropEffects.Move);
    }

    /// <summary>The card, open beside the sheep while it shows; null when closed.</summary>
    public SheepCard? Card { get; private set; }

    Flyout? _flyout;

    /// <summary>
    /// Opens the sheep's card beside it, made afresh so it says what is true now. The sheep itself still takes
    /// presses while it shows (any other press closes it), so the second press of a double-click reaches the
    /// sheep, and a click on the sheep closes its card again.
    /// </summary>
    public void ShowCard()
    {
        var card = new SheepCard(_sheep, _host);
        var flyout = new Flyout { Content = card, Placement = PlacementMode.BottomEdgeAlignedLeft, OverlayInputPassThroughElement = this };
        card.Done += flyout.Hide;
        flyout.Opened += (_, _) => card.FocusFirst();
        // The shepherd stands by the sheep whose card is open (design 23 G15).
        var pasture = this.FindAncestorOfType<PastureView>()?.Pasture;
        flyout.Closed += (_, _) =>
        {
            Card = null;
            _flyout = null;
            pasture?.ShowingCard(_sheep, open: false);
        };
        Card = card;
        _flyout = flyout;
        flyout.ShowAt(this);
        pasture?.ShowingCard(_sheep, open: true);
    }

    /// <summary>The sheep as a sprite, or code-drawn in High Contrast (<see cref="PastureScene.UsesSprites"/>), swapped when the theme changes.</summary>
    void Picture()
    {
        var sprites = PastureScene.UsesSprites(this);
        if (Content is null || Content is SpriteSheepView != sprites)
            Content = sprites ? new SpriteSheepView(_sheep) : new SheepView(_sheep);
    }

    void Say()
    {
        AutomationProperties.SetName(this, _sheep.AccessibleName);
        ToolTip.SetTip(this, _sheep.Tip);
    }

    void OnSheepChanged(object? sender, PropertyChangedEventArgs e) => Say();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _sheep.PropertyChanged += OnSheepChanged;
        Say();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _sheep.PropertyChanged -= OnSheepChanged;
    }
}

/// <summary>
/// A paddock: its sign, its fence, and its sheep on their spots; the hillside has no fence and no
/// gate. The fewer the sheep, the larger they are drawn (3, 2 or 1 screen pixels per art pixel). Drawn as a
/// sprite field (<see cref="PaddockField"/>) in every theme but High Contrast, which keeps the code-drawn
/// fences; rebuilt when the theme changes. A terminal dragged over it that would move here outlines the whole
/// paddock, as the sidebar outlines a workspace: where it lands sets the workspace, never the spot.
/// </summary>
public sealed class PaddockView : Border
{
    readonly PaddockViewModel _paddock;
    readonly IPastureHost _host;
    readonly StackPanel _body = new();
    readonly StackPanel _signRow;
    readonly StackPanel _inside = new();
    readonly PaddockField _field;
    readonly TextBlock _sign = new() { Classes = { "body2" }, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _empty = new() { Text = Tr.Pasture_Empty, Classes = { "body2" }, Margin = new Thickness(8, 4) };
    readonly ItemsControl _sheep;
    bool? _sprites;

    public PaddockView(PaddockViewModel paddock, IPastureHost host)
    {
        _paddock = paddock;
        _host = host;
        _empty.Bind(TextBlock.ForegroundProperty, _empty.GetResourceObservable("FiliTextSecondaryBrush"));
        _sheep = new ItemsControl
        {
            ItemsSource = paddock.Sheep,
            ItemsPanel = new FuncTemplate<Panel?>(() => new PaddockPanel()),
            ItemTemplate = new FuncDataTemplate<SheepViewModel>((s, _) => new SheepButton(s, host)),
        };
        // The sign: the workspace's name, then its computer's badge while several computers are shown.
        _signRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 4), Children = { _sign } };
        if (paddock.Owner is { } computer)
            _signRow.Children.Add(new BadgeTag(computer.Badge));
        // A workspace's quest board (G16); the hillside belongs to no workspace, so it has none.
        if (!paddock.IsHillside)
            _signRow.Children.Add(Board = new QuestBoardButton(paddock, host));
        _inside.Children.Add(_sheep);
        _inside.Children.Add(_empty);
        _field = new PaddockField(paddock);
        Child = _body;
        Build();
        ActualThemeVariantChanged += (_, _) => Build();

        // Room for the outline from the start, so showing it never shifts the field.
        Padding = new Thickness(4);
        BorderThickness = new Thickness(2);
        Grass(); // never null: a drop lands anywhere in it, not only on a sheep
        BorderBrush = Brushes.Transparent;
        this.Bind(CornerRadiusProperty, this.GetResourceObservable("FiliCornerRadius"));
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragEnterEvent, OnDragOver);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => Outline(false));
        AddHandler(DragDrop.DropEvent, OnDrop);
        Update();
    }

    /// <summary>Its quest board; null on the hillside.</summary>
    public QuestBoardButton? Board { get; }

    /// <summary>The pane value a drag carries, if it is a terminal.</summary>
    static string? Dragged(DragEventArgs e) =>
        e.DataTransfer.TryGetValue(Shell.MainView.TerminalFormat) is { } text ? text.Split('\n')[0] : null;

    void OnDragOver(object? sender, DragEventArgs e)
    {
        var moves = Dragged(e) is { } pane && _host.DropTarget(pane, _paddock) is not null;
        e.DragEffects = moves ? DragDropEffects.Move : DragDropEffects.None;
        Outline(moves);
        e.Handled = true;
    }

    async void OnDrop(object? sender, DragEventArgs e)
    {
        Outline(false);
        e.Handled = true;
        if (Dragged(e) is { } pane)
            await _host.DropAsync(pane, _paddock);
    }

    /// <summary>The sign, then the sprite field round the sheep, or in High Contrast the code-drawn fences above and below them.</summary>
    void Build()
    {
        var sprites = PastureScene.UsesSprites(this);
        if (_sprites == sprites)
            return;
        _sprites = sprites;
        _field.Child = null;
        _body.Children.Clear();
        _body.Children.Add(_signRow);
        if (sprites)
        {
            _field.Child = _inside;
            _body.Children.Add(_field);
        }
        else
        {
            if (!_paddock.IsHillside)
                _body.Children.Add(new FenceView(_paddock.Accent, gate: true));
            _body.Children.Add(_inside);
            if (!_paddock.IsHillside)
                _body.Children.Add(new FenceView(null, gate: false));
        }
        Grass();
        Update();
    }

    /// <summary>
    /// The grass behind the code-drawn Pasture: a faint wash of the season when the field follows them (Settings ›
    /// Pasture), else none; the sprite field draws its own. Never null: a drop lands anywhere in it, not only on a sheep.
    /// </summary>
    void Grass() => Background = _sprites != true && PastureLooks.Now is { } season ? new SolidColorBrush(PastureLooks.Wash(season)) : Brushes.Transparent;

    void Outline(bool on)
    {
        if (on)
            this.Bind(BorderBrushProperty, this.GetResourceObservable("FiliPrimaryBrush"));
        else
            BorderBrush = Brushes.Transparent;
    }

    void Update()
    {
        _sign.Text = _paddock.Header;
        AutomationProperties.SetName(_sheep, _paddock.AccessibleName);
        _empty.IsVisible = !_paddock.HasSheep;
        // A sprite spot is wider (room for the dog and the gate), and a fence goes round it; both inside this border's 12 pixels.
        var scale = _sprites == true
            ? PastureLayout.ScaleFor(_paddock.Sheep.Count, Bounds.Width - 12, SheepLife.SpotWidth, _paddock.IsHillside ? 8 : 2 * PaddockField.Fence)
            : PastureLayout.ScaleFor(_paddock.Sheep.Count, Bounds.Width, SheepView.SpotWidth);
        SheepView.SetSpotSize(this, (scale ?? 1) * SheepView.SpotWidth);
        SheepView.SetCompact(this, scale is null);
    }

    void OnPaddockChanged(object? sender, PropertyChangedEventArgs e) => Update();

    void OnSheepChanged(object? sender, NotifyCollectionChangedEventArgs e) => Update();

    void OnResized(object? sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged)
            Update();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _paddock.PropertyChanged += OnPaddockChanged;
        _paddock.Sheep.CollectionChanged += OnSheepChanged;
        SizeChanged += OnResized;
        PastureLooks.Changed += Grass;
        Grass();
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _paddock.PropertyChanged -= OnPaddockChanged;
        _paddock.Sheep.CollectionChanged -= OnSheepChanged;
        SizeChanged -= OnResized;
        PastureLooks.Changed -= Grass;
    }
}

/// <summary>
/// A computer's badge on a paddock's sign: its short name on its colour, as in the sidebar, shown only
/// while the window shows more than one computer (<see cref="Connection.MachineBadge.IsVisible"/>).
/// The paddock's spoken name says the computer, so the badge itself is not read.
/// </summary>
public sealed class BadgeTag : Border
{
    readonly Connection.MachineBadge _badge;
    readonly TextBlock _text = new() { Classes = { "badge" }, VerticalAlignment = VerticalAlignment.Center };

    public BadgeTag(Connection.MachineBadge badge)
    {
        _badge = badge;
        Padding = new Thickness(4, 0);
        MinHeight = 15;
        VerticalAlignment = VerticalAlignment.Center;
        Child = _text;
        this.Bind(CornerRadiusProperty, this.GetResourceObservable("FiliCornerRadius"));
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        Apply();
    }

    void Apply()
    {
        _text.Text = _badge.Text;
        _text.Foreground = Shell.IdentityPalette.Text(_badge.Accent);
        Background = Shell.IdentityPalette.Fill(_badge.Accent);
        IsVisible = _badge.IsVisible;
    }

    void OnBadgeChanged(object? sender, PropertyChangedEventArgs e) => Apply();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _badge.PropertyChanged += OnBadgeChanged;
        Apply();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _badge.PropertyChanged -= OnBadgeChanged;
    }
}

/// <summary>
/// The Pasture (docs/design/20): every paddock, top to bottom, on the theme's background; with no
/// agent out at all, a line saying how one joins the flock. Arrow keys move between sheep.
/// </summary>
public sealed class PastureView : UserControl
{
    readonly PastureViewModel _pasture;
    readonly TextBlock _none = new()
    {
        Text = Tr.Pasture_NoAgents, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24),
    };

    /// <summary><paramref name="host"/> opens a sheep's terminal in the main window, and moves one dragged to another paddock.</summary>
    public PastureView(PastureViewModel pasture, IPastureHost host)
    {
        _pasture = pasture;
        this.Bind(BackgroundProperty, this.GetResourceObservable("FiliBackgroundBrush"));
        _none.Bind(TextBlock.ForegroundProperty, _none.GetResourceObservable("FiliTextSecondaryBrush"));
        Avalonia.Input.XYFocus.SetNavigationModes(this, Avalonia.Input.XYFocusNavigationModes.Keyboard);
        Content = new Grid
        {
            Children =
            {
                Field(new ScrollViewer
                {
                    // The Shepherd's house at the top, then the paddocks, then each computer's barn (G12).
                    Content = new StackPanel
                    {
                        Margin = new Thickness(16),
                        Spacing = 16,
                        Children =
                        {
                            new HouseButton(host, pasture),
                            new ItemsControl
                            {
                                [AutomationProperties.NameProperty] = Tr.Pasture_Title,
                                ItemsSource = pasture.Paddocks,
                                ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Spacing = 16 }),
                                ItemTemplate = new FuncDataTemplate<PaddockViewModel>((p, _) => new PaddockView(p, host)),
                            },
                            new ItemsControl
                            {
                                [AutomationProperties.NameProperty] = Tr.Pasture_Barn,
                                ItemsSource = pasture.Barns,
                                ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Spacing = 16 }),
                                ItemTemplate = new FuncDataTemplate<BarnViewModel>((b, _) => new BarnView(b, host)),
                            },
                        },
                    },
                }),
                _none,
            },
        };
        Update();
    }

    /// <summary>The flock it shows: a sheep's button tells it when its card opens, for the shepherd.</summary>
    internal PastureViewModel Pasture => _pasture;

    void Update() => _none.IsVisible = !_pasture.HasSheep;

    /// <summary>
    /// The field's scroll viewer, its scroll bars' page buttons left out of what a screen reader hears: they are
    /// the bar's empty track, nameless in the theme, and a screen reader scrolls the viewer itself. Set from
    /// code because no style may reach two templates down.
    /// </summary>
    static ScrollViewer Field(ScrollViewer scroll)
    {
        scroll.LayoutUpdated += (_, _) =>
        {
            foreach (var page in scroll.GetVisualDescendants().OfType<RepeatButton>())
                if (page.Name is "PART_PageUpButton" or "PART_PageDownButton"
                    && AutomationProperties.GetAccessibilityView(page) != AccessibilityView.Raw)
                    AutomationProperties.SetAccessibilityView(page, AccessibilityView.Raw);
        };
        return scroll;
    }

    void OnPastureChanged(object? sender, PropertyChangedEventArgs e) => Update();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _pasture.PropertyChanged += OnPastureChanged;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _pasture.PropertyChanged -= OnPastureChanged;
    }
}
