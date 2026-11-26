using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// Places a paddock's sheep by their spots (<see cref="SheepViewModel.Spot"/>), left to right then
/// down, as many to a row as fit. A spot left empty stays empty, so no sheep moves when another leaves.
/// </summary>
public sealed class PaddockPanel : Panel
{
    static int SpotOf(Control child) => child.DataContext is SheepViewModel s ? s.Spot : 0;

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
/// A sheep as a button: a click or Enter opens its terminal in the main window, as its sidebar row
/// does. It says what the row says, then its paddock; it never ends, removes or marks anything read.
/// </summary>
public sealed class SheepButton : Button
{
    readonly SheepViewModel _sheep;

    protected override Type StyleKeyOverride => typeof(Button);

    public SheepButton(SheepViewModel sheep, Action<TerminalItemViewModel> open)
    {
        _sheep = sheep;
        Content = new SheepView(sheep);
        Padding = default;
        BorderThickness = default;
        Background = Brushes.Transparent;
        MinWidth = MinHeight = 24; // a target, however small the art (WCAG 2.5.8)
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Bottom;
        Click += (_, _) => open(_sheep.Item);
        Say();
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
/// gate. The fewer the sheep, the larger they are drawn (3, 2 or 1 screen pixels per art pixel).
/// </summary>
public sealed class PaddockView : StackPanel
{
    readonly PaddockViewModel _paddock;
    readonly TextBlock _sign = new() { Classes = { "body2" }, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
    readonly TextBlock _empty = new() { Text = Tr.Pasture_Empty, Classes = { "body2" }, Margin = new Thickness(8, 4) };
    readonly ItemsControl _sheep;

    /// <summary>The spot's width asked for a paddock of <paramref name="count"/> sheep.</summary>
    public static double SpotSizeFor(int count) => count <= 8 ? 72 : count <= 24 ? 48 : 24;

    public PaddockView(PaddockViewModel paddock, Action<TerminalItemViewModel> open)
    {
        _paddock = paddock;
        _empty.Bind(TextBlock.ForegroundProperty, _empty.GetResourceObservable("FiliTextSecondaryBrush"));
        _sheep = new ItemsControl
        {
            ItemsSource = paddock.Sheep,
            ItemsPanel = new FuncTemplate<Panel?>(() => new PaddockPanel()),
            ItemTemplate = new FuncDataTemplate<SheepViewModel>((s, _) => new SheepButton(s, open)),
        };
        Children.Add(_sign);
        if (!paddock.IsHillside)
            Children.Add(new FenceView(paddock.Accent, gate: true));
        Children.Add(_sheep);
        Children.Add(_empty);
        if (!paddock.IsHillside)
            Children.Add(new FenceView(null, gate: false));
        Update();
    }

    void Update()
    {
        _sign.Text = _paddock.Header;
        AutomationProperties.SetName(_sheep, _paddock.Header);
        _empty.IsVisible = !_paddock.HasSheep;
        SheepView.SetSpotSize(this, SpotSizeFor(_paddock.Sheep.Count));
    }

    void OnPaddockChanged(object? sender, PropertyChangedEventArgs e) => Update();

    void OnSheepChanged(object? sender, NotifyCollectionChangedEventArgs e) => Update();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _paddock.PropertyChanged += OnPaddockChanged;
        _paddock.Sheep.CollectionChanged += OnSheepChanged;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _paddock.PropertyChanged -= OnPaddockChanged;
        _paddock.Sheep.CollectionChanged -= OnSheepChanged;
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

    /// <summary><paramref name="open"/> opens a sheep's terminal in the main window.</summary>
    public PastureView(PastureViewModel pasture, Action<TerminalItemViewModel> open)
    {
        _pasture = pasture;
        this.Bind(BackgroundProperty, this.GetResourceObservable("FiliBackgroundBrush"));
        _none.Bind(TextBlock.ForegroundProperty, _none.GetResourceObservable("FiliTextSecondaryBrush"));
        Avalonia.Input.XYFocus.SetNavigationModes(this, Avalonia.Input.XYFocusNavigationModes.Keyboard);
        Content = new Grid
        {
            Children =
            {
                new ScrollViewer
                {
                    Content = new ItemsControl
                    {
                        [AutomationProperties.NameProperty] = Tr.Pasture_Title,
                        Margin = new Thickness(16),
                        ItemsSource = pasture.Paddocks,
                        ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Spacing = 16 }),
                        ItemTemplate = new FuncDataTemplate<PaddockViewModel>((p, _) => new PaddockView(p, open)),
                    },
                },
                _none,
            },
        };
        Update();
    }

    void Update() => _none.IsVisible = !_pasture.HasSheep;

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
