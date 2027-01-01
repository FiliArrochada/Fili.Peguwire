using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

internal sealed class ValleyCutawayView : UserControl
{
    const double SignHeight = 68, HouseSize = 3 * SpriteSheet.Cell, HeaderGap = 4;
    const double PathTop = 12 + SignHeight + HeaderGap + HouseSize + 6, PathHeight = 14;
    static readonly IBrush Sign = Brush("#30483a");
    static readonly IBrush Lettering = Brush("#fff1cb");
    static readonly IBrush Fog = Brush("#a9bfba");
    static void SetInk(TextBlock text, IBrush? brush)
    {
        if (brush is null)
            text.ClearValue(TextBlock.ForegroundProperty);
        else
            text.Foreground = brush;
    }

    readonly ValleyState _state;
    readonly MainViewModel _main;
    readonly Grid _land = new() { MinWidth = 780, ColumnDefinitions = new("*,88,*") };
    readonly ScrollViewer _scroll;
    readonly Dictionary<ValleyFarm, FarmSite> _farms = [];
    readonly Dictionary<ValleySessionKey, Button> _agents = [];
    readonly List<Control> _rivers = [];
    readonly ValleyPictures.GrassPicture _meadow = new();
    // Null until the first refresh lays the land out, which an empty valley needs too (its meadow and hint).
    ValleyFarm[]? _layout;
    Control? _pairHint;
    Flyout? _card;
    ValleySessionKey? _selection;

    internal event Func<ValleySessionKey, Task>? OpenTerminal;
    internal event Action<ValleySessionKey>? Read;

