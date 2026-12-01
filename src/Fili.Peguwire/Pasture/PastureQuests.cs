using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Fili.Peguwire.Icons;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// A workspace's quest board on its paddock's sign (design 23 G16): the pack's board, bare or with notes pinned as
/// quests are open, and its words ("2 quests open"). A click opens <see cref="QuestCard"/>. The hillside has none.
/// </summary>
public sealed class QuestBoardButton : Button
{
    readonly PaddockViewModel _paddock;
    readonly IPastureHost _host;
    readonly BuildingPicture _picture = new(PastureSprites.BoardBare, tree: false);
    readonly TextBlock _words = new() { Classes = { "body2" }, VerticalAlignment = VerticalAlignment.Center };

    protected override Type StyleKeyOverride => typeof(Button);

    public QuestBoardButton(PaddockViewModel paddock, IPastureHost host)
    {
        _paddock = paddock;
        _host = host;
        Classes.Add("text");
        Padding = new Thickness(4, 0);
        Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _picture, _words } };
        Click += (_, _) => ShowCard();
        Say();
    }

    /// <summary>The board's picture, for tests: its notes.</summary>
    internal BuildingPicture Picture => _picture;

    void Say()
    {
        var keepsakes = _paddock.Keepsakes > 0 ? Count(_paddock.Keepsakes, Tr.Pasture_KeepsakesOne, Tr.Pasture_KeepsakesMany) : "";
        _words.Text = keepsakes.Length > 0 ? $"{_paddock.QuestsWords} \u00b7 {keepsakes}" : _paddock.QuestsWords;
        _picture.Building = (_paddock.OpenQuests + _paddock.TrackerOpen) switch { 0 => PastureSprites.BoardBare, 1 => PastureSprites.BoardNote, _ => PastureSprites.BoardNotes };
        AutomationProperties.SetName(this, keepsakes.Length > 0 ? $"{_paddock.QuestsWords}, {keepsakes}, {_paddock.Name}" : $"{_paddock.QuestsWords}, {_paddock.Name}");
        ToolTip.SetTip(this, Fmt(Tr.Pasture_QuestsIn, _paddock.Name));
    }

    void OnPaddockChanged(object? sender, PropertyChangedEventArgs e) => Say();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _paddock.PropertyChanged += OnPaddockChanged;
        Say();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _paddock.PropertyChanged -= OnPaddockChanged;
    }

    /// <summary>The board's card while it is open; null when closed.</summary>
    public QuestCard? Card { get; private set; }

    /// <summary>Opens the board's card below it.</summary>
    public void ShowCard()
    {
        var card = new QuestCard(_paddock, _host);
        var flyout = new Flyout { Content = card, Placement = PlacementMode.BottomEdgeAlignedLeft };
        flyout.Closed += (_, _) => Card = null;
        Card = card;
        flyout.ShowAt(this);
    }
}

/// <summary>
/// A workspace's quests (design 23 G16): the person's own list, kept in its computer's flock, so every viewer of that
/// core sees it. Add one, tick it done (only the person does; it earns nothing, G10) or open again, take it off. Which
/// sheep is on a quest is picked on the sheep's card and said here.
/// </summary>
public sealed class QuestCard : UserControl
{
    readonly PaddockViewModel _paddock;
    readonly IPastureHost _host;
    readonly StackPanel _list = new() { Spacing = 2 };
    readonly TextBox _new;
    readonly TextBlock _failed;
    readonly StackPanel _tracker = new() { Spacing = 2 };
    readonly TextBox _source;
    readonly ComboBox _kind;
    readonly Button _follow, _stop;
    readonly TextBlock _sourceProblem;

    /// <summary>The last tracker read finished (for tests, which wait for it).</summary>
    internal Task Reading { get; private set; } = Task.CompletedTask;

    public QuestCard(PaddockViewModel paddock, IPastureHost host)
    {
        _paddock = paddock;
        _host = host;
        var title = Fmt(Tr.Pasture_QuestsIn, paddock.Name);
        AutomationProperties.SetName(this, title);
        var note = new TextBlock { Text = Tr.Pasture_QuestsNote, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap };
        note.Bind(TextBlock.ForegroundProperty, note.GetResourceObservable("FiliTextSecondaryBrush"));

        _new = new TextBox { MaxLength = FlockDocument.QuestLength, PlaceholderText = Tr.Pasture_NewQuest };
        AutomationProperties.SetName(_new, Tr.Pasture_NewQuest);
        _new.KeyDown += async (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                e.Handled = true;
                await AddAsync();
            }
        };
        var add = new Button { Content = Tr.Pasture_AddQuest, Margin = new Thickness(8, 0, 0, 0) };
        add.Click += async (_, _) => await AddAsync();
        DockPanel.SetDock(add, Dock.Right);

