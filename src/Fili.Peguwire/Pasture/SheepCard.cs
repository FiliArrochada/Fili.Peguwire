using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// A sheep's card (design 23 §D, step 3): who it is and what it reported, then what can be done, in two
/// groups said as such: on its terminal (open it, start it again once ended) and only in the Pasture
/// (its name and fleece). Nothing ends, removes, answers or marks read from here (ADR-0009, ADR-0017): those stay
/// in the sidebar, behind their confirmations.
/// </summary>
public sealed class SheepCard : UserControl
{
    readonly SheepViewModel _sheep;
    readonly IPastureHost _host;
    readonly TextBox _name;
    readonly ComboBox _fleece;
    readonly TextBlock _failed;

    /// <summary>A fleece the card offers: its word in the flock (null: white) and its name.</summary>
    public sealed record FleeceChoice(string? Key, string Name);

    /// <summary>A quest the card offers: its id in the flock (null: none) and its words.</summary>
    public sealed record QuestChoice(string? Id, string Name);

    /// <summary>The breeds, plain first, each with the word the flock keeps (a look choice, as a fleece is).</summary>
    public static IReadOnlyList<FleeceChoice> BreedChoices =>
        [new(null, Tr.Pasture_BreedPlain), new(PastureDyes.Curly, Tr.Pasture_BreedCurly), new(PastureDyes.BlackFaced, Tr.Pasture_BreedBlackFaced)];

    /// <summary>The fleeces, white first, each with the word the flock keeps.</summary>
    public static IReadOnlyList<FleeceChoice> FleeceChoices =>
        [new(null, Tr.Pasture_FleeceWhite), new("brown", Tr.Pasture_FleeceBrown), new("black", Tr.Pasture_FleeceBlack)];

    /// <summary>Raised when the card has done what it was opened for (a terminal opened, started again, a name saved).</summary>
    public event Action? Done;

    public SheepCard(SheepViewModel sheep, IPastureHost host)
    {
        _sheep = sheep;
        _host = host;
        var item = sheep.Item;
        AutomationProperties.SetName(this, Fmt(Tr.Pasture_Card, sheep.DisplayName));

        var body = new StackPanel { Spacing = 6, MinWidth = 260, MaxWidth = 360, Margin = new Thickness(12, 8) };
        body.Children.Add(new TextBlock { Text = sheep.DisplayName, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap });

        // What it is: its terminal's name when it has a name of its own, its state (and how long), what runs
        // in it, what its agent reported, and where it stands.
        var facts = new List<string>();
        if (sheep.SheepName is not null)
            facts.Add(item.Title);
        facts.Add(item.Age.Length > 0 ? $"{item.StateText} · {item.Age}" : item.StateText);
        facts.Add(item.Detail);
        if (item.Agent is { } agent)
            facts.Add(AgentTexts.Tip(agent));
        facts.Add(Fmt(Tr.Pasture_InPaddock, sheep.Paddock));
        foreach (var fact in facts.Where(f => f.Length > 0))
            body.Children.Add(Secondary(new TextBlock { Text = fact, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap }));
        if (sheep.HasDog)
            body.Children.Add(Secondary(new TextBlock { Text = Tr.Pasture_DogBeside, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap }));
        if (sheep.Quest is { } onQuest)
            body.Children.Add(Secondary(new TextBlock { Text = Fmt(Tr.Pasture_OnQuest, onQuest), Classes = { "body2" }, TextWrapping = TextWrapping.Wrap }));

        // On its terminal.
        body.Children.Add(Group(Tr.Pasture_LiveGroup));
        var live = new WrapPanel { Orientation = Orientation.Horizontal };
        live.Children.Add(Action(Tr.Pasture_OpenTerminal, () =>
        {
            _host.Open(item);
            return Task.CompletedTask;
        }, primary: true));
        if (item.IsEnded)
            live.Children.Add(Action(Tr.Menu_StartAgain, () => _host.StartAgainAsync(item)));
        body.Children.Add(live);

        // Only in the Pasture: its name, kept in its computer's flock.
        body.Children.Add(Group(Tr.Pasture_LooksGroup));
        // Labelled as the app's other fields are: the theme floats the placeholder as its label, and draws the
        // help text under it (and a screen reader says both).
        _name = new TextBox { Text = sheep.SheepName ?? "", MaxLength = 40, PlaceholderText = Tr.Pasture_SheepName };
        AutomationProperties.SetName(_name, Tr.Pasture_SheepName);
        AutomationProperties.SetHelpText(_name, Tr.Pasture_NameHint);
        _name.KeyDown += async (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                e.Handled = true;
                await SaveNameAsync();
            }
        };
        body.Children.Add(new DockPanel
        {
            LastChildFill = true,
            Children = { DockedRight(Action(Tr.Common_Save, SaveNameAsync, closes: false)), _name },
        });
        // Its fleece: a look, stored at once in its computer's flock, the card left open to see it.
        var fleeces = FleeceChoices;
        _fleece = new ComboBox
        {
            ItemsSource = fleeces, PlaceholderText = Tr.Pasture_Fleece, MinWidth = 160,
            ItemTemplate = new FuncDataTemplate<FleeceChoice>((c, _) => new TextBlock { Text = c.Name }),
            SelectedItem = fleeces.FirstOrDefault(c => c.Key == sheep.Fleece) ?? fleeces[0],
        };
        AutomationProperties.SetName(_fleece, Tr.Pasture_Fleece);
        _fleece.SelectionChanged += async (_, _) => await SaveFleeceAsync();
        body.Children.Add(_fleece);

