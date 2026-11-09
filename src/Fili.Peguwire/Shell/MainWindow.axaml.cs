using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Shell;

public partial class MainWindow : Window
{
    bool _detached;

    public MainWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
        // App chords are taken on the way down, before the terminal control sees the key (06 §5).
        AddHandler(KeyDownEvent, OnChord, RoutingStrategies.Tunnel);
        // Where keyboard focus is decides what counts as read (P8).
        AddHandler(GotFocusEvent, (_, e) => ViewModel?.KeyboardFocusIn(SlotOf(e.Source)), RoutingStrategies.Bubble, handledEventsToo: true);
        Activated += (_, _) => ViewModel?.WindowActive(true);
        Deactivated += (_, _) => ViewModel?.WindowActive(false);
        // Tunnel: the terminal control handles its own pointer events.
        PaneGrid.AddHandler(PointerPressedEvent, OnPanePointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        Tree.ContextRequested += OnTreeContextRequested;
        // A right press would select the row (or tab), and selecting opens it: the menu alone must not move panes.
        Tree.AddHandler(PointerPressedEvent, IgnoreRightPress, RoutingStrategies.Tunnel);
        TabStrip.AddHandler(PointerPressedEvent, IgnoreRightPress, RoutingStrategies.Tunnel);
        // Terminals are dragged from the sidebar or a pane's title bar onto a pane (M9).
        Tree.AddHandler(PointerPressedEvent, OnTreePointerPressed, RoutingStrategies.Tunnel);
        Tree.KeyDown += OnTreeKeyDown;
        PaneGrid.AddHandler(PointerPressedEvent, OnPaneTitlePressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnDragPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnDragPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        DragDrop.SetAllowDrop(PaneGrid, true);
        PaneGrid.AddHandler(DragDrop.DragOverEvent, OnPaneDragOver);
        PaneGrid.AddHandler(DragDrop.DragLeaveEvent, (_, _) => DropPreview.IsVisible = false);
        PaneGrid.AddHandler(DragDrop.DropEvent, OnPaneDrop);
        DividerLayer.AddHandler(Thumb.DragDeltaEvent, OnDividerDragDelta);
        DividerLayer.AddHandler(Thumb.DragCompletedEvent, OnDividerDragCompleted);
        // Groups are the tree's top-level items: they open by default and remember it.
        Tree.ContainerPrepared += (_, e) =>
        {
            if (e.Container is TreeViewItem item && item.DataContext is WorkspaceGroupViewModel)
                item.Bind(TreeViewItem.IsExpandedProperty, new Binding(nameof(WorkspaceGroupViewModel.IsExpanded)) { Mode = BindingMode.TwoWay });
        };
        PaletteBox.KeyDown += OnPaletteKey;
        PaletteList.DoubleTapped += async (_, _) => await RunPaletteAsync();
        DataContextChanged += (_, _) =>
        {
            if (ViewModel is not { } vm)
                return;
            vm.NewTerminalRequested += dialog => _ = NewTerminalWindow.ShowAsync(this, dialog);
            vm.SettingsRequested += dialog => _ = SettingsWindow.ShowAsync(this, dialog);
            vm.SettingsApplied += settings => App.ApplyTheme(settings.Theme);
            vm.ConfirmPaste = ConfirmPasteAsync;
            vm.AboutRequested += () => _ = AboutWindow.ShowAsync(this, vm.Updates.Version);
            // The updater waits for this process; closing is the usual close (panes detach, nothing ends).
            vm.Updates.RestartRequested += Close;
        };
        // The button goes away with the banner once connected: give the keys back to the pane, or they go nowhere.
        BannerAction.Click += (_, _) => Dispatcher.Post(() => ViewModel?.RefocusPane());
        InstallHc.Click += async (_, _) => await Launcher.LaunchUriAsync(new Uri(Connection.ConnectionViewModel.InstallPage));
        ChooseHc.Click += async (_, _) =>
        {
            if (ViewModel is not { } vm)
                return;
            var picked = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Where is hc?", AllowMultiple = false });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path && vm.Connection.UseHc(path) is { } error)
                await Inform("That file cannot be used", error);
        };
        TabStrip.ContextRequested += OnTabContextRequested;
    }

    MainViewModel? ViewModel => DataContext as MainViewModel;

    static PaneSlotViewModel? SlotOf(object? source) =>
        (source as Visual)?.GetSelfAndVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<PaneSlotViewModel>().FirstOrDefault();

    // Only marks the pane: a click on the terminal focuses it anyway, and moving focus here would
    // un-press a title-bar button (Avalonia releases a Button that loses focus) so it never clicks.
    void OnPanePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (SlotOf(e.Source) is { } slot && ViewModel is { } vm)
            vm.PaneGotFocus(slot);
    }