        _failed = new TextBlock { Text = Tr.Pasture_QuestFailed, Classes = { "caption" }, IsVisible = false, TextWrapping = TextWrapping.Wrap };
        _failed.Bind(TextBlock.ForegroundProperty, _failed.GetResourceObservable("FiliErrorTextBrush"));

        // The tracker it follows (G13): GitHub's issues, read on the workspace's computer with the person's own gh.
        var following = Following;
        _kind = new ComboBox
        {
            ItemsSource = QuestSources.All, PlaceholderText = Tr.Pasture_Tracker, MinWidth = 140,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<IQuestSource>((s, _) => new TextBlock { Text = s.Title }),
            SelectedItem = QuestSources.Of(following?.Kind) ?? QuestSources.All[0],
        };
        AutomationProperties.SetName(_kind, Tr.Pasture_Tracker);
        _source = new TextBox { Text = following?.Where ?? "", PlaceholderText = Tr.Pasture_QuestSource, MaxLength = 140 };
        AutomationProperties.SetName(_source, Tr.Pasture_QuestSource);
        AutomationProperties.SetHelpText(_source, Tr.Pasture_QuestSourceHint);
        _follow = new Button { Content = Tr.Pasture_QuestSourceFollow, Margin = new Thickness(8, 0, 0, 0) };
        _follow.Click += async (_, _) => await FollowAsync(_source.Text);
        DockPanel.SetDock(_follow, Dock.Right);
        _stop = new Button { Content = Tr.Pasture_QuestSourceStop, IsVisible = following is not null };
        _stop.Click += async (_, _) => await FollowAsync(null);
        _sourceProblem = new TextBlock { Text = Tr.Pasture_QuestSourceInvalid, Classes = { "caption" }, IsVisible = false, TextWrapping = TextWrapping.Wrap };
        _sourceProblem.Bind(TextBlock.ForegroundProperty, _sourceProblem.GetResourceObservable("FiliErrorTextBrush"));

