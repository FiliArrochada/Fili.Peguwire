using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Fili.Peguwire.Shell;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

internal enum ValleyOverlay { Overview, Attention, Connectivity }

internal sealed class ValleyView : UserControl
{
    readonly MainViewModel _main;
    readonly ValleyState _state;
    readonly WrapPanel _farms = new() { ItemSpacing = 6, LineSpacing = 6 };
    readonly Grid _map = new();
    readonly GrassPicture _grass = new();
    readonly Dictionary<ValleyFarm, FarmSite> _sites = [];
    readonly TextBlock _waiting = Words("");
    readonly Button _open = new() { Content = Tr.Pasture_OpenTerminal };
    readonly ScrollViewer _scroll;
    readonly LayoutTransformControl? _zoom;
    readonly Border _river = new() { IsHitTestVisible = false, Background = Water };
    readonly TextBlock _device = Words(Tr.Main_ThisComputer);
    ValleyFarm? _selected;
    bool _renderedSprites;
    bool? _wide;
    double? _researchWidth;
    readonly Dictionary<Button, (Func<ValleySessionKey> Key, Control Picture, TextBlock Label)> _markers = [];
    readonly Dictionary<TextBlock, (PaddockViewModel Field, bool Live, TextBlock Name)> _fieldMarkers = [];
    ValleySessionKey? _agent;
    ValleyOverlay _overlay;
    internal event Action<ValleySessionKey>? Inspect;
    internal event Func<ValleySessionKey, Task>? OpenResearchTerminal;
    internal static readonly IBrush Water = new SolidColorBrush(Color.FromRgb(74, 127, 135));
    internal static readonly IBrush PathColor = new SolidColorBrush(Color.FromRgb(205, 173, 115));

