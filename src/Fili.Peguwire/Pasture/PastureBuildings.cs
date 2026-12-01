using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Fili.Peguwire.Icons;
using Fili.Peguwire.Settings;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// A computer's barn (G12): its picture (a Mini World hut; words alone in High Contrast) and sign, then the ended agents' sheep, lying down, each a button
/// that opens its card (where <i>Start again</i> is). No fence and no spots: a barn holds whoever ended.
/// </summary>
public sealed class BarnView : Border
{
    readonly BarnViewModel _barn;
    readonly TextBlock _sign = new() { Classes = { "body2" }, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _empty = new() { Text = Tr.Pasture_BarnEmpty, Classes = { "body2" }, Margin = new Thickness(8, 4) };
    readonly ItemsControl _sheep;

    public BarnView(BarnViewModel barn, IPastureHost host)
    {
        _barn = barn;
        _empty.Bind(TextBlock.ForegroundProperty, _empty.GetResourceObservable("FiliTextSecondaryBrush"));
        _sheep = new ItemsControl
        {
            ItemsSource = barn.Sheep,
            ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel { Orientation = Orientation.Horizontal }),
            ItemTemplate = new FuncDataTemplate<SheepViewModel>((s, _) => new SheepButton(s, host)),
        };
        var sign = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new BuildingPicture(PastureSprites.BarnHut), _sign } };
        if (barn.Owner is { } computer)
            sign.Children.Add(new BadgeTag(computer.Badge));
        Child = new StackPanel { Spacing = 4, Children = { sign, _sheep, _empty } };
        Padding = new Thickness(6);
        // The barn's sheep are drawn at the middle size, whatever the paddocks use: they rest, they do not report.
        SheepView.SetSpotSize(this, 2 * SheepView.SpotWidth);
        Update();
    }

    void Update()
    {
        _sign.Text = _barn.Header;
        AutomationProperties.SetName(_sheep, _barn.AccessibleName);
        _empty.IsVisible = !_barn.HasSheep;
    }

    void OnBarnChanged(object? sender, PropertyChangedEventArgs e) => Update();

    void OnSheepChanged(object? sender, NotifyCollectionChangedEventArgs e) => Update();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _barn.PropertyChanged += OnBarnChanged;
        _barn.Sheep.CollectionChanged += OnSheepChanged;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _barn.PropertyChanged -= OnBarnChanged;
        _barn.Sheep.CollectionChanged -= OnSheepChanged;
    }
}

/// <summary>
/// The Shepherd's house (G12): a button with the house's picture (a Mini World cottage; words alone in High Contrast) and name that opens <see cref="HouseCard"/>,
/// how the Pasture looks and opens on this device. One per Pasture, at its top.
/// </summary>
public sealed class HouseButton : Button
{
    readonly IPastureHost _host;
    readonly PastureViewModel? _pasture;
    readonly BuildingPicture _picture = new(PastureSprites.ShepherdsHouse, roomForShepherd: true);

    protected override Type StyleKeyOverride => typeof(Button);

    /// <summary><paramref name="pasture"/>, when given, says when the shepherd waits at the door (design 23 G15).</summary>
    public HouseButton(IPastureHost host, PastureViewModel? pasture = null)
    {
        _host = host;
        _pasture = pasture;
        Classes.Add("text");
        HorizontalAlignment = HorizontalAlignment.Left;
        Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            Children = { _picture, new TextBlock { Text = Tr.Pasture_House, VerticalAlignment = VerticalAlignment.Center } },
        };
        AutomationProperties.SetName(this, Tr.Pasture_House);
        ToolTip.SetTip(this, Tr.Pasture_HouseNote);
        Click += (_, _) => ShowCard();
    }

    /// <summary>The house's picture, for tests: whether the shepherd stands at its door.</summary>
    internal BuildingPicture Picture => _picture;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_pasture is null)
            return;
        _pasture.PropertyChanged += OnPastureChanged;
        _picture.ShowsShepherd = _pasture.ShepherdHome;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_pasture is not null)
            _pasture.PropertyChanged -= OnPastureChanged;
    }

    void OnPastureChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PastureViewModel.ShepherdHome))
            _picture.ShowsShepherd = _pasture!.ShepherdHome;
    }

    /// <summary>The house's card while it is open; null when closed.</summary>
    public HouseCard? Card { get; private set; }

    /// <summary>Opens the house's card below it, made afresh from the settings as they are now.</summary>
    public void ShowCard()
    {
        var card = new HouseCard(_host);
        var flyout = new Flyout { Content = card, Placement = PlacementMode.BottomEdgeAlignedLeft };
        flyout.Closed += (_, _) => Card = null;
        Card = card;
        flyout.ShowAt(this);
    }
}

