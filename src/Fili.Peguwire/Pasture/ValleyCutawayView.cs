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
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

internal sealed class ValleyCutawayView : UserControl
{
    const double SignHeight = 68, HouseSize = 3 * SpriteSheet.Cell, HeaderGap = 4;
    const double PathTop = 12 + SignHeight + HeaderGap + HouseSize + 6, PathHeight = 14;
    static readonly IBrush Sign = Brush("#30483a");
    static readonly IBrush Lettering = Brush("#fff1cb");
    static readonly IBrush Fog = Brush("#a9bfba");
    static readonly IBrush Cleared = Brush("#d0d5c6");
    static readonly IBrush Permission = Brush("#f5ab97");
    static readonly IBrush Attention = Brush("#fee2a0");
    static readonly IBrush Ink = Brush("#25232d");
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
    ValleyFarm[] _layout = [];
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
        var open = new Button { Content = Tr.Pasture_OpenTerminal };
        var read = new Button { Content = Tr.Pasture_StudyRead };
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
        if (!_layout.SequenceEqual(locations))
        {
            _layout = locations;
            _land.Children.Clear();
            _land.RowDefinitions.Clear();
            _rivers.Clear();
            Grid.SetColumnSpan(_meadow, 3);
            Grid.SetRowSpan(_meadow, int.MaxValue);
            _land.Children.Add(_meadow);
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
        readonly Grid _rooms = new() { ColumnDefinitions = new("*,*"), ColumnSpacing = 5, RowSpacing = 8 };
        readonly Border _fog = new() { IsHitTestVisible = false, Background = Fog };
        readonly Dictionary<PaddockViewModel, Room> _sites = [];
        readonly ValleyPictures.BridgePicture _bridge = new();
        readonly TextBlock _routeText = new() { FontSize = 11, FontWeight = FontWeight.Bold };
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
            var deck = new Panel
            {
                Height = _bridge.Height, Margin = _bridge.Margin, VerticalAlignment = VerticalAlignment.Top, ZIndex = _bridge.ZIndex + 1,
                Children = { _route },
            };
            Crossing = new Grid { ZIndex = 1, Children = { _bridge, deck } };
            _title = new TextBlock { Text = farm.Machine.Name, FontSize = 20, FontWeight = FontWeight.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
            _retry = new Button { Content = Tr.Main_Reconnect, Command = farm.Machine.Connection.RetryCommand, IsVisible = false };
            var line = new Grid { ColumnDefinitions = new("*,Auto"), MinHeight = 40, ColumnSpacing = 8, Children = { _title, _retry } };
            Grid.SetColumn(_retry, 1);
            _sign = new Border { Padding = new Thickness(8, 4), Height = SignHeight, HorizontalAlignment = HorizontalAlignment.Left,
                Child = new StackPanel { Children = { line, _status } } };
            _rooms.Margin = new Thickness(0, PathHeight + 6, 0, 0);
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
                _rooms.RowDefinitions.Clear();
                foreach (var removed in _sites.Keys.Except(fields).ToArray())
                    _sites.Remove(removed);
                for (var i = 0; i < fields.Length; i++)
                {
                    var field = fields[i];
                    if (!_sites.TryGetValue(field, out var room))
                        _sites[field] = room = new Room(_view);
                    var outdoors = i >= 2;
                    room.Yard.Hut = outdoors ? PastureSprites.StrawHut : _farm.Machine.Active.IsRemote ? PastureSprites.TimberHut : PastureSprites.WindowHut;
                    room.Root.MinHeight = outdoors ? 140 : 186;
                    if (i % 2 == 0 || outdoors)
                        _rooms.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                    Grid.SetRow(room.Root, outdoors && i >= 2 ? i - 1 : i / 2);
                    Grid.SetColumn(room.Root, outdoors ? 0 : i % 2);
                    Grid.SetColumnSpan(room.Root, outdoors ? 2 : 1);
                    _rooms.Children.Add(room.Root);
                }
            }
            foreach (var report in reports)
                _sites[report.Field].Update(report, data, sprites, _farm.IsLive);
        }
    }

    sealed class Room(ValleyCutawayView view)
    {
        public HutYard Yard { get; } = new();
        readonly TextBlock _name = new() { FontWeight = FontWeight.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly WrapPanel _floor = new() { ItemWidth = 76, ItemHeight = 58 };
        readonly Border _label = new() { Background = Sign, Padding = new Thickness(6, 2), HorizontalAlignment = HorizontalAlignment.Left };
        readonly Dictionary<ValleySessionKey, (Button Button, TextBlock Cue, Control Sheep)> _buttons = [];
        Grid? _root;
        (ValleySessionKey Key, int Spot)[] _ordered = [];

        public Grid Root => _root ??= Build();

        Grid Build()
        {
            _label.Child = _name;
            var floor = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(HutYard.Inset, HutYard.Roof, HutYard.Inset, HutYard.Inset),
                Children = { _floor },
            };
            Grid.SetRow(Yard, 1);
            Grid.SetRow(floor, 1);
            var root = new Grid { MinHeight = 186, RowDefinitions = new("Auto,*"), Children = { _label, Yard, floor } };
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
            _floor.ItemWidth = sprites ? 76 : 140;
            var spots = report.Sheep.OrderBy(s => s.Spot).Where(s => data.Find(s.Key) is not null).Select(s => (s.Key, s.Spot)).ToArray();
            if (!_ordered.SequenceEqual(spots))
            {
                _ordered = spots;
                _floor.Children.Clear();
                foreach (var key in _buttons.Keys.Except(spots.Select(s => s.Key)).ToArray())
                    _buttons.Remove(key);
                foreach (var (key, spot) in spots)
                {
                    while (_floor.Children.Count < spot)
                        _floor.Children.Add(new Border { IsHitTestVisible = false });
                    if (!_buttons.TryGetValue(key, out var marker))
                    {
                        var cue = new TextBlock
                        {
                            FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center,
                            Padding = new Thickness(2, 1), TextTrimming = TextTrimming.CharacterEllipsis,
                        };
                        var sheep = new BuildingPicture(PastureSprites.SheepStill, tree: false)
                        { Width = 32, Height = 32, HorizontalAlignment = HorizontalAlignment.Center };
                        var button = new Button { Padding = new Thickness(2), Background = Brushes.Transparent,
                            HorizontalContentAlignment = HorizontalAlignment.Stretch,
                            Content = new StackPanel { Children = { cue, sheep } } };
                        button.Click += (_, _) => view.ShowPreview(key);
                        _buttons[key] = marker = (button, cue, sheep);
                    }
                    _floor.Children.Add(marker.Button);
                }
            }
            foreach (var (key, _) in spots)
            {
                var (button, cue, sheep) = _buttons[key];
                var session = data.Find(key)!;
                var glyph = session.Activity switch
                {
                    ValleyActivity.Question => "?", ValleyActivity.Permission => "!", ValleyActivity.Error => "×",
                    ValleyActivity.Blocked => "…", ValleyActivity.Working => "›", ValleyActivity.Done => "✓", _ => "",
                };
                var label = session.Activity switch
                {
                    ValleyActivity.Question => Tr.Pasture_CutawayQuestion,
                    ValleyActivity.Permission => Tr.Pasture_CutawayPermission,
                    _ => "",
                };
                cue.Text = !sprites ? $"{glyph} {session.Name}" : label.Length == 0 ? glyph : $"{glyph} {label}";
                cue.MinHeight = 20;
                cue.MinWidth = sprites && glyph.Length != 0 ? 20 : 0;
                cue.TextAlignment = TextAlignment.Center;
                cue.Background = !sprites || glyph.Length == 0 ? null : !live ? Cleared :
                    session.Activity == ValleyActivity.Permission ? Permission :
                    session.NeedsAttention ? Attention : Cleared;
                SetInk(cue, sprites ? Ink : null);
                cue.FontSize = sprites ? 10 : 14;
                cue.MaxWidth = sprites ? 72 : 136;
                sheep.IsVisible = sprites;
                sheep.Opacity = live ? 1 : 0.55;
                var state = $"{ValleyStudyView.Connection(session)} · {ValleyStudyView.Status(session.Activity)}";
                AutomationProperties.SetName(button, $"{session.Name} · {session.Location}");
                AutomationProperties.SetItemStatus(button, state);
                ToolTip.SetTip(button, $"{session.Caption}\n{state}");
                view._agents[key] = button;
            }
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
        /// <summary>Screen pixels from a side or the bottom to inside the fence's rail.</summary>
        public const double Inset = 11 * Scale;
        /// <summary>Screen pixels the hut takes at the top.</summary>
        public const double Roof = Cell * Scale;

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
                foreach (var x in TopRail(w))
                    PastureScene.Draw(context, PastureSprites.FenceAcross, 0, x, 0);
                foreach (var x in PastureScene.Cells(right).Where(x => x != hut))
                    PastureScene.Draw(context, PastureSprites.FenceAcross, 0, x, bottom);
                foreach (var y in PastureScene.Cells(bottom).Where(y => y > 0 && y < bottom))
                {
                    PastureScene.Draw(context, PastureSprites.FenceDown, 0, 0, y);
                    PastureScene.Draw(context, PastureSprites.FenceDown, 0, right, y);
                }
                PastureScene.Draw(context, PastureSprites.GateShut, 0, hut, bottom);
                if (_accent is { } accent)
                    context.FillRectangle(IdentityPalette.Fill(accent), new Rect(hut + Cell - 6, bottom + 1, 4, 3));
                PastureScene.Draw(context, _hut, 0, hut, 0);
            }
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