        // Its breed: plain, curly or black-faced, kept in its computer's flock like its fleece.
        var breeds = BreedChoices;
        var breed = new ComboBox
        {
            ItemsSource = breeds, PlaceholderText = Tr.Pasture_Breed, MinWidth = 160,
            ItemTemplate = new FuncDataTemplate<FleeceChoice>((c, _) => new TextBlock { Text = c.Name }),
            SelectedItem = breeds.FirstOrDefault(c => c.Key == sheep.Breed) ?? breeds[0],
        };
        AutomationProperties.SetName(breed, Tr.Pasture_Breed);
        breed.SelectionChanged += async (_, _) =>
        {
            var chosen = (breed.SelectedItem as FleeceChoice)?.Key;
            if (chosen == _sheep.Breed || FlockDocument.SheepIdOf(item.Terminal) is not { } id)
                return;
            var stored = await _host.EditFlockAsync(item.Owner, d => d.Ensure(item.Terminal).WithBreed(id, chosen));
            _failed!.Text = Tr.Pasture_BreedFailed;
            _failed.IsVisible = !stored;
        };
        body.Children.Add(breed);

        // Its quest: one of its workspace's open quests, or none (G16); only for a sheep in a workspace that has some.
        var workspace = item.Terminal.Labels.GetValueOrDefault(Workspaces.WorkspaceDocument.WorkspaceLabel);
        var sheepId = FlockDocument.SheepIdOf(item.Terminal);
        var open = workspace is not null && !item.IsEnded && host.FlockOf(item.Owner) is { } flock
            ? flock.QuestsOf(workspace).Where(q => q.Quest.Done is null).ToList() : [];
        if (open.Count > 0 && sheepId is not null)
        {
            QuestChoice[] quests = [new(null, Tr.Pasture_NoQuest), .. open.Select(q => new QuestChoice(q.Id, q.Quest.Text))];
            var quest = new ComboBox
            {
                ItemsSource = quests, PlaceholderText = Tr.Pasture_Quest, MinWidth = 160, MaxWidth = 330,
                ItemTemplate = new FuncDataTemplate<QuestChoice>((c, _) => new TextBlock { Text = c.Name, TextTrimming = TextTrimming.CharacterEllipsis }),
                SelectedItem = quests.FirstOrDefault(c => c.Id is not null && open.Any(q => q.Id == c.Id && q.Quest.Sheep == sheepId)) ?? quests[0],
            };
            AutomationProperties.SetName(quest, Tr.Pasture_Quest);
            quest.SelectionChanged += async (_, _) =>
            {
                var chosen = (quest.SelectedItem as QuestChoice)?.Id;
                var stored = await _host.EditFlockAsync(item.Owner, d => d.GiveQuest(sheepId, chosen));
                _failed!.Text = Tr.Pasture_QuestFailed;
                _failed.IsVisible = !stored;
            };
            body.Children.Add(quest);
        }
        _failed = new TextBlock { Text = Tr.Pasture_RenameFailed, Classes = { "caption" }, IsVisible = false, TextWrapping = TextWrapping.Wrap };
        _failed.Bind(TextBlock.ForegroundProperty, _failed.GetResourceObservable("FiliErrorTextBrush"));
        body.Children.Add(_failed);

        Content = body;
    }

    /// <summary>Puts keyboard focus on <i>Open terminal</i>, so Enter on a sheep and Enter again opens it.</summary>
    public void FocusFirst() => this.GetLogicalDescendants().OfType<Button>().FirstOrDefault()?.Focus();

    async Task SaveFleeceAsync()
    {
        var fleece = (_fleece.SelectedItem as FleeceChoice)?.Key;
        if (fleece == _sheep.Fleece)
            return;
        var stored = await _host.SetFleeceAsync(_sheep.Item, fleece);
        _failed.Text = Tr.Pasture_FleeceFailed;
        _failed.IsVisible = !stored;
    }

    async Task SaveNameAsync()
    {
        var stored = await _host.RenameSheepAsync(_sheep.Item, _name.Text);
        _failed.Text = Tr.Pasture_RenameFailed;
        _failed.IsVisible = !stored;
        if (stored)
            Done?.Invoke();
    }

    // A button that runs its action; one that closes says the card is done once it has run.
    Button Action(string text, Func<Task> run, bool primary = false, bool closes = true)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 0, 8, 0) };
        if (primary)
            button.Classes.Add("primary");
        button.Click += async (_, _) =>
        {
            await run();
            if (closes)
                Done?.Invoke();
        };
        return button;
    }

    static Control DockedRight(Control control)
    {
        DockPanel.SetDock(control, Dock.Right);
        control.Margin = new Thickness(8, 0, 0, 0);
        return control;
    }

    static TextBlock Group(string text)
    {
        var heading = new TextBlock { Text = text, Classes = { "caption" }, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) };
        return Secondary(heading);
    }

    static TextBlock Secondary(TextBlock text)
    {
        text.Bind(TextBlock.ForegroundProperty, text.GetResourceObservable("FiliTextSecondaryBrush"));
        return text;
    }
}
