using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Fili.Peguwire.Shell;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

internal sealed class ValleyStudyView : UserControl
{
    enum Layout { Live, Workbench, List }
    enum Page { Map, Queue, Sessions, Reader }

    readonly ValleyState _state;
    readonly MainViewModel _main;
    readonly ValleyView _map;
    readonly ValleyCutawayView? _cutaway;
    readonly Grid _body = new() { ColumnDefinitions = new("*,0,0") };
    readonly GridSplitter _split = new() { ResizeDirection = GridResizeDirection.Columns, ResizeBehavior = GridResizeBehavior.PreviousAndNext };
    readonly TextBox _query = new() { PlaceholderText = Tr.Pasture_StudyFind };
    readonly Button _inbox = new();
    readonly Button _back;
    readonly Button _expand;
    readonly Button _open;
    readonly Button _locate;
    readonly TextBlock _caption = Text("", heading: true);
    readonly TextBlock _connection = Text("");
    readonly TextBlock _source = Text(Tr.Pasture_StudySample);
    readonly TextBlock _notice = Text("");
    readonly StackPanel _rows = new() { Spacing = 6 };
    readonly StackPanel _reading = new() { Spacing = 12 };
    readonly ScrollViewer _queue;
    readonly ScrollViewer _readerScroll;
    readonly Border _reader;
    readonly Dictionary<ValleySessionKey, Vector> _readingOffsets = [];
    readonly List<ValleySessionKey> _queueOrder = [];
    readonly Dictionary<ValleySessionKey, (ValleySession Data, Control Row)> _rowCache = [];
    readonly Dictionary<string, Control> _groupCache = new(StringComparer.Ordinal);
    readonly ComboBox _overlay;
    readonly ComboBox _zoom;
    readonly ComboBox _filter;
    readonly ComboBox _layout;
    Layout _mode;
    Page _page;
    Page _returnPage;
    ValleySessionKey? _selected;
    ValleySession? _rendered;
    bool _fullReader;
    bool _side;
    bool _workbenchSplit;
    ValleySessionKey? _marked;
    Vector? _beforeReader;
    (Vector Map, Vector Queue, Vector Reader)? _returnOffsets;

