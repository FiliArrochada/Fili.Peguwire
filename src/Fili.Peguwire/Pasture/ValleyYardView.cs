using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

internal sealed class ValleyYardView : StackPanel
{
    static readonly string[] Props = ["", "tree", "rock", "sign"];
    static readonly SpriteAnimation[] Pictures =
        [PastureSprites.RoundTree, new(PastureSprites.Rocks, 0, 1), PastureSprites.TownSign];
    static readonly ValleyMemento DemoRelease = new("v1.0.0-demo", new DateOnly(2026, 1, 14), null);
    readonly Func<ValleyYard> _load;
    readonly Action<ValleyYard> _save;
    readonly WrapPanel _yard = new() { ItemSpacing = 8, LineSpacing = 4 };
    readonly StackPanel _editor = new() { Spacing = 6, IsVisible = false };
    readonly Button _remove = new() { Content = Tr.Pasture_ValleyRemoveMemento };

    public ValleyYardView(Func<ValleyYard> load, Action<ValleyYard> save, bool demo)
    {
        (_load, _save) = (load, save);
        Spacing = 4;
        var decorate = new CheckBox { Content = Tr.Pasture_ValleyDecorate };
        decorate.IsCheckedChanged += (_, _) => _editor.IsVisible = decorate.IsChecked == true;
        var labels = Tr.Pasture_ValleyProps.Split('|');
        for (var i = 0; i < 3; i++)
        {
            var spot = i;
            var name = Fmt(Tr.Pasture_ValleySpot, i + 1);
            var picker = new ComboBox { ItemsSource = labels, SelectedIndex = Math.Max(0, Array.IndexOf(Props, load().Props.GetValueOrDefault(i))) };
            AutomationProperties.SetName(picker, name);
            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedIndex is not (>= 0 and < 4))
                    return;
                var current = load();
                var updated = new Dictionary<int, string>(current.Props);
                if (picker.SelectedIndex == 0)
                    updated.Remove(spot);
                else
                    updated[spot] = Props[picker.SelectedIndex];
                Save(current with { Props = updated });
            };
            _editor.Children.Add(new StackPanel { Children = { Words(name), picker } });
        }
        if (demo)
        {
            var place = new Button { Content = Tr.Pasture_ValleyDemoMemento };
            place.Click += (_, _) => Save(load() with { Memento = DemoRelease });
            _editor.Children.Add(place);
        }
        else
            _editor.Children.Add(VerificationForm());
        _remove.Click += (_, _) => Save(load() with { Memento = null });
        _editor.Children.Add(_remove);
        Children.Add(_yard);
        Children.Add(decorate);
        Children.Add(_editor);
        ActualThemeVariantChanged += (_, _) => RenderYard();
        RenderYard();
    }

    Control VerificationForm()
    {
        var link = new TextBox { PlaceholderText = Tr.Pasture_ValleyRun, MaxLength = 1000 };
        var tag = new TextBox { PlaceholderText = Tr.Pasture_ValleyTag, MaxLength = 250 };
        AutomationProperties.SetName(link, Tr.Pasture_ValleyRun);
        AutomationProperties.SetName(tag, Tr.Pasture_ValleyTag);
        var place = new Button { Content = Tr.Pasture_ValleyPlace };
        var status = Words("");
        place.Click += async (_, _) =>
        {
            place.IsEnabled = false;
            status.Text = "";
            try
            {
                var result = await ValleyMilestone.VerifyAsync(link.Text ?? "", tag.Text?.Trim() ?? "", CancellationToken.None);
                if (result is not null)
                    Save(_load() with { Memento = result });
                else
                    status.Text = Tr.Pasture_ValleyUnverified;
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
            {
                status.Text = Tr.Pasture_ValleyUnverified;
            }
            finally { place.IsEnabled = true; }
        };
        return new StackPanel { Spacing = 4, Children = { link, tag, place, status } };
    }

    void Save(ValleyYard yard)
    {
        _save(yard);
        RenderYard();
    }

    void RenderYard()
    {
        _yard.Children.Clear();
        var yard = _load();
        var labels = Tr.Pasture_ValleyProps.Split('|');
        var sprites = PastureScene.UsesSprites(this);
        for (var i = 0; i < 3; i++)
        {
            var kind = Array.IndexOf(Props, yard.Props.GetValueOrDefault(i));
            if (kind > 0)
                _yard.Children.Add(sprites ? Picture(Pictures[kind - 1], labels[kind]) : Words(labels[kind]));
            else
                _yard.Children.Add(new Border { Width = 32, Height = 32, IsHitTestVisible = false });
        }
        _yard.IsVisible = yard.Props.Count > 0 || yard.Memento is not null;
        _remove.IsVisible = yard.Memento is not null;
        if (yard.Memento is { } memento)
        {
            var words = $"{memento.Tag} · {memento.Date:d}";
            if (memento.RunUrl is null)
                words = $"{Tr.Pasture_ValleyDemoMemento}: {words}";
            var label = Words(words);
            ToolTip.SetTip(label, memento.RunUrl);
            _yard.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 4,
                Children = { sprites ? Picture(PastureSprites.TownSign, words) : new Border(), label },
            });
        }
    }

    static Control Picture(SpriteAnimation animation, string name)
    {
        var picture = new BuildingPicture(animation, tree: false);
        ToolTip.SetTip(picture, name);
        return picture;
    }

    static TextBlock Words(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
}