/// <summary>
/// What the Shepherd's house holds: the Pasture's own settings, the same as Settings › Pasture, applied as
/// they change (open at start, keep on top, bells, seasons, day and night, the shepherd's shirt, the bleat, quiet). Only this device's; nothing about the agents.
/// </summary>
public sealed class HouseCard : UserControl
{
    readonly IPastureHost _host;
    readonly CheckBox _atStart, _onTop, _bells, _dayNight, _bleat, _quiet;
    readonly ComboBox _seasons, _shirt;
    readonly IReadOnlyList<ShirtChoice> _shirts = ShirtChoice.All;
    readonly IReadOnlyList<SeasonChoice> _choices =
    [
        new(null, Tr.Settings_SeasonsOff),
        new(PastureLooks.North, Tr.Settings_SeasonsNorth),
        new(PastureLooks.South, Tr.Settings_SeasonsSouth),
    ];

    public HouseCard(IPastureHost host)
    {
        _host = host;
        var now = host.Settings;
        AutomationProperties.SetName(this, Tr.Pasture_House);
        _atStart = new CheckBox { Content = Tr.Settings_PastureAtStart, IsChecked = now.PastureAtStart == true };
        _onTop = new CheckBox { Content = Tr.Settings_PastureOnTop, IsChecked = now.PastureOnTop == true };
        _bells = new CheckBox { Content = Tr.Settings_PastureBells, IsChecked = now.PastureBells == true };
        _dayNight = new CheckBox { Content = Tr.Settings_PastureDayNight, IsChecked = now.PastureDayNight == true };
        _bleat = new CheckBox { Content = Tr.Settings_PastureBleat, IsChecked = now.PastureBleat == true };
        _quiet = new CheckBox { Content = Tr.Settings_PastureQuiet, IsChecked = now.PastureQuiet == true };
        _seasons = new ComboBox
        {
            ItemsSource = _choices, PlaceholderText = Tr.Settings_PastureSeasons, MinWidth = 200,
            ItemTemplate = new FuncDataTemplate<SeasonChoice>((c, _) => new TextBlock { Text = c.Name }),
            SelectedItem = _choices.FirstOrDefault(c => c.Value == now.PastureSeasons) ?? _choices[0],
        };
        AutomationProperties.SetName(_seasons, Tr.Settings_PastureSeasons);
        _shirt = new ComboBox
        {
            ItemsSource = _shirts, PlaceholderText = Tr.Settings_PastureShirt, MinWidth = 200,
            ItemTemplate = new FuncDataTemplate<ShirtChoice>((c, _) => new TextBlock { Text = c.Name }),
            SelectedItem = _shirts.FirstOrDefault(c => c.Value == now.PastureShirt) ?? _shirts[0],
        };
        AutomationProperties.SetName(_shirt, Tr.Settings_PastureShirt);
        _shirt.SelectionChanged += (_, _) => Apply();
        foreach (var box in new[] { _atStart, _onTop, _bells, _dayNight, _bleat, _quiet })
            box.IsCheckedChanged += (_, _) => Apply();
        _seasons.SelectionChanged += (_, _) => Apply();

        var note = new TextBlock { Text = Tr.Pasture_HouseNote, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap };
        note.Bind(TextBlock.ForegroundProperty, note.GetResourceObservable("FiliTextSecondaryBrush"));
        Content = new StackPanel
        {
            Spacing = 6, MinWidth = 260, MaxWidth = 360, Margin = new Thickness(12, 8),
            Children =
            {
                new TextBlock { Text = Tr.Pasture_House, Classes = { "h6" } },
                note, _atStart, _onTop, _bells, _seasons, _dayNight, _shirt, _bleat, _quiet,
            },
        };
    }

    void Apply() => _host.ChangePastureSettings(s => s with
    {
        PastureAtStart = _atStart.IsChecked == true ? true : null, PastureOnTop = _onTop.IsChecked == true ? true : null,
        PastureBells = _bells.IsChecked == true ? true : null, PastureSeasons = (_seasons.SelectedItem as SeasonChoice)?.Value,
        PastureDayNight = _dayNight.IsChecked == true ? true : null, PastureShirt = (_shirt.SelectedItem as ShirtChoice)?.Value,
        PastureBleat = _bleat.IsChecked == true ? true : null, PastureQuiet = _quiet.IsChecked == true ? true : null,
    });
}