    public ValleyStudyView(MainViewModel main, ValleyState state)
    {
        (_main, _state) = (main, state);
        _map = new(main, state);
        _map.Inspect += key => Inspect(key, full: false);
        _map.OpenResearchTerminal += Open;
        if (state.Cutaway)
        {
            _cutaway = new(state, main);
            _cutaway.OpenTerminal += Open;
            _cutaway.Read += key => Inspect(key, full: true);
        }
        _layout = Picker(Tr.Pasture_Valley, [Tr.Pasture_StudyLive, Tr.Pasture_StudyWorkbench, Tr.Pasture_StudyList]);
        _overlay = Picker(Tr.Pasture_StudyOverlay, [Tr.Pasture_StudyOverview, Tr.Pasture_StudyAttention, Tr.Pasture_StudyConnectivity]);
        _zoom = Picker(Tr.Pasture_StudyZoom, ["100%", "125%", "150%"]);
        _filter = Picker(Tr.Pasture_StudyAttention, [Tr.Pasture_StudyOverview, Tr.Pasture_StudyQuestion, Tr.Pasture_StudyPermission]);
        _back = Action(Tr.Common_Back, () =>
        {
            var wasReader = _page == Page.Reader;
            if (wasReader)
                _page = _returnPage;
            else if (_mode == Layout.List)
                _page = Page.Sessions;
            else
                _page = Page.Map;
            var returnToAnchor = wasReader && _cutaway is not null && _page == Page.Map ? _selected : null;
            if (_page == Page.Map)
                _selected = null;
            _fullReader = false;
            Refresh();
            if (_page == Page.Map)
                RestoreMap();
            FocusEntry();
            if (returnToAnchor is { } anchor)
                Dispatcher.UIThread.Post(() => _cutaway!.ShowPreview(anchor), DispatcherPriority.Loaded);
        });
        var map = Action(Tr.Pasture_Valley, () => Navigate(Page.Map));
        var workbench = Action(Tr.Pasture_StudyWorkbench, () => Navigate(Page.Queue));
        var sessions = Action(Tr.Pasture_StudyList, () => Navigate(Page.Sessions));
        _inbox.Click += (_, _) => Navigate(Page.Queue);
        var find = Action(Tr.Pasture_StudyFind, Find);
        _expand = Action(Tr.Pasture_StudyRead, () =>
        {
            if (_mode == Layout.Workbench)
                _page = Page.Reader;
            _fullReader = true;
            Refresh();
        });
        _open = new() { Content = Tr.Pasture_OpenTerminal };
        _open.Click += async (_, _) => { if (_selected is { } key) await Open(key); };
        _locate = Action(Tr.Pasture_StudyLocate, () => { if (_selected is { } key) Locate(key); });
        _query.TextChanged += (_, _) => RefreshRows();
        AutomationProperties.SetName(_query, Tr.Pasture_StudyFind);
        _layout.SelectionChanged += (_, _) =>
        {
            _mode = (Layout)Math.Max(0, _layout.SelectedIndex);
            workbench.IsVisible = _mode == Layout.Workbench;
            map.IsVisible = _mode != Layout.List;
            Navigate(_mode == Layout.List ? Page.Sessions : Page.Map);
        };
        _overlay.SelectionChanged += (_, _) => Refresh();
        _zoom.SelectionChanged += (_, _) => _map.SetResearchZoom(1 + Math.Max(0, _zoom.SelectedIndex) * 0.25);
        _filter.SelectionChanged += (_, _) => RefreshRows();

        _queue = new() { Content = _rows, Margin = new Thickness(12, 4) };
        _readerScroll = new() { Content = _reading, Margin = new Thickness(0, 8, 0, 0) };
        AutomationProperties.SetName(_readerScroll, Tr.Pasture_StudyInspect);
        var readerHeader = new StackPanel { Spacing = 4, Children = { _caption, _connection, _source, Bar(_open, _locate, _expand) } };
        _reader = new Border
        {
            Padding = new Thickness(12),
            Child = new DockPanel { Children = { readerHeader, _readerScroll } },
        };
        DockPanel.SetDock(readerHeader, Dock.Top);
        _reader.Bind(Border.BackgroundProperty, _reader.GetResourceObservable("FiliSurfaceBrush"));
        AutomationProperties.SetName(_split, Tr.Pasture_StudyInspect);
        _split.Focusable = true;
        _body.Children.Add((Control?)_cutaway ?? _map);
        _body.Children.Add(_queue);
        _body.Children.Add(_split);
        _body.Children.Add(_reader);
        workbench.IsVisible = false;
        var header = new StackPanel
        {
            Margin = new Thickness(12, 4), Spacing = 4,
            Children =
            {
                _cutaway is null ? Bar(_layout, map, workbench, _inbox, find, _back) : Bar(_inbox, find, _back),
                _cutaway is null ? Bar(_overlay, _zoom, _filter, sessions) : Bar(_filter),
                _query, _notice,
            },
        };
        DockPanel.SetDock(header, Dock.Top);
        Content = new DockPanel { Children = { header, _body } };
        SizeChanged += (_, _) => ArrangePages();
        Refresh();
    }

    ValleyResearch Data => _state.Research!;
    bool Wide => Bounds.Width >= 720;
    bool SplitWorkbench => Wide && _mode == Layout.Workbench && _page == Page.Reader;
    bool ShowReader => _selected is not null && (_page == Page.Reader || _page == Page.Map);
    Vector Camera
    {
        get => _cutaway?.Offset ?? _map.Camera;
        set { if (_cutaway is not null) _cutaway.Offset = value; else _map.Camera = value; }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _state.Changed += Refresh;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _state.Changed -= Refresh;
        base.OnDetachedFromVisualTree(e);
    }

    internal void FocusEntry()
    {
        if (ShowReader)
            (_open.IsEnabled ? _open : _back).Focus(NavigationMethod.Tab);
        else if (_page == Page.Sessions)
            _query.Focus(NavigationMethod.Tab);
        else if (_page == Page.Queue)
            _inbox.Focus(NavigationMethod.Tab);
        else if (_cutaway is not null)
            _cutaway.FocusEntry();
        else
            _map.FocusEntry();
        if (_returnOffsets is { } offsets)
        {
            _returnOffsets = null;
            Dispatcher.UIThread.Post(() =>
            {
                if ((_cutaway?.IsVisible ?? _map.IsVisible))
                    Camera = offsets.Map;
                _queue.Offset = offsets.Queue;
                _readerScroll.Offset = offsets.Reader;
            }, DispatcherPriority.Loaded);
        }
    }

    internal void Find()
    {
        Navigate(Page.Sessions);
        _query.Focus(NavigationMethod.Tab);
    }

    internal void Inbox() => Navigate(Page.Queue);