        Content = new StackPanel
        {
            Spacing = 6, MinWidth = 280, MaxWidth = 380, Margin = new Thickness(12, 8),
            Children =
            {
                new TextBlock { Text = title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap },
                note, _list,
                new DockPanel { LastChildFill = true, Children = { add, _new } },
                _failed,
                _tracker,
                _kind,
                new DockPanel { LastChildFill = true, Children = { _follow, _source } },
                _sourceProblem, _stop,
            },
        };
        Fill();
        Reading = ReadTrackerAsync();
    }

    /// <summary>The tracker this workspace follows, if any.</summary>
    QuestSource? Following => _paddock.WorkspaceId is { } workspace ? _host.FlockOf(_paddock.Owner)?.QuestSourceOf(workspace) : null;

    async Task FollowAsync(string? repository)
    {
        if (_paddock.WorkspaceId is not { } workspace)
            return;
        var source = _kind.SelectedItem as IQuestSource ?? QuestSources.All[0];
        var words = repository?.Trim();
        _sourceProblem.IsVisible = words is not null && !source.IsValid(words);
        if (_sourceProblem.IsVisible)
            return;
        var since = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var stored = await _host.EditFlockAsync(_paddock.Owner, d => d.WithQuestSource(workspace, words is null ? null : source.Kind, words, since));
        _failed.IsVisible = !stored;
        if (words is null)
            _source.Text = "";
        _stop.IsVisible = Following is not null;
        Reading = ReadTrackerAsync();
        await Reading;
    }

    /// <summary>
    /// The followed tracker's quests, read now: open first, closed (done, as the tracker says) after. Nothing is kept:
    /// they are read again each time the card opens. The board counts the open ones until the Pasture closes.
    /// </summary>
    async Task ReadTrackerAsync()
    {
        _tracker.Children.Clear();
        if (Following is not { } following || QuestSources.Of(following.Kind) is not { } source)
        {
            _paddock.TrackerOpen = 0;
            return;
        }
        _tracker.Children.Add(Group(Fmt(Tr.Pasture_FromTracker, source.Title, following.Where)));
        var status = Secondary(new TextBlock { Text = Tr.Pasture_TrackerReading, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap });
        _tracker.Children.Add(status);
        var read = await source.ReadAsync(following.Where, line => _host.ShellAsync(_paddock.Owner, line));
        _tracker.Children.Remove(status);
        if (read.Problem is not null)
        {
            var problem = new TextBlock { Text = Fmt(Tr.Pasture_TrackerUnread, source.Title, source.Tool), Classes = { "caption" }, TextWrapping = TextWrapping.Wrap };
            problem.Bind(TextBlock.ForegroundProperty, problem.GetResourceObservable("FiliErrorTextBrush"));
            _tracker.Children.Add(problem);
            return;
        }
        _paddock.TrackerOpen = read.Quests.Count(q => !q.Done);
        await EarnAsync(following, source);
        if (read.Quests.Count == 0)
            _tracker.Children.Add(Secondary(new TextBlock { Text = Tr.Pasture_TrackerEmpty, Classes = { "body2" } }));
        foreach (var quest in read.Quests)
        {
            var text = quest.Done ? $"{quest.Id} {quest.Title} ({Fmt(Tr.Pasture_TrackerDone, source.Title)})" : $"{quest.Id} {quest.Title}";
            var row = new TextBlock { Text = text, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap };
            _tracker.Children.Add(quest.Done ? Secondary(row) : row);
        }
    }

    /// <summary>
    /// Keepsakes (G10) from GitHub's merged pull requests: each one merged after the workspace began following earns one,
    /// once ever (by its id). Said under the tracker's quests; cosmetic, and nothing else follows from it.
    /// </summary>
    async Task EarnAsync(QuestSource following, IQuestSource source)
    {
        if (source is not IKeepsakeSource keepsakes || _paddock.WorkspaceId is not { } workspace)
            return;
        var earned = await keepsakes.EarnedAsync(workspace, following.Where, following.Since, line => _host.ShellAsync(_paddock.Owner, line));
        if (earned.Count > 0)
            await _host.EditFlockAsync(_paddock.Owner, d => d.WithKeepsakes(earned));
        var count = _host.FlockOf(_paddock.Owner)?.KeepsakesOf(workspace) ?? 0;
        _paddock.Keepsakes = count;
        _tracker.Children.Add(Secondary(new TextBlock
        {
            Text = $"{(count > 0 ? Count(count, Tr.Pasture_KeepsakesOne, Tr.Pasture_KeepsakesMany) : Tr.Pasture_KeepsakesNone)}. {Tr.Pasture_KeepsakesNote}",
            Classes = { "caption" }, TextWrapping = TextWrapping.Wrap,
        }));
    }

    static TextBlock Group(string text)
    {
        var heading = new TextBlock { Text = text, Classes = { "caption" }, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
        return Secondary(heading);
    }

    static TextBlock Secondary(TextBlock text)
    {
        text.Bind(TextBlock.ForegroundProperty, text.GetResourceObservable("FiliTextSecondaryBrush"));
        return text;
    }

    /// <summary>The quests as they are now: open first, then done; each a box to tick and a button to take it off.</summary>
    void Fill()
    {
        _list.Children.Clear();
        var quests = _paddock.WorkspaceId is { } workspace && _host.FlockOf(_paddock.Owner) is { } flock ? flock.QuestsOf(workspace) : [];
        if (quests.Count == 0)
        {
            var empty = new TextBlock { Text = Tr.Pasture_QuestsEmpty, Classes = { "body2" } };
            empty.Bind(TextBlock.ForegroundProperty, empty.GetResourceObservable("FiliTextSecondaryBrush"));
            _list.Children.Add(empty);
            return;
        }
        foreach (var (id, quest) in quests)
        {
            var given = quest.Sheep is { } sheep && _paddock.Sheep.FirstOrDefault(s => FlockDocument.SheepIdOf(s.Item.Terminal) == sheep) is { } on
                ? $" ({Fmt(Tr.Pasture_QuestGivenTo, on.DisplayName)})" : "";
            var box = new CheckBox
            {
                Content = new TextBlock { Text = quest.Text + given, TextWrapping = TextWrapping.Wrap },
                IsChecked = quest.Done is not null,
            };
            AutomationProperties.SetName(box, quest.Text + given);
            box.IsCheckedChanged += async (_, _) =>
                await EditAsync(d => d.WithQuestDone(id, box.IsChecked == true ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() : null));
            var remove = new Button { Classes = { "icon", "small" }, Content = new PathIcon { Data = PeguIcons.Get(Material.Icons.MaterialIconKind.Close) } };
            var removeWords = Fmt(Tr.Pasture_RemoveQuest, quest.Text);
            ToolTip.SetTip(remove, removeWords);
            AutomationProperties.SetName(remove, removeWords);
            remove.Click += async (_, _) => await EditAsync(d => d.WithoutQuest(id));
            DockPanel.SetDock(remove, Dock.Right);
            _list.Children.Add(new DockPanel { LastChildFill = true, Children = { remove, box } });
        }
    }

    async Task AddAsync()
    {
        if (string.IsNullOrWhiteSpace(_new.Text) || _paddock.WorkspaceId is not { } workspace)
            return;
        var (id, text, now) = (Guid.NewGuid().ToString("N")[..12], _new.Text, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        if (await EditAsync(d => d.AddQuest(id, workspace, text, now)))
        {
            _new.Text = "";
            _new.Focus();
        }
    }

    async Task<bool> EditAsync(Func<FlockDocument, FlockDocument> edit)
    {
        var stored = await _host.EditFlockAsync(_paddock.Owner, edit);
        _failed.IsVisible = !stored;
        Fill();
        return stored;
    }
}