    public ValleyCutawayView(ValleyState state, MainViewModel main)
    {
        (_state, _main) = (state, main);
        _scroll = new ScrollViewer { Content = _land, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        _scroll.SizeChanged += (_, _) => _land.Width = Math.Max(_land.MinWidth, _scroll.Bounds.Width);
        Content = _scroll;
        ActualThemeVariantChanged += (_, _) => Refresh();
    }

    internal Vector Offset { get => _scroll.Offset; set => _scroll.Offset = value; }
    internal Control? PreviewContent => _card?.Content as Control;

    internal void FocusEntry()
    {
        var button = _selection is { } key ? _agents.GetValueOrDefault(key) : null;
        (button ?? _agents.Values.FirstOrDefault())?.Focus(NavigationMethod.Tab);
    }

    internal void Locate(ValleySessionKey key)
    {
        if (!_agents.TryGetValue(key, out var button))
            return;
        _selection = key;
        button.BringIntoView();
        button.Focus(NavigationMethod.Tab);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _card?.Hide();
        base.OnDetachedFromVisualTree(e);
    }

    internal void DismissPreview() => _card?.Hide();

    internal void ShowPreview(ValleySessionKey key)
    {
        if (!_agents.TryGetValue(key, out var anchor) || _state.Research?.Find(key) is null || !IsEffectivelyVisible)
            return;
        _card?.Hide();
        _selection = key;
        var caption = new TextBlock { FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var preview = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxLines = 4, TextTrimming = TextTrimming.CharacterEllipsis };
        var open = new Button().WithIcon(Material.Icons.MaterialIconKind.Console, Tr.Pasture_OpenTerminal);
        var read = new Button().WithIcon(Material.Icons.MaterialIconKind.BookOpenVariant, Tr.Pasture_StudyRead);
        var actions = new WrapPanel { ItemSpacing = 6, LineSpacing = 4, Children = { open, read } };
        var panel = new Border
        {
            Padding = new Thickness(3),
            Child = new StackPanel { Width = 286, Spacing = 8, Children = { caption, status, preview, actions } },
        };
        panel.Bind(Border.BackgroundProperty, panel.GetResourceObservable("FiliSurfaceBrush"));
        var card = new Flyout
        {
            Placement = PlacementMode.Top,
            Content = panel,
        };
        void UpdateCard()
        {
            var session = _state.Research?.Find(key);
            caption.Text = session is null ? Tr.Pasture_StudyUnavailable : $"{session.Name} · {session.Location}";
            status.Text = session is null ? "" : $"{ValleyStudyView.Connection(session)} · {ValleyStudyView.Status(session.Activity)}";
            preview.Text = session?.Preview ?? "";
            open.IsVisible = session is { Live: true, Target: not null } && _state.CanOpen(key.Machine);
            read.IsVisible = session is not null;
        }
        open.Click += async (_, _) =>
        {
            card.Hide();
            if (OpenTerminal is { } handler)
                await handler(key);
        };
        read.Click += (_, _) =>
        {
            card.Hide();
            Read?.Invoke(key);
        };
        card.Opened += (_, _) => (open.IsVisible ? open : read).Focus(NavigationMethod.Tab);
        card.Closed += (_, _) =>
        {
            _state.Changed -= UpdateCard;
            if (_card == card)
                _card = null;
        };
        _card = card;
        UpdateCard();
        _state.Changed += UpdateCard;
        card.ShowAt(anchor);
    }

    internal void Refresh()
    {
        if (_state.Research is not { } data)
            return;
        var sprites = PastureScene.UsesSprites(this);
        foreach (var removed in _farms.Keys.Except(_state.Farms).ToArray())
            _farms.Remove(removed);
        var locations = _state.Farms.ToArray();
        if (_layout is null || !_layout.SequenceEqual(locations))
        {
            _layout = locations;
            _land.Children.Clear();
            _land.RowDefinitions.Clear();
            _rivers.Clear();
            Grid.SetColumnSpan(_meadow, 3);
            Grid.SetRowSpan(_meadow, int.MaxValue);
            _land.Children.Add(_meadow);
            if (locations.Length == 0)
                _land.Children.Add(_pairHint ??= PairHint());
            foreach (var farm in locations)
                if (!_farms.ContainsKey(farm))
                    _farms[farm] = new FarmSite(this, farm);
            var left = locations.Take(1).ToArray();
            var right = locations.Skip(1).ToArray();
            // This computer alone: its farm takes the whole land, with no river and nothing across it.
            var across = right.Length > 0;
            _land.ColumnDefinitions = new(across ? "*,88,*" : "*,0,0");
            _land.MinWidth = across ? 780 : 360;
            _land.Width = Math.Max(_land.MinWidth, _scroll.Bounds.Width);
            for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
            {
                _land.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                if (across)
                {
                    var river = River();
                    Grid.SetRow(river, i);
                    Grid.SetColumn(river, 1);
                    _land.Children.Add(river);
                }
                if (i < left.Length)
                    Place(_farms[left[i]].Root, i, 0);
                if (i < right.Length)
                {
                    var site = _farms[right[i]];
                    Place(site.Root, i, 2);
                    Place(site.Crossing, i, 1);
                }
            }
            if (_land.RowDefinitions.Count != 0)
            {
                // The rest of the height: the meadow reaches the bottom, and the river with it.
                _land.RowDefinitions.Add(new RowDefinition(GridLength.Star));
                if (across)
                {
                    var river = River();
                    Grid.SetRow(river, _land.RowDefinitions.Count - 1);
                    Grid.SetColumn(river, 1);
                    _land.Children.Add(river);
                }
            }
        }
        _agents.Clear();
        foreach (var site in _farms.Values)
            site.Update(data, sprites);
        _meadow.IsVisible = sprites;
        foreach (var river in _rivers)
            river.IsVisible = sprites;
        if (_pairHint is not null)
            _pairHint.IsVisible = locations.Length == 0 && _main.Computers.Primary.Connection.CanPair;
    }

    /// <summary>
    /// A phone or a page paired with no computer has no farm (D107): the empty meadow says how to get one,
    /// with the same pair button as the banner's, its icon the way this device takes a code.
    /// </summary>
    Control PairHint()
    {
        var connection = _main.Computers.Primary.Connection;
        var pair = new Button { Command = connection.RetryCommand, Classes = { "filled", "primary" } }
            .WithIcon(connection.ActionIcon, Tr.Conn_Pair);
        pair.Name = "PastureEmptyPair";
        var card = new Border
        {
            Classes = { "card" },
            Padding = new Thickness(16),
            Margin = new Thickness(16),
            MaxWidth = 420,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new TextBlock { Text = Tr.Pasture_PairHint, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                    new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { pair } },
                },
            },
        };
        Grid.SetColumnSpan(card, 3);
        Grid.SetRowSpan(card, int.MaxValue);
        return card;
    }

    Control River()
    {
        var river = new RiverPicture();
        _rivers.Add(river);
        return river;
    }

    /// <summary>
    /// The river between the farms, from the Mini World sheets: a grassy bank with its rocky edge on each side
    /// and open water between, drawn sharp at two screen pixels to an art pixel; decoration only.
    /// </summary>
    sealed class RiverPicture : Control
    {
        const int Scale = 2, Cell = SpriteSheet.Cell;

        public RiverPicture()
        {
            IsHitTestVisible = false;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        public override void Render(DrawingContext context)
        {
            var (w, h) = ((int)Math.Ceiling(Bounds.Width / Scale), (int)Math.Ceiling(Bounds.Height / Scale));
            if (w < 2 * Cell)
                return;
            using (context.PushClip(new Rect(Bounds.Size)))
            using (context.PushRenderOptions(PastureScene.Nearest))
            using (context.PushTransform(Matrix.CreateScale(Scale, Scale)))
                for (var y = 0; y < h; y += Cell)
                {
                    for (var x = Cell; x < w - Cell; x += Cell)
                        PastureScene.Draw(context, PastureSprites.OpenWater, 0, x, y);
                    PastureScene.Draw(context, PastureSprites.BankWest, 0, 0, y);
                    PastureScene.Draw(context, PastureSprites.BankEast, 0, w - Cell, y);
                }
        }
    }

    void Place(Control control, int row, int column)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        _land.Children.Add(control);
    }

    sealed class FarmSite
    {
        readonly ValleyCutawayView _view;
        readonly ValleyFarm _farm;
        readonly TextBlock _title;
        readonly TextBlock _status = new() { TextTrimming = TextTrimming.CharacterEllipsis };
        readonly Button _retry;
        readonly Border _sign;
        readonly Sprite _house = new(PastureSprites.ShepherdsHouse, 3) { HorizontalAlignment = HorizontalAlignment.Center };
        readonly Panel _shepherdSpot = new() { VerticalAlignment = VerticalAlignment.Bottom };
        // A farm's rooms side by side, a small fixed gap apart, wrapping only where the farm's width ends.
        readonly WrapPanel _rooms = new() { ItemSpacing = RoomGap, LineSpacing = 8 };
        readonly Border _fog = new() { IsHitTestVisible = false, Background = Fog };
        readonly Dictionary<PaddockViewModel, Room> _sites = [];
        readonly WorkField _field;
        readonly ValleyPictures.BridgePicture _bridge = new();
        readonly TextBlock _routeText = new() { FontWeight = FontWeight.Bold };
        readonly Border _route = new()
        {
            Padding = new Thickness(4, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        readonly Border _path = new()
        {
            IsHitTestVisible = false, Background = ValleyPictures.PathColor, Height = PathHeight,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, PathTop, 0, 0),
        };
        PaddockViewModel[] _placed = [];
        public Grid Root { get; }
        public Control Crossing { get; }

        public FarmSite(ValleyCutawayView view, ValleyFarm farm)
        {
            (_view, _farm) = (view, farm);
            _bridge.SetOrientation(across: true);
            _bridge.Margin = new Thickness(0, PathTop + PathHeight / 2 - _bridge.Height / 2, 0, 0);
            _route.Child = _routeText;
            _routeText.Bind(TextBlock.FontSizeProperty, _routeText.GetResourceObservable("PeguBadgeFontSize")); // the bridge's sign: the smallest text
            var deck = new Panel
            {
                Height = _bridge.Height, Margin = _bridge.Margin, VerticalAlignment = VerticalAlignment.Top, ZIndex = _bridge.ZIndex + 1,
                Children = { _route },
            };
            Crossing = new Grid { ZIndex = 1, Children = { _bridge, deck } };
            _title = new TextBlock { Text = farm.Machine.Name, Classes = { "h6" }, FontWeight = FontWeight.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
            _retry = new Button { Command = farm.Machine.Connection.RetryCommand, IsVisible = false }.WithIcon(Material.Icons.MaterialIconKind.Refresh, Tr.Main_Reconnect);
            var line = new Grid { ColumnDefinitions = new("*,Auto"), MinHeight = 40, ColumnSpacing = 8, Children = { _title, _retry } };
            Grid.SetColumn(_retry, 1);
            _sign = new Border { Padding = new Thickness(8, 4), Height = SignHeight, HorizontalAlignment = HorizontalAlignment.Left,
                Child = new StackPanel { Children = { line, _status } } };
            _rooms.Margin = new Thickness(0, PathHeight + 6, 0, 0);
            _field = new WorkField(view, farm);
            _shepherdSpot.Children.Add(Shepherd(view._main));
            Root = new Grid
            {
                Children =
                {
                    _path, _fog,
                    new StackPanel
                    {
                        Margin = new Thickness(16, 12), Spacing = 8,
                        Children =
                        {
                            new StackPanel
                            {
                                Spacing = HeaderGap, HorizontalAlignment = HorizontalAlignment.Left,
                                Children =
                                {
                                    _sign,
                                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { _house, _shepherdSpot } },
                                },
                            },
                            _rooms,
                            _field.Root,
                        },
                    },
                },
            };
        }

        /// <summary>
        /// The companion, standing by this computer's house as its shepherd: the title bar's mascot, breathing while it
        /// listens or answers, opening and closing its panel. Shown only while the companion is on; its chat icon in High
        /// Contrast, where the picture hides.
        /// </summary>
        static Button Shepherd(MainViewModel main)
        {
            var picture = new Companion.ShepherdPicture { Height = 42 };
            // Scoped to the companion, null where it is off: a null DataContext is not logged, a path through one is.
            picture.Bind(DataContextProperty, new Binding(nameof(MainViewModel.Companion)));
            picture.Bind(Companion.ShepherdPicture.ActiveProperty, new Binding(nameof(Companion.CompanionViewModel.Active)) { FallbackValue = false });
            var icon = new PathIcon { Data = Icons.PeguIcons.Get(Material.Icons.MaterialIconKind.ChatOutline) };
            icon.Bind(IsVisibleProperty, new Binding("!IsVisible") { Source = picture });
            var button = new Button
            {
                Name = "CompanionShepherd", DataContext = main, Padding = new Thickness(2), Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Bottom, Content = new Panel { Children = { picture, icon } },
            };
            button.Bind(IsVisibleProperty, new Binding(nameof(MainViewModel.Companion)) { Converter = ObjectConverters.IsNotNull });
            ToolTip.SetTip(button, Tr.Companion_Title);
            AutomationProperties.SetName(button, Tr.Companion_Title);
            button.Click += (_, _) => main.Companion?.Toggle();
            return button;
        }

        public void Update(ValleyResearch data, bool sprites)
        {
            _path.IsVisible = sprites;
            _house.IsVisible = sprites;
            _shepherdSpot.IsVisible = !_farm.Machine.Active.IsRemote;
            _house.Opacity = _farm.IsLive ? 1 : 0.42;
            _bridge.IsVisible = sprites;
            _bridge.SetLive(_farm.IsLive);
            _routeText.Text = ValleyPictures.Route(_farm);
            _route.Background = sprites ? Sign : null;
            _route.Opacity = _farm.IsLive ? 1 : 0.7;
            SetInk(_routeText, sprites ? Lettering : null);
            ToolTip.SetTip(_route, $"{_farm.Machine.Name} · {_routeText.Text}");
            _fog.IsVisible = sprites && !_farm.IsLive;
            _retry.IsVisible = !_farm.IsLive && !_farm.Machine.Connection.IsConnected;
            _sign.Background = sprites ? Sign : null;
            SetInk(_title, sprites ? Lettering : null);
            SetInk(_status, sprites ? Lettering : null);
            _status.Text = _farm.IsLive ? Tr.Pasture_StudyLiveStatus : _farm.LastSeen is { } seen
                ? Fmt(Tr.Pasture_StudyStale, seen.ToLocalTime().ToString("g"))
                : Fmt(Tr.Pasture_ValleyUnseen, _farm.Machine.Name);
            ToolTip.SetTip(_sign, $"{_farm.Machine.Name}\n{_status.Text}");
            var reports = _farm.Reports;
            var fields = reports.Select(r => r.Field).ToArray();
            if (!_placed.SequenceEqual(fields))
            {
                _placed = fields;
                _rooms.Children.Clear();
                foreach (var removed in _sites.Keys.Except(fields).ToArray())
                    _sites.Remove(removed);
                foreach (var field in fields)
                {
                    if (!_sites.TryGetValue(field, out var room))
                        _sites[field] = room = new Room(_view);
                    room.Yard.Hut = HutFor(_farm.Machine.Active.IsRemote);
                    _rooms.Children.Add(room.Root);
                }
            }
            foreach (var report in reports)
                _sites[report.Field].Update(report, data, sprites, _farm.IsLive);
            _field.Update(_farm.Work, sprites);
        }
    }

    /// <summary>
    /// A farm's field (design 40 §4): the board's queue under its rooms, a row of plots per lane under the lane's sign,
    /// each item one tile (tall grass ready, a sheep grazing it given, a shut gate blocked), then a haystack with the
    /// lane's done count. Words alone without the art. A plot opens its card; a ready one offers to start an agent.
    /// </summary>
    internal sealed class WorkField
    {
        readonly ValleyCutawayView _view;
        readonly ValleyFarm _farm;
        readonly StackPanel _root = new() { Spacing = 4, Margin = new Thickness(0, 8, 0, 0), IsVisible = false };
        readonly Dictionary<int, Button> _plots = [];
        string _drawn = "";

        public WorkField(ValleyCutawayView view, ValleyFarm farm)
        {
            (_view, _farm) = (view, farm);
            _root.Name = "PastureWork";
        }

        public Control Root => _root;

        /// <summary>The plot buttons by item id, for tests.</summary>
        internal IReadOnlyDictionary<int, Button> Plots => _plots;

        public void Update(IReadOnlyList<WorkLane> work, bool sprites)
        {
            _root.IsVisible = work.Count > 0;
            // Built again only when what it shows changed, so a card open on a plot keeps its anchor.
            var drawn = (sprites ? "art|" : "words|") + string.Join("|", work.Select(l =>
                $"{l.Name}/{l.Done}/" + string.Join(",", l.Plots.Select(p => $"{p.Id}:{p.State}:{p.GivenTo}:{string.Join(".", p.WaitsOn)}:{p.Text}"))));
            if (drawn == _drawn)
                return;
            _drawn = drawn;
            _root.Children.Clear();
            _plots.Clear();
            AutomationProperties.SetName(_root, Fmt(Tr.Pasture_WorkField, _farm.Machine.Name));
            foreach (var lane in work)
                _root.Children.Add(Row(lane, sprites));
        }

        Control Row(WorkLane lane, bool sprites)
        {
            var name = new TextBlock { Text = lane.Name, FontWeight = FontWeight.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
            var sign = new Border { Padding = new Thickness(6, 2), HorizontalAlignment = HorizontalAlignment.Left, Child = name, Background = sprites ? Sign : null };
            SetInk(name, sprites ? Lettering : null);
            var plots = new WrapPanel { ItemSpacing = sprites ? 0 : 6, LineSpacing = sprites ? 0 : 4 };
            foreach (var plot in lane.Plots)
                plots.Children.Add(_plots[plot.Id] = Plot(plot, sprites));
            if (lane.Done > 0)
            {
                // The count on a sign of its own, as the lane's name, so it reads on the grass.
                var count = new TextBlock { Text = Fmt(Tr.Pasture_WorkDone, lane.Done) };
                SetInk(count, sprites ? Lettering : null);
                var label = new Border { Padding = new Thickness(6, 2), VerticalAlignment = VerticalAlignment.Center, Background = sprites ? Sign : null, Child = count };
                var hay = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(sprites ? 4 : 0, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                if (sprites)
                    hay.Children.Add(new Sprite(PastureSprites.HayBale, 2));
                hay.Children.Add(label);
                plots.Children.Add(hay);
            }
            return new StackPanel { Spacing = 2, Children = { sign, plots } };
        }

        Button Plot(WorkPlot plot, bool sprites)
        {
            var button = new Button
            {
                MinWidth = 0, MinHeight = 0, Background = Brushes.Transparent,
                Padding = new Thickness(sprites ? 0 : 4, sprites ? 0 : 2),
                Width = sprites ? HutYard.Tile : double.NaN, Height = sprites ? HutYard.Tile : double.NaN,
                Content = sprites
                    ? new PlotPicture(plot.State)
                    : new TextBlock { Text = $"#{plot.Id} {plot.Text} · {plot.StateText}", MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis },
            };
            AutomationProperties.SetName(button, $"#{plot.Id} {plot.Text}");
            AutomationProperties.SetItemStatus(button, plot.StateText);
            ToolTip.SetTip(button, $"#{plot.Id} {plot.Text}\n{plot.StateText}");
            button.Click += (_, _) => _view.ShowWork(_farm, plot, button);
            return button;
        }
    }

    /// <summary>
    /// A plot's picture: a patch of the path's soil, so each item reads as a plot of its own on the meadow, then tall tufts
    /// (ready), a grazing sheep (given) or a shut gate (blocked). Decoration only.
    /// </summary>
    internal sealed class PlotPicture : Control
    {
        const int Scale = 2;

        public PlotPicture(Workspaces.BoardItemState state)
        {
            State = state;
            IsHitTestVisible = false;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        internal Workspaces.BoardItemState State { get; }

        protected override Size MeasureOverride(Size availableSize) => new(HutYard.Tile, HutYard.Tile);

        public override void Render(DrawingContext context)
        {
            using (context.PushRenderOptions(PastureScene.Nearest))
            using (context.PushTransform(Matrix.CreateScale(Scale, Scale)))
            {
                context.FillRectangle(ValleyPictures.PathColor, new Rect(1, 1, SpriteSheet.Cell - 2, SpriteSheet.Cell - 2));
                switch (State)
                {
                    case Workspaces.BoardItemState.Given:
                        PastureScene.Draw(context, PastureSprites.GrazeRight, 0, 0, 0);
                        break;
                    case Workspaces.BoardItemState.Blocked:
                        PastureScene.Draw(context, PastureSprites.GateShut, 0, 0, 0);
                        break;
                    default:
                        PastureScene.Draw(context, PastureSprites.SpringTiles, 2, 0, 0);
                        break;
                }
            }
        }
    }

    /// <summary>
    /// A plot's card (design 40 §4): the item's words framed as an agent's, its state, and for a ready item on a connected
    /// computer, Start an agent on this, which only opens New terminal filled in.
    /// </summary>
    internal void ShowWork(ValleyFarm farm, WorkPlot plot, Control anchor)
    {
        if (!IsEffectivelyVisible)
            return;
        _card?.Hide();
        var caption = new TextBlock { Text = $"#{plot.Id} {plot.Text}", FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        var note = new TextBlock { Text = Tr.Board_AgentsNote, TextWrapping = TextWrapping.Wrap };
        var status = new TextBlock { Text = $"{plot.Lane} · {plot.StateText}", TextWrapping = TextWrapping.Wrap };
        var start = new Button { Name = "PastureWorkStart", IsVisible = plot.State == Workspaces.BoardItemState.Ready && farm.Machine.Connection.IsConnected }
            .WithIcon(Material.Icons.MaterialIconKind.Robot, Tr.Pasture_WorkStart);
        var panel = new Border
        {
            Padding = new Thickness(3),
            Child = new StackPanel { Width = 286, Spacing = 8, Children = { caption, note, status, start } },
        };
        panel.Bind(Border.BackgroundProperty, panel.GetResourceObservable("FiliSurfaceBrush"));
        var card = new Flyout { Placement = PlacementMode.Top, Content = panel };
        start.Click += async (_, _) =>
        {
            card.Hide();
            await _main.StartOnWorkAsync(farm.Machine, plot);
        };
        card.Opened += (_, _) => { if (start.IsVisible) start.Focus(NavigationMethod.Tab); };
        card.Closed += (_, _) =>
        {
            if (_card == card)
                _card = null;
        };
        _card = card;
        card.ShowAt(anchor);
    }

    /// <summary>The gap between two rooms on a farm, in screen pixels: half a fence tile.</summary>
    public const double RoomGap = HutYard.Tile / 2;

    /// <summary>
    /// A room's hut: the same for every workspace on one computer (owner, 2026-12-14), windowed on this one, timber on
    /// another, so a farm reads as one place; never by a workspace's place in the list, which moves when they do.
    /// </summary>
    internal static SpriteAnimation HutFor(bool remote) => remote ? PastureSprites.TimberHut : PastureSprites.WindowHut;

    sealed class Room(ValleyCutawayView view)
    {
        public HutYard Yard { get; } = new();
        readonly TextBlock _name = new() { FontWeight = FontWeight.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly WrapPanel _floor = new();
        readonly Border _label = new() { Background = Sign, Padding = new Thickness(6, 2), HorizontalAlignment = HorizontalAlignment.Left };
        readonly Dictionary<ValleySessionKey, (Button Button, Border Badge, Icons.PixelIcon Icon, TextBlock Name, PenSheep Sheep)> _buttons = [];
        Grid? _root;
        ValleySessionKey[] _ordered = [];

        public Grid Root => _root ??= Build();

        Grid Build()
        {
            _label.Child = _name;
            // The floor starts one tile in from the fence, so every sheep stands on a tile the fence is drawn on, and
            // the yard is as big as its sheep need: the rails round their rows, as wide as the widest (one tile, when it
            // has none; never narrower than its name), wrapping where its column ends.
            var floor = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(HutYard.Tile),
                MinHeight = HutYard.Tile,
                MinWidth = HutYard.Tile,
                Children = { _floor },
            };
            Grid.SetRow(Yard, 1);
            Grid.SetRow(floor, 1);
            var root = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                RowDefinitions = new("Auto,*"), Children = { _label, Yard, floor },
            };
            root.SizeChanged += (_, _) => OverHut();
            _label.SizeChanged += (_, _) => OverHut();
            return root;
        }

        /// <summary>Centres the workspace's name over its hut (or at the left, without the art).</summary>
        void OverHut()
        {
            var width = _root?.Bounds.Width ?? 0;
            _label.MaxWidth = Math.Max(0, width);
            var left = Yard.IsVisible ? HutYard.HutCentre(width) - _label.Bounds.Width / 2 : 0;
            _label.Margin = new Thickness(Math.Clamp(left, 0, Math.Max(0, width - _label.Bounds.Width)), 0, 0, 0);
        }

        public void Update(ValleyFieldReport report, ValleyResearch data, bool sprites, bool live)
        {
            _name.Text = report.Name;
            _label.Background = sprites ? Sign : null;
            SetInk(_name, sprites ? Lettering : null);
            Yard.IsVisible = sprites;
            OverHut();
            Yard.Opacity = live ? 1 : 0.42;
            Yard.Accent = report.Field.Accent;
            // With the art each sheep sizes itself in whole tiles; the words alone keep even columns.
            _floor.ItemWidth = sprites ? double.NaN : 140;
            _floor.ItemHeight = sprites ? double.NaN : 58;
            // Spot keeps the order stable; the sheep stand side by side, a missing one leaving no gap.
            var spots = report.Sheep.OrderBy(s => s.Spot).Where(s => data.Find(s.Key) is not null).Select(s => s.Key).ToArray();
            if (!_ordered.SequenceEqual(spots))
            {
                _ordered = spots;
                _floor.Children.Clear();
                foreach (var key in _buttons.Keys.Except(spots).ToArray())
                    _buttons.Remove(key);
                foreach (var key in spots)
                {
                    if (!_buttons.TryGetValue(key, out var marker))
                    {
                        // The terminal's state icon, as the sidebar draws it, on a patch of the theme's surface so it reads on grass.
                        var icon = new Icons.PixelIcon { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                        var badge = new Border { Padding = new Thickness(1), Child = icon };
                        badge.Bind(Border.BackgroundProperty, badge.GetResourceObservable("FiliSurfaceBrush"));
                        AutomationProperties.SetAccessibilityView(badge, AccessibilityView.Raw);
                        AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
                        var name = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                        var sheep = new PenSheep();
                        // The sheep fills its tile, its state icon on the top-right corner; without the art, the icon and the name.
                        var button = new Button { MinWidth = 0, MinHeight = 0, Background = Brushes.Transparent,
                            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
                            Content = new Panel { Children = { sheep, badge, name } } };
                        button.Click += (_, _) => view.ShowPreview(key);
                        _buttons[key] = marker = (button, badge, icon, name, sheep);
                    }
                    _floor.Children.Add(marker.Button);
                }
            }
            for (var place = 0; place < spots.Length; place++)
            {
                var key = spots[place];
                var (button, badge, icon, name, sheep) = _buttons[key];
                sheep.GrazesLeft = PenSheep.GrazesLeftAt(place);
                var session = data.Find(key)!;
                // The same icon and colour as the terminal's row in the sidebar (quiet while its farm is out of reach);
                // the words are the button's status and tooltip.
                icon.Art = ShellConverters.StatePixelArt(session.State);
                icon.Foreground = ShellConverters.StateBrush.Convert(live ? session.State : TerminalDisplayState.NoStatus,
                    typeof(IBrush), null, CultureInfo.InvariantCulture) as IBrush;
                badge.IsVisible = icon.Art is not null;
                badge.HorizontalAlignment = sprites ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                badge.VerticalAlignment = sprites ? VerticalAlignment.Top : VerticalAlignment.Center;
                name.IsVisible = !sprites;
                name.Text = session.Name;
                name.Margin = new Thickness(badge.IsVisible ? 18 : 0, 0, 0, 0);
                name.MaxWidth = 136 - name.Margin.Left;
                button.Padding = new Thickness(sprites ? 0 : 2);
                sheep.IsVisible = sprites;
                sheep.Opacity = live ? 1 : 0.55;
                sheep.Pose = sprites ? PenSheep.Of(session.Activity, live) : PenSheep.Poses.Still;
                button.Width = sprites ? HutYard.Tile : double.NaN;
                button.Height = sprites ? HutYard.Tile : double.NaN;
                var state = $"{ValleyStudyView.Connection(session)} · {ValleyStudyView.Status(session.Activity)}";
                AutomationProperties.SetName(button, $"{session.Name} · {session.Location}");
                AutomationProperties.SetItemStatus(button, state);
                ToolTip.SetTip(button, $"{session.Caption}\n{state}");
                view._agents[key] = button;
            }
        }
    }

    /// <summary>
    /// A sheep in its yard, drawn sharp at the fence's two screen pixels to an art pixel: standing still, grazing
    /// side-on while its agent works, pacing two steps to and fro on its tile while it waits for the person, or
    /// hopping three times every five seconds once its agent is done (owner, 2026-12-13). They move on
    /// <see cref="Icons.PixelMotion"/> (still while motion is off); decoration only, so a screen reader skips it and
    /// its button says the facts.
    /// </summary>
    internal sealed class PenSheep : Control, Icons.IPixelStepper
    {
        internal enum Poses { Still, Graze, Pace, Hop }

        const int Scale = 2, Cell = SpriteSheet.Cell;
        /// <summary>
        /// Art pixels a pacing sheep moves a step, and clock steps per step. Its art leaves two empty pixels each side
        /// of the cell, so a step either way from the middle keeps it on its own tile.
        /// </summary>
        const int Stride = 2, StepTicks = 2;
        /// <summary>A pace, from the middle: a step right and back, a step left and back (two steps each way, round).</summary>
        static readonly int[] Walk = [0, Stride, 0, -Stride];
        /// <summary>Steps per frame of a grazing jaw: slower than the clock, a chew, not a flicker.</summary>
        const int Chew = 3;
        /// <summary>
        /// One hop, a clock step a frame: art pixels the sheep is lifted, from the ground and back.
        /// </summary>
        static readonly int[] Hop = [0, -2, -HopHeight, -2];
        /// <summary>
        /// The highest a hop goes, in art pixels, and it touches no other drawing: the standing art leaves two empty
        /// rows above it, a sheep's art two below it in the tile above, and the fence's rail five inside its own.
        /// </summary>
        internal const int HopHeight = 4;
        /// <summary>Hops in a burst, and the clock steps it then stands: 36 × 140 ms, about five seconds.</summary>
        const int Hops = 3, RestTicks = 36;
        static readonly SpriteAnimation WalkRight = new(PastureSprites.Sheep, (int)Facing.Right, 4);
        static readonly SpriteAnimation WalkLeft = new(PastureSprites.Sheep, (int)Facing.Left, 4);

        Poses _pose;
        bool _attached;
        /// <summary>The clock step it started hopping at, so it hops at once and in its own time; and the lift last drawn.</summary>
        long _hopSince;
        int _drawnLift;

        public PenSheep()
        {
            IsHitTestVisible = false;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        internal Poses Pose
        {
            get => _pose;
            set
            {
                if (_pose == value)
                    return;
                _pose = value;
                _hopSince = Icons.PixelMotion.Tick;
                Listen();
                InvalidateMeasure();
                InvalidateVisual();
            }
        }

        bool _grazesLeft;

        /// <summary>Which way it faces to graze; see <see cref="GrazesLeftAt"/>.</summary>
        internal bool GrazesLeft
        {
            get => _grazesLeft;
            set
            {
                if (_grazesLeft == value)
                    return;
                _grazesLeft = value;
                InvalidateVisual();
            }
        }

        /// <summary>Grazing sheep take turns which way they face along a yard's row (first right), so neighbours face each other.</summary>
        internal static bool GrazesLeftAt(int place) => place % 2 == 1;

        /// <summary>A working agent's sheep grazes, one waiting for the person paces, a done one hops; on a farm out of reach, all stand still.</summary>
        internal static Poses Of(ValleyActivity activity, bool live) => !live ? Poses.Still : activity switch
        {
            ValleyActivity.Working => Poses.Graze,
            ValleyActivity.Question or ValleyActivity.Permission or ValleyActivity.Blocked => Poses.Pace,
            ValleyActivity.Done => Poses.Hop,
            _ => Poses.Still,
        };

        /// <summary>
        /// How high a hopping sheep is lifted (art pixels, negative up) <paramref name="ticks"/> clock steps after it
        /// started: three hops, then it stands about five seconds, round again.
        /// </summary>
        internal static int HopAt(long ticks)
        {
            var at = (int)(Math.Max(0, ticks) % (Hops * Hop.Length + RestTicks));
            return at < Hops * Hop.Length ? Hop[at % Hop.Length] : 0;
        }

        /// <summary>The lift to draw now: none while motion is off.</summary>
        internal int Lift => Icons.PixelMotion.Enabled ? HopAt(Icons.PixelMotion.Tick - _hopSince) : 0;

        /// <summary>
        /// Where a pacing sheep stands at clock step <paramref name="tick"/>, in art pixels from the middle of its tile,
        /// and whether it faces right (the way it just walked): two steps one way, two back, never off its own tile.
        /// It rests in the middle, facing right, while motion is off.
        /// </summary>
        internal static (int X, bool Right) PaceAt(long tick)
        {
            var step = (int)(tick / StepTicks % Walk.Length);
            return (Walk[step], step < 2);
        }

        protected override Size MeasureOverride(Size availableSize) => new(HutYard.Tile, HutYard.Tile);

        public override void Render(DrawingContext context)
        {
            var tick = Icons.PixelMotion.Tick;
            using (context.PushRenderOptions(PastureScene.Nearest))
            using (context.PushTransform(Matrix.CreateScale(Scale, Scale)))
            {
                switch (_pose)
                {
                    case Poses.Graze:
                        PastureScene.Draw(context, _grazesLeft ? PastureSprites.GrazeLeft : PastureSprites.GrazeRight, (int)(tick / Chew), 0, 0);
                        break;
                    case Poses.Pace:
                        var (x, right) = PaceAt(tick);
                        PastureScene.Draw(context, right ? WalkRight : WalkLeft, (int)tick, x, 0);
                        break;
                    case Poses.Hop:
                        _drawnLift = Lift;
                        PastureScene.Draw(context, PastureSprites.SheepStill, 0, 0, _drawnLift);
                        break;
                    default:
                        PastureScene.Draw(context, PastureSprites.SheepStill, 0, 0, 0);
                        break;
                }
            }
        }

        public void Step()
        {
            // A hopping sheep standing between bursts looks the same each step: redraw only when it moves.
            if (!PastureScene.Hidden(this) && (_pose != Poses.Hop || Lift != _drawnLift))
                InvalidateVisual();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _attached = true;
            Listen();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _attached = false;
            Listen();
            base.OnDetachedFromVisualTree(e);
        }

        /// <summary>Only a sheep on screen that moves keeps the clock running.</summary>
        void Listen()
        {
            if (_attached && _pose != Poses.Still)
                Icons.PixelMotion.Register(this);
            else
                Icons.PixelMotion.Unregister(this);
        }
    }

    /// <summary>
    /// A workspace's hut with its yard: the hut stands in the middle of the top side and the fence leaves its one
    /// wall, runs round the yard and comes back to the other, the gate under the hut flying the workspace's colour.
    /// Drawn sharp at two screen pixels to an art pixel; decoration only, so a screen reader skips it.
    /// </summary>
    internal sealed class HutYard : Control
    {
        const int Scale = 2;
        const int Cell = PastureScene.Fence;
        /// <summary>One fence tile in screen pixels: the rail round the yard takes one, and a sheep stands on one.</summary>
        public const double Tile = Cell * Scale;

        SpriteAnimation _hut = PastureSprites.WindowHut;
        int? _accent;

        public HutYard()
        {
            IsHitTestVisible = false;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        public SpriteAnimation Hut { get => _hut; set { if (_hut != value) { _hut = value; InvalidateVisual(); } } }
        public int? Accent { get => _accent; set { if (_accent != value) { _accent = value; InvalidateVisual(); } } }

        /// <summary>Where the hut stands, in art pixels: on the fence's grid, mid-way along the top.</summary>
        internal static int HutAt(int width) => Math.Max(Cell, width / 2 / Cell * Cell);

        /// <summary>The hut's middle in screen pixels, for a yard <paramref name="width"/> screen pixels wide.</summary>
        internal static double HutCentre(double width) => (HutAt((int)Math.Floor(width / Scale)) + Cell / 2.0) * Scale;

        /// <summary>The top rail's cells, in art pixels: from each corner up to the hut's walls, none under the hut.</summary>
        internal static IEnumerable<int> TopRail(int width)
        {
            var hut = HutAt(width);
            return PastureScene.Cells(width - Cell).Where(x => x + Cell <= hut || x >= hut + Cell);
        }

        public override void Render(DrawingContext context)
        {
            var (w, h) = ((int)Math.Floor(Bounds.Width / Scale), (int)Math.Floor(Bounds.Height / Scale));
            if (w < 3 * Cell || h < 2 * Cell)
                return;
            var (right, bottom, hut) = (w - Cell, h - Cell, HutAt(w));
            using (context.PushRenderOptions(PastureScene.Nearest))
            using (context.PushTransform(Matrix.CreateScale(Scale, Scale)))
            {
                // The sides first, from the top rail's cell to the bottom rail's, the last post ending at the bottom
                // rail whatever the yard's height; then the rails, their corners joining the posts.
                foreach (var y in SidePosts(bottom))
                {
                    PastureScene.Draw(context, PastureSprites.FenceDown, 0, 0, y);
                    PastureScene.Draw(context, PastureSprites.FenceDown, 0, right, y);
                }
                foreach (var x in TopRail(w))
                    Rail(context, x, 0, x == 0, x == right, top: true);
                foreach (var x in PastureScene.Cells(right).Where(x => x != hut))
                    Rail(context, x, bottom, x == 0, x == right, top: false);
                PastureScene.Draw(context, PastureSprites.GateShut, 0, hut, bottom);
                if (_accent is { } accent)
                    context.FillRectangle(IdentityPalette.Fill(accent), new Rect(hut + Cell - 6, bottom + 1, 4, 3));
                PastureScene.Draw(context, _hut, 0, hut, 0);
            }
        }

        /// <summary>
        /// Where the side posts go, in art pixels, for a bottom rail at <paramref name="bottom"/>: one cell under the top
        /// rail on, the last ending exactly at the bottom rail (a post is a whole cell tall, so it may overlap the one
        /// before it), none when the rails touch.
        /// </summary>
        internal static IEnumerable<int> SidePosts(int bottom) =>
            bottom <= Cell ? Enumerable.Empty<int>() : PastureScene.Cells(Math.Max(0, bottom - 2 * Cell)).Select(y => y + Cell);

        // The fence tiles' own pixels: the rail tile's post is columns 6 to 10, its rails rows 6 to 12; the post tile is
        // columns 6 to 9, the whole cell tall.
        const int PostLeft = 6, PostEnd = 11;

        /// <summary>
        /// One cell of a rail; a corner is an L, not a rail running past it: the rail only on the yard's side of its post
        /// (none sticking out), and the side's post carried on to it from below (top corners) or above (bottom corners).
        /// </summary>
        static void Rail(DrawingContext context, int x, int y, bool leftCorner, bool rightCorner, bool top)
        {
            if (!leftCorner && !rightCorner)
            {
                PastureScene.Draw(context, PastureSprites.FenceAcross, 0, x, y);
                return;
            }
            var stub = top ? new PixelRect(0, 12, Cell, Cell - 12) : new PixelRect(0, 0, Cell, 6);
            PastureScene.DrawPart(context, PastureSprites.FenceDown, stub, x, y + stub.Y);
            var rail = leftCorner ? new PixelRect(PostLeft, 0, Cell - PostLeft, Cell) : new PixelRect(0, 0, PostEnd, Cell);
            PastureScene.DrawPart(context, PastureSprites.FenceAcross, rail, x + rail.X, y);
        }
    }

    /// <summary>One sprite frame drawn sharp at a whole-number scale; decoration only, so a screen reader skips it.</summary>
    sealed class Sprite : Control
    {
        readonly SpriteAnimation _sprite;
        readonly int _scale;

        public Sprite(SpriteAnimation sprite, int scale)
        {
            (_sprite, _scale) = (sprite, scale);
            Width = Height = SpriteSheet.Cell * scale;
            IsHitTestVisible = false;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        public override void Render(DrawingContext context)
        {
            using (context.PushRenderOptions(PastureScene.Nearest))
            using (context.PushTransform(Matrix.CreateScale(_scale, _scale)))
                PastureScene.Draw(context, _sprite, 0, 0, 0);
        }
    }

    static IBrush Brush(string color) => new SolidColorBrush(Color.Parse(color));
}