    void Navigate(Page page)
    {
        _cutaway?.DismissPreview();
        if (_page == Page.Map && _selected is not null && _beforeReader is null)
            _beforeReader = Camera;
        _page = page;
        _selected = null;
        _fullReader = false;
        _notice.Text = "";
        _main.LogValleyStudy(_mode.ToString(), page.ToString());
        Refresh();
        if (page == Page.Map)
            RestoreMap();
    }

    void RestoreMap()
    {
        if (_beforeReader is not { } camera)
            return;
        _beforeReader = null;
        Dispatcher.UIThread.Post(() => Camera = camera, DispatcherPriority.Loaded);
    }

    void Inspect(ValleySessionKey key, bool full)
    {
        if (Data.Find(key) is null)
            return;
        if (_page == Page.Map && _selected is null)
            _beforeReader = Camera;
        _selected = key;
        _marked = key;
        _fullReader = full;
        if (_page != Page.Map || _cutaway is not null)
        {
            if (_page != Page.Reader)
                _returnPage = _page;
            _page = Page.Reader;
        }
        else
            _returnPage = Page.Map;
        _notice.Text = "";
        _main.LogValleyStudy(_mode.ToString(), "inspect");
        Refresh();
        FocusEntry();
    }

    void Locate(ValleySessionKey key)
    {
        if (_mode == Layout.List)
            _layout.SelectedIndex = 0;
        _marked = key;
        Navigate(Page.Map);
        Dispatcher.UIThread.Post(() =>
        {
            if (_cutaway is not null) _cutaway.Locate(key);
            else _map.Locate(key);
        }, DispatcherPriority.Loaded);
    }