    public ValleyView(MainViewModel main, ValleyState state)
    {
        (_main, _state) = (main, state);
        AutomationProperties.SetName(_farms, Tr.Pasture_ValleyFarms);
        _open.Click += async (_, _) =>
        {
            if (_state.Waiting.FirstOrDefault() is { } target)
            {
                if (target.Owner is { } owner && OpenResearchTerminal is { } open)
                    await open(ValleySessionKey.Of(owner, target));
                else
                    await _main.OpenValleyTerminalAsync(target);
            }
        };
        if (state.Research is not null)
            _zoom = new LayoutTransformControl { Child = _map };
        _scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = state.Research is null
                ? Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled : Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = (Control?)_zoom ?? _map,
        };
        _scroll.SizeChanged += (_, _) =>
        {
            if (_zoom is not null && _scroll.Bounds.Width > 0)
                _map.Width = _scroll.Bounds.Width;
            LayoutMap();
        };
        Content = new DockPanel
        {
            Margin = new Thickness(12),
            Children =
            {
                new StackPanel
                {
                    [DockPanel.DockProperty] = Dock.Top,
                    Margin = new Thickness(0, 0, 0, 10),
                    Spacing = 4,
                    Children = { new TextBlock { Text = Tr.Pasture_Valley, Classes = { "h6" } }, _waiting, _open, _farms },
                },
                _scroll,
            },
        };
        ActualThemeVariantChanged += (_, _) => Update();
        Update();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _state.Changed += Update;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _state.Changed -= Update;
        base.OnDetachedFromVisualTree(e);
    }

    internal void FocusEntry()
    {
        if (_open.IsVisible)
            _open.Focus(NavigationMethod.Tab);
        else
            _farms.Children.OfType<Button>().FirstOrDefault(b => b.Tag == _selected)?.Focus(NavigationMethod.Tab);
    }

    internal void SetResearchContext(ValleyOverlay overlay, ValleySessionKey? agent)
    {
        (_overlay, _agent) = (overlay, agent);
        UpdateMarkers();
    }

    internal void SetResearchViewportWidth(double width)
    {
        _researchWidth = width;
        LayoutMap();
    }

    internal void SetResearchZoom(double scale)
    {
        if (_zoom is not null)
            _zoom.LayoutTransform = scale == 1 ? null : new ScaleTransform(scale, scale);
    }

    internal Vector Camera
    {
        get => _scroll.Offset;
        set => _scroll.Offset = value;
    }

    internal void Locate(ValleySessionKey key)
    {
        if (_state.Farms.FirstOrDefault(f => f.Machine == key.Machine) is { } farm)
        {
            Select(farm);
            if (_markers.FirstOrDefault(m => m.Value.Key() == key).Key is { } marker)
            {
                marker.BringIntoView();
                marker.Focus(NavigationMethod.Tab);
            }
        }
    }

    void UpdateMarkers()
    {
        if (_state.Research is not { } research)
            return;
        var sessions = research.Sessions.ToDictionary(s => s.Key);
        foreach (var (button, marker) in _markers)
            if (sessions.TryGetValue(marker.Key(), out var session))
                UpdateMarker(button, marker.Picture, marker.Label, session);
        var waiting = research.Sessions.Where(s => s.NeedsAttention).ToLookup(s => (s.Key.Machine, s.WorkspaceId));
        var selection = _agent is { } key ? research.Find(key) : null;
        foreach (var (badge, marker) in _fieldMarkers)
        {
            var field = marker.Field;
            var count = field.Owner is { } owner ? waiting[(owner, field.WorkspaceId)].Count() : 0;
            badge.Text = marker.Live && count > 0 ? Fmt(Tr.Pasture_StudyInbox, count) : "";
            marker.Name.TextDecorations = selection is not null && field.Owner == selection.Key.Machine
                && field.WorkspaceId == selection.WorkspaceId ? TextDecorations.Underline : null;
        }
    }

    void UpdateMarker(Button button, Control picture, TextBlock label, ValleySession s)
    {
        var selected = s.Key == _agent;
        var status = ValleyStudyView.Status(s.Activity);
        var live = s.Live ? status : $"{ValleyStudyView.Connection(s)} · {status}";
        var badge = s.Activity switch
        {
            ValleyActivity.Question => "?", ValleyActivity.Permission => "!",
            ValleyActivity.Error => "×", ValleyActivity.Blocked => "…", _ => "",
        };
        label.Text = _overlay == ValleyOverlay.Connectivity ? (s.Live ? "●" : "○") : badge;
        picture.Opacity = selected || (s.Live && _overlay != ValleyOverlay.Connectivity &&
            (_overlay != ValleyOverlay.Attention || s.NeedsAttention)) ? 1 : 0.42;
        button.Classes.Set("accent", selected);
        AutomationProperties.SetName(button, $"{s.Name} · {s.Location}");
        AutomationProperties.SetItemStatus(button, selected ? $"{Tr.Pasture_ValleySelected} · {live}" : live);
        ToolTip.SetTip(button, $"{s.Caption}\n{live}");
    }

    void ResearchMarker(Button button, Control picture, Func<ValleySessionKey> key)
    {
        var label = Words("");
        label.FontWeight = FontWeight.Bold;
        label.Width = 16;
        var marker = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, Children = { picture, label } };
        button.Content = marker;
        button.AttachedToVisualTree += (_, _) =>
        {
            _markers[button] = (key, picture, label);
            if (_state.Research?.Find(key()) is { } s)
                UpdateMarker(button, picture, label, s);
        };
        button.DetachedFromVisualTree += (_, _) => _markers.Remove(button);
        button.Click += (_, _) =>
        {
            var selected = key();
            _selected = _state.Farms.FirstOrDefault(f => f.Machine == selected.Machine);
            Update();
            Inspect?.Invoke(selected);
        };
    }

    static TextBlock Words(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    void Select(ValleyFarm farm)
    {
        _selected = farm;
        Update();
        _sites[farm].Sign.BringIntoView();
    }

    void Update()
    {
        var target = _state.Waiting.FirstOrDefault();
        _open.IsVisible = target is not null;
        _waiting.Text = target is null ? Tr.Notice_NothingNeedsYou
            : Fmt(Tr.Pasture_ValleyWaiting, target.StateText, target.Title, target.Owner!.Name);
        AutomationProperties.SetName(_open, $"{Tr.Pasture_OpenTerminal}: {_waiting.Text}");
        if (_selected is null || !_state.Farms.Contains(_selected))
            _selected = _state.Farms.FirstOrDefault();
        var sprites = PastureScene.UsesSprites(this);
        if (!_farms.Children.Select(c => ((Button)c).Tag).SequenceEqual(_state.Farms))
        {
            _farms.Children.Clear();
            foreach (var farm in _state.Farms)
            {
                var jump = new Button { Tag = farm, Content = Words(farm.Machine.Name) };
                jump.Bind(Button.BorderBrushProperty, jump.GetResourceObservable("FiliPrimaryBrush"));
                AutomationProperties.SetName(jump, farm.Machine.Name);
                jump.Click += (_, _) => Select(farm);
                _farms.Children.Add(jump);
            }
        }
        foreach (var button in _farms.Children.OfType<Button>())
        {
            button.BorderThickness = new Thickness(button.Tag == _selected ? 2 : 0);
            button.Margin = new Thickness(button.Tag == _selected ? 0 : 2);
            AutomationProperties.SetItemStatus(button, button.Tag == _selected ? Tr.Pasture_ValleySelected : "");
        }
        var changed = _renderedSprites != sprites;
        _renderedSprites = sprites;
        foreach (var removed in _sites.Keys.Except(_state.Farms).ToArray())
        {
            _map.Children.Remove(_sites[removed].Ground);
            _map.Children.Remove(_sites[removed].Bridge);
            _sites.Remove(removed);
            changed = true;
        }
        foreach (var farm in _state.Farms)
        {
            if (!_sites.TryGetValue(farm, out var site))
            {
                _sites.Add(farm, site = new(this, farm));
                _map.Children.Add(site.Ground);
                _map.Children.Add(site.Bridge);
                changed = true;
            }
            site.Update(sprites);
        }
        LayoutMap(changed);
        UpdateMarkers();
    }

    void LayoutMap(bool changed = false)
    {
        var wide = _researchWidth is { } width ? width >= 960 : _scroll.Bounds.Width >= 530;
        if (!changed && _wide == wide)
            return;
        _wide = wide;
        var locals = _state.Farms.Where(f => !f.Machine.Active.IsRemote).ToArray();
        var remotes = _state.Farms.Where(f => f.Machine.Active.IsRemote).ToArray();
        var hasRiver = remotes.Length > 0 && _renderedSprites;
        _map.ColumnDefinitions.Clear();
        _map.RowDefinitions.Clear();
        if (wide && remotes.Length > 0)
        {
            _map.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            _map.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(hasRiver ? 56 : 12)));
            _map.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }
        if (!_map.Children.Contains(_grass))
        {
            _map.Children.Insert(0, _grass);
            _map.Children.Insert(1, _river);
        }
        _grass.IsVisible = _renderedSprites;
        if (!_map.Children.Contains(_device))
            _map.Children.Add(_device);
        _river.IsVisible = wide && hasRiver;
        _device.IsVisible = locals.Length == 0 && remotes.Length > 0;
        _device.Margin = new Thickness(12);
        _device.VerticalAlignment = VerticalAlignment.Top;
        int Row(GridLength height)
        {
            _map.RowDefinitions.Add(new RowDefinition(height));
            return _map.RowDefinitions.Count - 1;
        }
        static void Place(Control control, int row, int column = 0, int span = 1)
        {
            Grid.SetRow(control, row);
            Grid.SetColumn(control, column);
            Grid.SetRowSpan(control, span);
        }
        if (wide && remotes.Length > 0)
        {
            var count = Math.Max(locals.Length, remotes.Length);
            for (var i = 0; i < count; i++)
                Row(GridLength.Auto);
            Row(GridLength.Star);
            Place(_river, 0, 1, count + 1);
            for (var i = 0; i < locals.Length; i++)
            {
                Place(_sites[locals[i]].Ground, i);
                _sites[locals[i]].Bridge.IsVisible = false;
            }
            for (var i = 0; i < remotes.Length; i++)
            {
                var site = _sites[remotes[i]];
                Place(site.Ground, i, 2);
                Place(site.Bridge, i, 1);
                site.Bridge.SetOrientation(across: true);
                site.Bridge.IsVisible = hasRiver;
            }
        }
        else
        {
            if (_device.IsVisible)
                Place(_device, Row(GridLength.Auto));
            foreach (var farm in _state.Farms)
            {
                var site = _sites[farm];
                site.Bridge.IsVisible = hasRiver && farm.Machine.Active.IsRemote;
                if (site.Bridge.IsVisible)
                {
                    Place(site.Bridge, Row(GridLength.Auto));
                    site.Bridge.SetOrientation(across: false);
                }
                Place(site.Ground, Row(GridLength.Auto));
            }
        }
        Grid.SetRowSpan(_grass, Math.Max(1, _map.RowDefinitions.Count));
        Grid.SetColumnSpan(_grass, Math.Max(1, _map.ColumnDefinitions.Count));
    }

    sealed class FarmSite
    {
        readonly ValleyView _view;
        readonly ValleyFarm _farm;
        readonly TextBlock _connection = Words("");
        readonly StackPanel _fields = new() { Spacing = 8 };
        readonly BuildingPicture _barn = new(PastureSprites.BarnHut, tree: true);
        readonly Button _retry = new() { Content = Tr.Main_Reconnect, HorizontalAlignment = HorizontalAlignment.Left };
        bool? _live;
        bool _sprites;
        IReadOnlyList<PaddockViewModel> _renderedFields = [];

        public FarmSite(ValleyView view, ValleyFarm farm)
        {
            (_view, _farm) = (view, farm);
            var nameplate = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8,
                Children = { _barn, Words(farm.Machine.Name) },
            };
            _retry.Command = farm.Machine.Connection.RetryCommand;
            var key = farm.Machine.Key;
            var yard = new ValleyYardView(
                () => view._main.CurrentSettings.ValleyYards?.GetValueOrDefault(key) ?? new(),
                value => view._main.SaveValleyYard(key, value),
                view._state.Demo);
            Sign = new Border { Padding = new Thickness(8), Child = new StackPanel
            {
                Spacing = 4, Children = { nameplate, _connection, _retry },
            } };
            Sign.Bind(Border.BackgroundProperty, Sign.GetResourceObservable("FiliSurfaceBrush"));
            var yardPanel = new Border { Padding = new Thickness(6), Child = yard };
            yardPanel.Bind(Border.BackgroundProperty, yardPanel.GetResourceObservable("FiliSurfaceBrush"));
            Ground = new Grid
            {
                Children =
                {
                    new MapGround(),
                    new StackPanel { Margin = new Thickness(10), Spacing = 8, Children = { Sign, yardPanel, _fields } },
                },
            };
        }

        public Grid Ground { get; }
        public Border Sign { get; }
        public BridgePicture Bridge { get; } = new();

        public void Update(bool sprites)
        {
            Ground.Children[0].IsVisible = sprites;
            _barn.IsVisible = sprites;
            _retry.IsVisible = !_farm.IsLive && !_farm.Machine.Connection.IsConnected;
            var route = Route(_farm);
            var last = _farm.LastSeen?.ToLocalTime().ToString("g");
            var connected = _farm.Machine.Connection.IsConnected;
            var status = _farm.IsLive ? Fmt(Tr.Pasture_ValleyLive, route)
                : connected ? Fmt(Tr.Pasture_ValleySyncing, route)
                : last is not null ? Fmt(Tr.Pasture_ValleyLastSeen, route, last)
                : Fmt(Tr.Pasture_ValleyUnseen, route);
            if (!_farm.IsLive && connected && last is not null)
                status += $" · {Fmt(Tr.Pasture_ValleySeen, last)}";
            _connection.Text = $"{_farm.Machine.Name} · {status}";
            Bridge.SetLive(_farm.IsLive);
            if (_live == _farm.IsLive && _sprites == sprites &&
                (!_farm.IsLive || _renderedFields.SequenceEqual(_farm.Fields)))
                return;
            (_live, _sprites, _renderedFields) = (_farm.IsLive, sprites, _farm.Fields);
            _fields.Children.Clear();
            if (_farm.IsLive)
                foreach (var field in _farm.Fields)
                    _fields.Children.Add(_view.LiveField(field, sprites));
            else
                foreach (var report in _farm.Reports)
                    _fields.Children.Add(_view.StaleField(report, sprites));
        }
    }

    internal static string Route(ValleyFarm farm)
    {
        var active = farm.Machine.Active;
        var executable = active.Profile?.Arguments?.FirstOrDefault()?.Split('/', '\\').Last();
        return !active.IsRemote ? Tr.Pasture_ValleyHere : active.Profile?.Paired?.Kind switch
        {
            "ssh" => "SSH", "web" => "HTTPS", "relay" => Tr.Pasture_ValleyRelay, "rdp" => "RDP",
            _ when string.Equals(executable, "ssh", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(executable, "ssh.exe", StringComparison.OrdinalIgnoreCase) => "SSH",
            _ => Tr.Pasture_ValleyRoute,
        };
    }

    Control LiveField(PaddockViewModel field, bool sprites)
    {
        var label = Words("");
        label.Bind(TextBlock.TextProperty, new Avalonia.Data.Binding(nameof(field.Name)) { Source = field });
        var heading = FieldHeading(field, label, live: true);
        Control sign;
        if (!field.IsHillside)
        {
            var button = new Button { Content = sprites ? FieldSign(heading) : heading };
            button.Click += (_, _) => _main.OpenValleyWorkspace(field);
            sign = button;
        }
        else
            sign = sprites ? FieldSign(heading) : heading;
        var sheep = new ItemsControl
        {
            ItemsSource = field.Sheep,
            ItemsPanel = new FuncTemplate<Panel?>(() => sprites ? new PaddockPanel() : new StackPanel { Spacing = 3 }),
            ItemTemplate = new FuncDataTemplate<SheepViewModel>((s, _) => Sheep(s, sprites)),
        };
        var empty = Words(Tr.Pasture_Empty);
        empty.Bind(IsVisibleProperty, new Avalonia.Data.Binding($"!{nameof(field.HasSheep)}") { Source = field });
        var body = new StackPanel { Spacing = 3, Children = { sheep, empty } };
        return new StackPanel { Spacing = 4, Children = { sign, sprites ? new PaddockField(field) { Child = body } : body } };
    }

    Button Sheep(SheepViewModel sheep, bool sprites)
    {
        var button = new Button { MinWidth = 24, MinHeight = 24, Padding = new Thickness(2) };
        button.Bind(AutomationProperties.NameProperty, new Avalonia.Data.Binding(nameof(sheep.AccessibleName)) { Source = sheep });
        Control picture;
        if (sprites)
            picture = new SpriteSheepView(sheep);
        else
        {
            var label = Words("");
            label.Bind(TextBlock.TextProperty, new Avalonia.Data.Binding(nameof(sheep.AccessibleName)) { Source = sheep });
            picture = label;
        }
        if (_state.Research is not null && sheep.Item.Owner is { } owner)
        {
            ResearchMarker(button, picture, () => ValleySessionKey.Of(owner, sheep.Item));
            return button;
        }
        button.Content = picture;
        button.Click += (_, _) =>
        {
            var open = new Button { Content = Tr.Pasture_OpenTerminal };
            var detail = sheep.Item.StateText.Length == 0 ? $"{sheep.Tip}\n{Tr.Pasture_ValleyNoStatus}" : sheep.Tip;
            var card = new Flyout { Content = new StackPanel { Spacing = 6, Children = { Words(detail), open } } };
            open.Click += async (_, _) => { card.Hide(); await _main.OpenValleyTerminalAsync(sheep.Item); };
            card.Opened += (_, _) => open.Focus(NavigationMethod.Tab);
            card.ShowAt(button);
        };
        return button;
    }

    Control StaleField(ValleyFieldReport report, bool sprites)
    {
        Panel list = sprites && _state.Research is not null ? new PaddockPanel() : new StackPanel { Spacing = 3 };
        foreach (var sheep in report.Sheep)
        {
            if (_state.Research is not null)
            {
                var read = new Button { DataContext = sheep, MinWidth = 24, MinHeight = 24, Padding = new Thickness(2) };
                ResearchMarker(read, sprites ? new BuildingPicture(PastureSprites.SheepStill, tree: false) : Words(sheep.Name), () => sheep.Key);
                list.Children.Add(read);
                continue;
            }
            var detail = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var item = new Expander
            {
                Header = StaleSheepName(sheep.Name, sprites), Content = detail,
            };
            AutomationProperties.SetName(item, sheep.Name);
            detail.Text = string.Join(" · ", new[] { sheep.State.Length == 0 ? Tr.Pasture_ValleyNoStatus : sheep.State, sheep.Limit }
                .Where(s => s.Length > 0));
            list.Children.Add(item);
        }
        var name = FieldHeading(report.Field, Words(report.Name), live: false);
        var body = new StackPanel { Spacing = 4, Children = { sprites ? FieldSign(name) : name,
            list.Children.Count == 0 ? Words(Tr.Pasture_Empty) : list } };
        if (!sprites)
            return body;
        return new Grid
        {
            Children =
            {
                new PaddockField(report.Field) { MinHeight = 72, Opacity = 0.4, IsHitTestVisible = false },
                new Border { Background = new SolidColorBrush(Color.FromArgb(95, 155, 162, 171)), IsHitTestVisible = false },
                new Border { Padding = new Thickness(8), Child = body },
            },
        };
    }

    Control FieldHeading(PaddockViewModel field, TextBlock label, bool live)
    {
        if (_state.Research is null)
            return label;
        var badge = Words("");
        badge.MinWidth = 62;
        badge.AttachedToVisualTree += (_, _) => _fieldMarkers[badge] = (field, live, label);
        badge.DetachedFromVisualTree += (_, _) => _fieldMarkers.Remove(badge);
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { label, badge } };
    }

    static Border FieldSign(Control name)
    {
        var sign = new Border { Child = name, Padding = new Thickness(8, 4), HorizontalAlignment = HorizontalAlignment.Left };
        sign.Bind(Border.BackgroundProperty, sign.GetResourceObservable("FiliSurfaceBrush"));
        return sign;
    }

    static Control StaleSheepName(string name, bool sprites) => sprites
        ? new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Children = { new BuildingPicture(PastureSprites.SheepStill, tree: false) { Opacity = 0.6 }, Words(name) },
        }
        : Words(name);

    internal sealed class GrassPicture : Control
    {
        public GrassPicture()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            PastureLooks.Changed += InvalidateVisual;
            InvalidateVisual();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            PastureLooks.Changed -= InvalidateVisual;
            base.OnDetachedFromVisualTree(e);
        }

        public override void Render(DrawingContext context)
        {
            var unit = PastureDrawing.Unit(this, 2 * SpriteSheet.Cell, SpriteSheet.Cell);
            using (context.PushRenderOptions(PastureScene.Nearest))
            using (context.PushTransform(Matrix.CreateScale(unit, unit)))
                PaddockField.DrawGround(context, Bounds.Width / unit, Bounds.Height / unit);
        }
    }

    sealed class MapGround : Control
    {
        static readonly IBrush Path = PathColor;
        static readonly SpriteAnimation Tree = PastureSprites.RoundTree;

        public MapGround()
        {
            IsHitTestVisible = false;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        public override void Render(DrawingContext context)
        {
            var (width, height) = (Bounds.Width, Bounds.Height);
            using (context.PushClip(new Rect(Bounds.Size)))
            {
                context.FillRectangle(Path, new Rect(0, 34, width, 14));
                context.FillRectangle(Path, new Rect(Math.Max(0, width / 2 - 7), 0, 14, 48));
                using (context.PushRenderOptions(PastureScene.Nearest))
                using (context.PushTransform(Matrix.CreateScale(2, 2)))
                    for (var y = 42; y + 16 < height / 2; y += 38)
                    {
                        PastureScene.Draw(context, Tree, 0, -5, y);
                        PastureScene.Draw(context, Tree, 0, width / 2 - 10, y + 6);
                    }
            }
        }
    }

    internal sealed class BridgePicture : Control
    {
        bool _live;
        bool _across;

        public BridgePicture()
        {
            IsHitTestVisible = false;
            ZIndex = 1;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        public void SetOrientation(bool across)
        {
            _across = across;
            Height = across ? 48 : 56;
            VerticalAlignment = across ? VerticalAlignment.Top : VerticalAlignment.Stretch;
            Margin = across ? new Thickness(0, 17, 0, 0) : default;
            InvalidateVisual();
        }

        public void SetLive(bool live)
        {
            if (_live == live)
                return;
            _live = live;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            var (width, height) = (Bounds.Width, Bounds.Height);
            if (width <= 0)
                return;
            if (!_across)
                context.FillRectangle(Water, new Rect(Bounds.Size));
            using (context.PushRenderOptions(PastureScene.Nearest))
            using (context.PushTransform((_across ? Matrix.Identity : Matrix.CreateRotation(Math.PI / 2)) *
                Matrix.CreateTranslation(width / 2, height / 2)))
                context.DrawImage(PastureScene.Sheet(_live ? PastureSprites.BridgeAcross : PastureSprites.BridgeBroken),
                    new Rect(-36, -24, 72, 48));
        }
    }
}