    // ---- Drag and drop (M9) ---------------------------------------------------------------------

    static readonly DataFormat<string> TerminalFormat = DataFormat.CreateStringApplicationFormat("peguwire-terminal");
    const double DragThreshold = 6;

    /// <summary>A left press that may become a drag: what it would carry, and where it started.</summary>
    sealed record PendingDrag(PointerPressedEventArgs Press, Point Start, string Address, int? FromPane, TerminalItemViewModel? Row);

    PendingDrag? _pending;

    /// <summary>
    /// A left press on a terminal row is held back from the tree: selecting opens the terminal, which
    /// a drag must not do first. Let go without moving, and it opens as a click always did.
    /// </summary>
    void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Tree).Properties.IsLeftButtonPressed
            || (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<TerminalItemViewModel>().FirstOrDefault() is not { } row)
            return;
        _pending = new PendingDrag(e, e.GetPosition(this), row.Address, null, row);
        e.Handled = true;
    }

    void OnPaneTitlePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(PaneGrid).Properties.IsLeftButtonPressed || e.Source is not Visual source
            || source.GetSelfAndVisualAncestors().OfType<Button>().Any()
            || !source.GetSelfAndVisualAncestors().OfType<Control>().Any(c => c.Classes.Contains("paneTitle"))
            || SlotOf(source) is not { Address: { } address } slot)
            return;
        _pending = new PendingDrag(e, e.GetPosition(this), address, slot.Index, null);
    }

    async void OnDragPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pending is not { } pending)
            return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _pending = null;
            return;
        }

        var moved = e.GetPosition(this) - pending.Start;
        if (Math.Abs(moved.X) < DragThreshold && Math.Abs(moved.Y) < DragThreshold)
            return;
        _pending = null;
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(TerminalFormat, $"{pending.Address}\n{pending.FromPane?.ToString() ?? ""}"));
        try
        {
            await DragDrop.DoDragDropAsync(pending.Press, data, DragDropEffects.Move);
        }
        finally
        {
            DropPreview.IsVisible = false;
        }
    }

    void OnDragPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        // Pressed and let go on a row without dragging: the click the tree did not get.
        if (_pending is { Row: { } row } && ViewModel is { } vm)
            vm.SelectedNode = row;
        _pending = null;
    }

    /// <summary>The pane under the pointer, its pixel rectangle, and where in it the drop would land.</summary>
    (PaneSlotViewModel Slot, Rect Rect, SplitSide? Side)? DropTarget(DragEventArgs e)
    {
        if (ViewModel is not { } vm || PaneGrid.ItemsPanelRoot is not UnitPanel panel)
            return null;
        var p = e.GetPosition(panel);
        foreach (var slot in vm.Slots)
        {
            var rect = panel.PixelRect(slot.Rect, panel.Bounds.Size);
            if (rect.Width > 0 && rect.Height > 0 && rect.Contains(p))
                return (slot, rect, SplitGeometry.DropSide((p.X - rect.X) / rect.Width, (p.Y - rect.Y) / rect.Height));
        }

        return null;
    }

    static (string Address, int? From)? Dragged(DragEventArgs e) =>
        e.DataTransfer.TryGetValue(TerminalFormat) is { } text && text.Split('\n') is [var address, var from]
            ? (address, int.TryParse(from, out var i) ? i : null)
            : null;

    void OnPaneDragOver(object? sender, DragEventArgs e)
    {
        if (Dragged(e) is null || DropTarget(e) is not { } target || PaneGrid.ItemsPanelRoot is not { } panel)
        {
            e.DragEffects = DragDropEffects.None;
            DropPreview.IsVisible = false;
            return;
        }

        e.DragEffects = DragDropEffects.Move;
        var r = target.Rect;
        var preview = target.Side switch
        {
            SplitSide.Left => r.WithWidth(r.Width / 2),
            SplitSide.Right => new Rect(r.X + r.Width / 2, r.Y, r.Width / 2, r.Height),
            SplitSide.Top => r.WithHeight(r.Height / 2),
            SplitSide.Bottom => new Rect(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2),
            _ => r,
        };
        ShowPreview(panel, preview);
    }

    async void OnPaneDrop(object? sender, DragEventArgs e)
    {
        DropPreview.IsVisible = false;
        if (ViewModel is not { } vm || Dragged(e) is not { } dragged || DropTarget(e) is not { } target)
            return;
        e.DragEffects = DragDropEffects.Move;
        await vm.DropAsync(dragged.Address, target.Slot.Index, target.Side, dragged.From);
    }

    void ShowPreview(Visual from, Rect rect)
    {
        var origin = from.TranslatePoint(rect.Position, DropLayer) ?? rect.Position;
        Canvas.SetLeft(DropPreview, origin.X);
        Canvas.SetTop(DropPreview, origin.Y);
        (DropPreview.Width, DropPreview.Height) = (Math.Max(2, rect.Width), Math.Max(2, rect.Height));
        DropPreview.IsVisible = true;
    }

    /// <summary>Where a divider dragged by <paramref name="by"/> pixels would sit, in its split's terms.</summary>
    double? DividerRatio(DividerViewModel divider, Vector by)
    {
        if (DividerLayer.ItemsPanelRoot is not { } panel || panel.Bounds.Width <= 0 || panel.Bounds.Height <= 0)
            return null;
        var d = divider.Divider;
        var position = divider.IsVertical ? d.Position + by.X / panel.Bounds.Width : d.Position + by.Y / panel.Bounds.Height;
        return d.RatioAt(position);
    }

    void OnDividerDragDelta(object? sender, VectorEventArgs e)
    {
        if ((e.Source as Control)?.DataContext is not DividerViewModel divider || DividerLayer.ItemsPanelRoot is not UnitPanel panel
            || DividerRatio(divider, e.Vector) is not { } ratio)
            return;
        // A line where it would land; the panes resize once, when it is let go (each resize is a RESIZE to the core).
        var line = divider.Divider with { Ratio = ratio };
        var at = new DividerViewModel(line).Rect;
        var rect = panel.PixelRect(at, panel.Bounds.Size);
        ShowPreview(panel, divider.IsVertical ? new Rect(rect.Center.X - 1, rect.Y, 2, rect.Height) : new Rect(rect.X, rect.Center.Y - 1, rect.Width, 2));
    }

    async void OnDividerDragCompleted(object? sender, VectorEventArgs e)
    {
        DropPreview.IsVisible = false;
        if ((e.Source as Control)?.DataContext is DividerViewModel divider && ViewModel is { } vm && DividerRatio(divider, e.Vector) is { } ratio)
            await vm.SetRatioAsync(divider.Divider.Path, ratio);
    }

    /// <summary>Keyboard focus to the sidebar, on the selected row (else the first); Esc there returns to the pane.</summary>
    void FocusSidebar()
    {
        var row = Tree.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault(i => i.IsSelected)
            ?? Tree.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault();
        if (row is null || !row.Focus(NavigationMethod.Tab))
            Tree.Focus(NavigationMethod.Tab);
    }

    void OnTreeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && ViewModel is { } vm)
        {
            vm.RefocusPane();
            e.Handled = true;
        }
    }

    static void IgnoreRightPress(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Visual v && e.GetCurrentPoint(v).Properties.IsRightButtonPressed)
            e.Handled = true;
    }

    void OnChord(object? sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm || vm.Palette.IsOpen)
            return;
        Action? chord = vm.Chords.Find(e.Key, e.KeyModifiers) switch
        {
            ChordMap.NextTab => () => vm.CycleTab(1),
            ChordMap.PreviousTab => () => vm.CycleTab(-1),
            ChordMap.Palette => OpenPalette,
            ChordMap.NewTerminal => () => vm.NewTerminalCommand.Execute(null),
            ChordMap.NextNeedsYou => () => _ = vm.JumpToNextNeedsYouAsync(),
            ChordMap.MarkRead => () => _ = vm.MarkFocusedReadAsync(),
            ChordMap.FocusLeft => () => vm.FocusPaneBy(-1, 0),
            ChordMap.FocusRight => () => vm.FocusPaneBy(1, 0),
            ChordMap.FocusUp => () => vm.FocusPaneBy(0, -1),
            ChordMap.FocusDown => () => vm.FocusPaneBy(0, 1),
            ChordMap.Copy => () => _ = vm.CopyFocusedAsync(),
            ChordMap.Paste => () => _ = vm.PasteFocusedAsync(),
            ChordMap.SplitRight => () => _ = vm.SplitFocusedAsync(SplitSide.Right),
            ChordMap.SplitDown => () => _ = vm.SplitFocusedAsync(SplitSide.Bottom),
            ChordMap.ClosePane => () => _ = vm.CloseFocusedPaneAsync(),
            ChordMap.FocusSidebar => FocusSidebar,
            _ => null,
        };
        if (chord is null)
            return;
        e.Handled = true; // never reaches the program
        chord();
    }

    /// <summary>A paste the program could run line by line, or a large one, is confirmed first; Cancel is the default.</summary>
    Task<bool> ConfirmPasteAsync(string address, int lines, int characters) =>
        Confirm(lines > 1 ? $"Paste {lines} lines into {address}?" : $"Paste {characters:N0} characters into {address}?",
            lines > 1
                ? "The program did not ask for bracketed paste, so it may run each line as it arrives."
                : "That is a large paste; it goes to the program as if typed.",
            "Paste", destructive: false);

    void OnTabContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (ViewModel is not { } vm || vm.IsLayoutReadOnly || (e.Source as Control)?.DataContext is not TabViewModel tab)
            return;
        var menu = new ContextMenu
        {
            ItemsSource = new List<Control>
            {
                Item("Rename…", async () =>
                {
                    if (await Prompt("Rename tab", vm.TabName(tab.Id) ?? tab.Title, "Blank: named after its first terminal.") is { } name)
                        await vm.RenameTabAsync(tab.Id, name);
                }),
                Item("Close tab", () => vm.CloseTabCommand.ExecuteAsync(tab)),
            },
        };
        menu.Open(e.Source as Control);
        e.Handled = true;
    }

    void OpenPalette()
    {
        ViewModel?.OpenPalette();
        PaletteBox.Focus();
    }

    async void OnPaletteKey(object? sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm)
            return;
        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                vm.Palette.Close();
                vm.FocusPane(FocusedIndex(vm));
                break;
            case Key.Down or Key.Up:
                e.Handled = true;
                vm.Palette.Move(e.Key == Key.Down ? 1 : -1);
                break;
            case Key.Enter:
                e.Handled = true;
                await RunPaletteAsync();
                break;
        }
    }

    static int FocusedIndex(MainViewModel vm) => vm.Slots.FirstOrDefault(s => s.IsFocused)?.Index ?? 0;

    async Task RunPaletteAsync()
    {
        if (ViewModel is not { } vm)
            return;
        await vm.Palette.RunSelectedAsync();
        if (!vm.Palette.IsOpen)
            vm.FocusPane(FocusedIndex(vm));
    }

    /// <summary>
    /// Context menus are built when asked, from the current workspaces. View actions first; below a
    /// separator, the two that end a program or drop its record, each behind a confirmation (P13).
    /// </summary>
    void OnTreeContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (ViewModel is not { } vm || (e.Source as Control)?.DataContext is not { } node)
            return;
        var items = new List<Control>();
        switch (node)
        {
            case TerminalItemViewModel terminal:
            {
                items.Add(Item("Mark read", () => vm.MarkReadAsync(terminal.Address), enabled: terminal.IsUnread));
                items.Add(Item(terminal.IsPinned ? "Unpin" : "Pin", () => vm.TogglePinAsync(terminal)));
                items.Add(Item("Rename…", async () =>
                {
                    if (await Prompt("Rename terminal", terminal.Title, "Shown in Peguwire only. Blank: the core's name.") is { } name)
                        await vm.RenameTerminalAsync(terminal.Address, name);
                }, enabled: !vm.IsLayoutReadOnly));
                items.Add(Item(terminal.IsKept ? "Stop keeping after loss" : "Keep after loss", () => vm.ToggleKeepAsync(terminal), enabled: !terminal.IsEnded));
                var current = terminal.Terminal.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel);
                var move = new MenuItem { Header = "Move to workspace" };
                foreach (var (id, name) in vm.WorkspaceChoices())
                    move.Items.Add(Item(name, () => vm.MoveToWorkspaceAsync(terminal, id), enabled: id != current));
                move.Items.Add(new Separator());
                move.Items.Add(Item("Unassigned", () => vm.MoveToWorkspaceAsync(terminal, null), enabled: !string.IsNullOrEmpty(current)));
                items.Add(move);
                items.Add(Item("Copy address", () => Clipboard?.SetTextAsync(terminal.Address) ?? Task.CompletedTask));
                items.Add(new Separator());
                items.Add(Item("End terminal…", () => ConfirmEndAsync(vm, terminal), enabled: !terminal.IsEnded));
                items.Add(Item("Remove from list…", () => ConfirmRemoveAsync(vm, terminal), enabled: terminal.IsEnded));
                break;
            }
            case WorkspaceGroupViewModel { WorkspaceId: { } id } group when !vm.IsLayoutReadOnly:
                items.Add(Item("Rename…", async () =>
                {
                    if (await Prompt("Rename workspace", group.Name) is { } name)
                        await vm.RenameWorkspaceAsync(id, name);
                }));
                var colours = new MenuItem { Header = "Terminal colours" };
                var scheme = vm.SchemeOf(id);
                colours.ItemsSource = TerminalPane.TerminalSchemes.All
                    .Select(s => Item(s == scheme ? $"✓ {s}" : s, () => vm.SetSchemeAsync(id, s)))
                    .ToList();
                items.Add(colours);
                items.Add(Item("Remove workspace", () => vm.RemoveWorkspaceAsync(id)));
                break;
            default:
                return;
        }

        var menu = new ContextMenu { ItemsSource = items };
        menu.Open(e.Source as Control);
        e.Handled = true;
    }

    async Task ConfirmEndAsync(MainViewModel vm, TerminalItemViewModel terminal)
    {
        var program = terminal.Terminal.Foreground?.Name is { Length: > 0 } fg ? fg : terminal.Detail;
        var where = terminal.Terminal.Cwd is { Length: > 0 } cwd ? $" in {cwd}" : "";
        if (await Confirm($"End {terminal.Address} \"{terminal.Title}\"?",
                $"This stops {program}{where}. Other viewers lose it too. Closing the pane instead keeps it running.", "End it"))
            await vm.EndConfirmedAsync(terminal);
    }

    async Task ConfirmRemoveAsync(MainViewModel vm, TerminalItemViewModel terminal)
    {
        if (await Confirm($"Remove {terminal.Address} \"{terminal.Title}\" from the list?",
                "Its record and last screen go, for every Herdr client. Its program has already ended.", "Remove"))
            await vm.RemoveConfirmedAsync(terminal);
    }

    static MenuItem Item(string header, Func<Task> action, bool enabled = true)
    {
        var item = new MenuItem { Header = header, IsEnabled = enabled };
        item.Click += async (_, _) => await action();
        return item;
    }

    /// <summary>A yes/no question whose safe answer is the default (Esc and Enter both cancel).</summary>
    Task<bool> Confirm(string title, string message, string action, bool destructive = true)
    {
        var cancel = new Button { Content = "Cancel", IsCancel = true, IsDefault = true, Classes = { "text" } };
        var go = new Button { Content = action, Classes = { "filled", destructive ? "error" : "primary" } };
        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(24, 16),
                Spacing = 16,
                Width = 420,
                Children =
                {
                    new TextBlock { Text = title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = message, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, go } },
                },
            },
        };
        cancel.Click += (_, _) => dialog.Close(false);
        go.Click += (_, _) => dialog.Close(true);
        dialog.Opened += (_, _) => cancel.Focus();
        return dialog.ShowDialog<bool>(this);
    }

    /// <summary>A message with one OK button.</summary>
    Task Inform(string title, string message)
    {
        var ok = new Button { Content = "OK", IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right };
        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(24, 16),
                Spacing = 16,
                Width = 420,
                Children =
                {
                    new TextBlock { Text = title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = message, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap },
                    ok,
                },
            },
        };
        ok.Click += (_, _) => dialog.Close();
        return dialog.ShowDialog(this);
    }

    /// <summary>A one-line text prompt; null when cancelled.</summary>
    async Task<string?> Prompt(string title, string text, string? hint = null)
    {
        var box = new TextBox { Text = text, MinWidth = 280 };
        var hintText = new TextBlock { Text = hint ?? "", Classes = { "caption" }, IsVisible = hint is not null, TextWrapping = TextWrapping.Wrap, MaxWidth = 280 };
        var ok = new Button { Content = "OK", IsDefault = true };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Classes = { "text" } };
        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Spacing = 12,
                Children =
                {
                    box,
                    hintText,
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } },
                },
            },
        };
        ok.Click += (_, _) => dialog.Close(box.Text);
        cancel.Click += (_, _) => dialog.Close(null);
        dialog.Opened += (_, _) =>
        {
            box.Focus();
            box.SelectAll();
        };
        return await dialog.ShowDialog<string?>(this);
    }

    /// <summary>Closing detaches first (CLOSE on every pane's stream), then closes for real. Nothing ends.</summary>
    async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_detached || DataContext is not MainViewModel vm)
            return;
        e.Cancel = true;
        _detached = true;
        try
        {
            await vm.CloseAsync();
            vm.Updates.Closing(); // a ready update applies once this process has exited
        }
        finally
        {
            Close();
        }
    }
}