    async Task Open(ValleySessionKey key)
    {
        var started = Stopwatch.GetTimestamp();
        var offsets = (Camera, _queue.Offset, _readerScroll.Offset);
        _returnOffsets = offsets;
        var focused = _state.CanOpen(key.Machine) && Data.Find(key) is { Live: true, Target: { } item } &&
            ValleySessionKey.Of(key.Machine, item) == key && await _main.TryOpenValleyTerminalAsync(item);
        _main.LogValleyStudy(_mode.ToString(), "open", focused, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        if (!focused && _main.ShowsPasture)
        {
            _returnOffsets = null;
            _notice.Text = Tr.Pasture_StudyUnavailable;
            _notice.IsVisible = true;
        }
    }

    void Refresh()
    {
        var count = Data.Sessions.Count(s => s.NeedsAttention);
        _inbox.Content = Fmt(Tr.Pasture_StudyInbox, count);
        _notice.IsVisible = _notice.Text?.Length > 0;
        RefreshRows();
        RenderReader(_selected is { } key ? Data.Find(key) : null);
        _map.SetResearchContext((ValleyOverlay)_overlay.SelectedIndex, _marked);
        _cutaway?.Refresh();
        ArrangePages();
    }

    void ArrangePages()
    {
        _map.SetResearchViewportWidth(Bounds.Width);
        var show = ShowReader;
        var sample = HasSample(_rendered);
        var preview = _page == Page.Map && (_mode == Layout.Workbench || !Wide && !_fullReader);
        var side = Wide && (SplitWorkbench || show && _page == Page.Map && _mode == Layout.Live);
        if (_side != side || _workbenchSplit != SplitWorkbench)
        {
            _side = side;
            _workbenchSplit = SplitWorkbench;
            _body.ColumnDefinitions[1].Width = side ? new GridLength(8) : new GridLength(0);
            _body.ColumnDefinitions[2].Width = side ? new GridLength(2, GridUnitType.Star) : new GridLength(0);
            _body.ColumnDefinitions[0].Width = new GridLength(_workbenchSplit ? 1 : 3, GridUnitType.Star);
        }
        _map.IsVisible = _page == Page.Map && !(show && _fullReader && !Wide);
        if (_cutaway is not null)
            _cutaway.IsVisible = _page == Page.Map;
        _overlay.IsVisible = _page == Page.Map;
        _zoom.IsVisible = _overlay.IsVisible;
        _queue.IsVisible = _page is Page.Queue or Page.Sessions || SplitWorkbench;
        _filter.IsVisible = _query.IsVisible = _queue.IsVisible;
        _reader.IsVisible = show;
        if (Grid.GetColumn(_reader) != (side ? 2 : 0))
            Grid.SetColumn(_reader, side ? 2 : 0);
        Grid.SetColumn(_split, 1);
        Grid.SetColumnSpan(_reader, side ? 1 : 3);
        _split.IsVisible = side;
        var sheet = preview && (!Wide || _mode == Layout.Workbench);
        _reader.VerticalAlignment = sheet ? VerticalAlignment.Bottom : VerticalAlignment.Stretch;
        _reader.HorizontalAlignment = sheet && Wide ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        _reader.MaxWidth = sheet && Wide ? Math.Min(440, Bounds.Width * 0.55) : double.PositiveInfinity;
        _reader.MaxHeight = sheet ? Math.Max(220, _body.Bounds.Height * 0.55) : double.PositiveInfinity;
        for (var i = 1; i < _reading.Children.Count; i++)
            _reading.Children[i].IsVisible = !preview;
        _expand.IsVisible = preview && (sample || _mode == Layout.Workbench);
        _source.IsVisible = sample && !preview;
        _back.IsVisible = show || _page == Page.Queue || (_page == Page.Sessions && _mode != Layout.List);
    }

    void RefreshRows()
    {
        if (_page is not (Page.Queue or Page.Sessions) && !SplitWorkbench)
            return;
        var queue = _page != Page.Sessions;
        var entries = Data.Sessions.Where(s => !queue || s.NeedsAttention || !s.Live && s.Activity is
            ValleyActivity.Question or ValleyActivity.Permission or ValleyActivity.Error or ValleyActivity.Blocked).ToArray();
        var keys = entries.Select(s => s.Key).ToHashSet();
        if (queue)
        {
            _queueOrder.RemoveAll(k => !keys.Contains(k));
            var known = _queueOrder.ToHashSet();
            _queueOrder.AddRange(entries.Where(s => !known.Contains(s.Key)).Select(s => s.Key));
        }
        var byKey = entries.ToDictionary(s => s.Key);
        var wanted = queue ? _queueOrder.Select(k => byKey[k]) : entries.OrderBy(s => s.Location, StringComparer.CurrentCultureIgnoreCase);
        var controls = new List<Control>();
        string? group = null;
        var filter = _filter.SelectedIndex switch { 1 => ValleyActivity.Question, 2 => ValleyActivity.Permission, _ => (ValleyActivity?)null };
        foreach (var s in wanted.Where(s => (filter is null || s.Activity == filter) && s.Matches(_query.Text ?? "")))
        {
            if (!queue && group != s.Location)
            {
                group = s.Location;
                if (!_groupCache.TryGetValue(group, out var title))
                    _groupCache[group] = title = Text(group, heading: true);
                controls.Add(title);
            }
            var data = Comparable(s);
            if (!_rowCache.TryGetValue(s.Key, out var row) || row.Data != data)
                _rowCache[s.Key] = row = (data, BuildRow(s));
            controls.Add(row.Row);
        }
        if (controls.Count == 0)
        {
            if (!_groupCache.TryGetValue("", out var empty))
                _groupCache[""] = empty = Text(Tr.Pasture_StudyNoResults);
            controls.Add(empty);
        }
        foreach (var removed in _rowCache.Keys.Where(k => Data.Find(k) is null).ToArray())
            _rowCache.Remove(removed);
        // Leave unchanged rows in place so focus and scroll are not reset by another agent reporting.
        var present = controls.ToHashSet();
        for (var i = _rows.Children.Count - 1; i >= 0; i--)
            if (!present.Contains(_rows.Children[i]))
                _rows.Children.RemoveAt(i);
        for (var i = 0; i < controls.Count; i++)
        {
            if (i < _rows.Children.Count && _rows.Children[i] == controls[i])
                continue;
            _rows.Children.Remove(controls[i]);
            _rows.Children.Insert(i, controls[i]);
        }
    }

    Control BuildRow(ValleySession s)
    {
        var inspect = Action(Tr.Pasture_StudyInspect, () => Inspect(s.Key, full: true));
        var locate = Action(Tr.Pasture_StudyLocate, () => Locate(s.Key));
        locate.IsVisible = s.OnMap;
        var open = new Button { Content = Tr.Pasture_OpenTerminal, IsEnabled = s.Target is not null };
        open.Click += async (_, _) => await Open(s.Key);
        foreach (var button in new[] { inspect, locate, open })
            AutomationProperties.SetName(button, $"{button.Content}: {s.Caption}");
        return new StackPanel
        {
            Spacing = 3,
            Children =
            {
                Text(s.Caption, heading: true), Text($"{Connection(s)} · {Status(s.Activity)}"),
                Text(s.Preview ?? "", preview: true), Bar(inspect, locate, open),
            },
        };
    }

    void RenderReader(ValleySession? s)
    {
        if (s is null)
        {
            if (_rendered is { } old)
                _readingOffsets[old.Key] = _readerScroll.Offset;
            _rendered = null;
            _caption.Text = Tr.Pasture_StudyUnavailable;
            _connection.Text = "";
            _open.IsEnabled = _locate.IsEnabled = false;
            _reading.Children.Clear();
            return;
        }
        if (_rendered is { } existing && Comparable(existing) == Comparable(s))
            return;
        if (_rendered is { } previous)
            _readingOffsets[previous.Key] = _readerScroll.Offset;
        _rendered = s;
        _caption.Text = s.Caption;
        _connection.Text = $"{Connection(s)} · {Status(s.Activity)}";
        _open.IsEnabled = s.Target is not null;
        _locate.IsEnabled = s.OnMap;
        _reading.Children.Clear();
        _reading.Children.Add(Readable(s.Preview ?? Status(s.Activity)));
        if (!string.IsNullOrWhiteSpace(s.Folder))
            _reading.Children.Add(Section(Tr.NewTerminal_Folder, Code(s.Folder)));
        if (s.Agent is not null || s.Key.AgentSession is not null)
            _reading.Children.Add(Section(Tr.Agent_Session, Readable(string.Join(" · ", new[] { s.Agent, s.Key.AgentSession }.OfType<string>()))));
        if (HasSample(s))
        {
            _reading.Children.Add(Section(Tr.NewTerminal_Command, Code(ValleyStudySample.Command)));
            _reading.Children.Add(Readable(ValleyStudySample.Request));
            _reading.Children.Add(Section(Tr.Pasture_StudyConversation, Readable(ValleyStudySample.Conversation)));
            _reading.Children.Add(Section(Tr.Pasture_StudyLogs, Code(ValleyStudySample.Log)));
            _reading.Children.Add(Section(Tr.Pasture_StudyFiles, Code(string.Join('\n', ValleyStudySample.Files))));
            _reading.Children.Add(Section(Tr.Pasture_StudyDiff, Code(ValleyStudySample.Diff)));
        }
        else
            _reading.Children.Add(Text(Tr.Pasture_StudyNoContent));
        Dispatcher.UIThread.Post(() =>
        {
            if (_rendered?.Key == s.Key)
                _readerScroll.Offset = _readingOffsets.GetValueOrDefault(s.Key);
        }, DispatcherPriority.Loaded);
    }

    bool HasSample(ValleySession? s) => _state.Demo && s is { Activity: ValleyActivity.Permission, Preview: ValleyStudySample.Permission };
    static ValleySession Comparable(ValleySession s) => s with { Seen = s.Live ? default : s.Seen };

    internal static string Connection(ValleySession s) => s.Live ? Tr.Pasture_StudyLiveStatus
        : Fmt(Tr.Pasture_StudyStale, s.Seen.ToLocalTime().ToString("g"));

    internal static string Status(ValleyActivity activity) => activity switch
    {
        ValleyActivity.Working => Tr.Terminal_Working,
        ValleyActivity.Question => Tr.Pasture_StudyQuestion,
        ValleyActivity.Permission => Tr.Pasture_StudyPermission,
        ValleyActivity.Idle => Tr.Terminal_Idle,
        ValleyActivity.Error => Tr.Pasture_StudyError,
        ValleyActivity.Blocked => Tr.Terminal_NeedsYou,
        ValleyActivity.Done => Tr.Terminal_Done,
        ValleyActivity.Ended => Tr.Ended_Ended,
        _ => Tr.Pasture_ValleyNoStatus,
    };

    static ComboBox Picker(string name, string[] values)
    {
        var picker = new ComboBox { ItemsSource = values, SelectedIndex = 0 };
        AutomationProperties.SetName(picker, name);
        return picker;
    }

    static WrapPanel Bar(params Control[] children)
    {
        var bar = new WrapPanel { ItemSpacing = 6, LineSpacing = 4 };
        foreach (var child in children)
            bar.Children.Add(child);
        return bar;
    }

    static Button Action(string label, Action action)
    {
        var button = new Button { Content = label };
        button.Click += (_, _) => action();
        return button;
    }

    static TextBlock Text(string text, bool heading = false, bool preview = false) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontWeight = heading ? FontWeight.SemiBold : FontWeight.Normal,
        MaxLines = preview ? 2 : 0, TextTrimming = preview ? TextTrimming.CharacterEllipsis : TextTrimming.None,
    };

    static SelectableTextBlock Readable(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };

    static Control Code(string text) => new ScrollViewer
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Content = new SelectableTextBlock { Text = text, FontFamily = FontFamily.Parse("Cascadia Mono,Consolas,monospace") },
    };

    static Control Section(string title, Control content) =>
        new StackPanel { Spacing = 4, Children = { Text(title, heading: true), content } };
}