/// <summary>Converters the shell's bindings use.</summary>
public static class ShellConverters
{
    /// <summary>Ended terminals dim.</summary>
    public static readonly IValueConverter EndedOpacity = new FuncValueConverter<bool, double>(ended => ended ? 0.6 : 1.0);

    /// <summary>The current workspace's group header is bold.</summary>
    public static readonly IValueConverter CurrentWeight = new FuncValueConverter<bool, FontWeight>(current => current ? FontWeight.Bold : FontWeight.Normal);

    /// <summary>Panes in a split get a border; a single pane is only the terminal.</summary>
    public static readonly IValueConverter SplitBorder = new FuncValueConverter<bool, Thickness>(split => split ? new Thickness(1) : default);

    /// <summary>A divider's pointer: left-right for an upright one, up-down for a flat one.</summary>
    public static readonly IValueConverter DividerCursor = new FuncValueConverter<bool, Cursor>(vertical =>
        new Cursor(vertical ? StandardCursorType.SizeWestEast : StandardCursorType.SizeNorthSouth));

    /// <summary>A machine's dot: primary when connected, the error colour when not (its line also says it in words).</summary>
    public static readonly IValueConverter MachineDot = new FuncValueConverter<bool, IBrush?>(connected =>
        Application.Current is { } app && app.TryGetResource(connected ? "FiliPrimaryBrush" : "FiliErrorTextBrush", app.ActualThemeVariant, out var brush)
            ? brush as IBrush
            : null);

    /// <summary>The focused pane's border takes the primary colour.</summary>
    public static readonly IValueConverter FocusBrush = new FuncValueConverter<bool, IBrush?>(focused =>
        Application.Current is { } app && app.TryGetResource(focused ? "FiliPrimaryBrush" : "FiliDividerBrush", app.ActualThemeVariant, out var brush)
            ? brush as IBrush
            : null);
}
