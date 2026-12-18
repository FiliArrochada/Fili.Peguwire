using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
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
using Fili.Peguwire.Connection;
using Fili.Peguwire.Icons;
using Material.Icons;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Templates;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The whole app in one view. The desktop window hosts it (title, title bar, closing); a phone or a
/// browser shows it directly. Dialogs open through <see cref="Dialogs"/>.
/// </summary>
public partial class MainView : UserControl
{
    bool _shown;

    /// <summary>Below this width (a phone) the sidebar is a drawer, not a column.</summary>
    const double CompactWidth = 760;

    bool _compact;

    /// <summary>
    /// Moves the sidebar between its column and the drawer; it is the same control, so its state stays.
    /// A compact view also shows one pane at a time and fills dialogs to its width.
    /// </summary>
    void SetCompact(bool compact)
    {
        if (compact == _compact)
            return;
        _compact = compact;
        Classes.Set("compact", compact);
        if (ViewModel is { } vm)
            vm.OnePane = compact;
        if (compact)
        {
            Root.Children.Remove(SidebarPane);
            DrawerHost.Child = SidebarPane;
        }
        else
        {
            DrawerLayer.IsVisible = false;
            DrawerHost.Child = null;
            Root.Children.Insert(0, SidebarPane);
        }

        ApplySidebarShown();
        ApplySidebarWidth();
        ApplyCompanion();
    }

    bool _sidebarHidden;

    /// <summary>
    /// Hides or shows the sidebar on a wide view, and remembers it. Hidden, the bar's menu button shows it again;
    /// a narrow view is not affected (its drawer opens from that button and closes by itself).
    /// </summary>
    void SetSidebarHidden(bool hidden)
    {
        _sidebarHidden = hidden;
        ViewModel?.SaveSidebarHidden(hidden);
        ApplySidebarShown();
        if (!hidden)
            Avalonia.Threading.Dispatcher.UIThread.Post(FocusSidebar, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>The sidebar in its column unless hidden on a wide view; the menu button wherever it is not shown.</summary>
    void ApplySidebarShown()
    {
        SidebarPane.IsVisible = _compact || !_sidebarHidden;
        MenuButton.IsVisible = _compact || _sidebarHidden;
    }

    /// <summary>The saved width on a wide view (within what the window leaves the panes); the drawer's own on a narrow one.</summary>
    void ApplySidebarWidth() =>
        SidebarPane.Width = _compact ? SidebarWidths.Default : SidebarWidthFor(ViewModel?.SidebarWidth ?? SidebarWidths.Default);

    Companion.CompanionView? _companionView;
    Companion.CompanionViewModel? _companionWatched;

    /// <summary>The companion's chord and button: opens or closes its panel (the close button inside does the same).</summary>
    void ToggleCompanion(Companion.CompanionViewModel companion)
    {
        WatchCompanion(companion);
        companion.Toggle();
    }

    void WatchCompanion(Companion.CompanionViewModel companion)
    {
        if (ReferenceEquals(_companionWatched, companion))
            return;
        _companionWatched = companion;
        companion.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Companion.CompanionViewModel.IsOpen))
                ApplyCompanion();
        };
    }

    /// <summary>
    /// The panel at the right on a wide view, a drawer from the right on a narrow one (owner decision 1); its view is
    /// made the first time it opens, and keeps its state when it moves between the two.
    /// </summary>
    void ApplyCompanion()
    {
        if (ViewModel?.Companion is not { } companion)
            return;
        var open = companion.IsOpen;
        if (open && _companionView is null)
            _companionView = new Companion.CompanionView { DataContext = companion };
        CompanionPane.Child = null;
        CompanionDrawerHost.Child = null;
        CompanionPane.IsVisible = open && !_compact;
        CompanionLayer.IsVisible = open && _compact;
        if (!open)
            return;
        if (_compact)
        {
            CompanionDrawerHost.Width = Math.Min(380, Math.Max(240, Bounds.Width - 48));
            CompanionDrawerHost.Child = _companionView;
        }
        else
        {
            CompanionPane.Child = _companionView;
        }
        Avalonia.Threading.Dispatcher.UIThread.Post(() => _companionView?.FocusInput(), Avalonia.Threading.DispatcherPriority.Loaded);
    }

    void CloseDrawer()
    {
        if (!_compact)
            return;
        DrawerLayer.IsVisible = false;
        // A row's menu goes with its row: left open, it would float over the pane with nothing under it.
        if (_openMenu is { IsOpen: true } menu)
            menu.Close();
    }

    /// <summary>Opens the drawer with keyboard focus in it, on the selected row (Esc or Back closes it).</summary>
    void OpenDrawer()
    {
        DrawerLayer.IsVisible = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(FocusSidebar, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    bool _touch;

    /// <summary>The platform's on-screen keyboard, set by a touch head; null on the desktop.</summary>
    public Common.ISoftKeyboard? Keyboard { get; init; }

    IInputPane? _inputPane;
    IInsetsManager? _insets;
    double _keyboard;

    // An app drawn edge to edge (Android 15 on) is neither kept clear of the system bars nor shrunk for
    // the keyboard: the view pads itself by the bars (the clock above, the navigation below) and lifts
    // its content by what the keyboard covers, so the top bar, the focused terminal and the key row show.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        var top = TopLevel.GetTopLevel(this);
        _inputPane = top?.InputPane;
        if (_inputPane is not null)
            _inputPane.StateChanged += OnInputPaneChanged;
        _insets = top?.InsetsManager;
        if (_insets is not null)
            _insets.SafeAreaChanged += OnSafeAreaChanged;
        // The safe area may first come while the window's scale is still 1 (seen on Android 17: 141 pixels
        // taken as 141 units, three times the status bar), and nothing says it again once the scale is known.
        _scaled = top;
        if (_scaled is not null)
            _scaled.ScalingChanged += OnScalingChanged;
        ApplyInsets();
    }

    TopLevel? _scaled;

    void OnScalingChanged(object? sender, EventArgs e) => ApplyInsets();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_inputPane is not null)
            _inputPane.StateChanged -= OnInputPaneChanged;
        if (_insets is not null)
            _insets.SafeAreaChanged -= OnSafeAreaChanged;
        if (_scaled is not null)
            _scaled.ScalingChanged -= OnScalingChanged;
        _scaled = null;
        _inputPane = null;
        _insets = null;
        _keyboard = 0;
        Padding = default;
        base.OnDetachedFromVisualTree(e);
    }

    void OnInputPaneChanged(object? sender, InputPaneStateEventArgs e)
    {
        _keyboard = KeyboardOverlap(e.EndRect);
        ApplyInsets();
    }

    void OnSafeAreaChanged(object? sender, SafeAreaChangedArgs e) => ApplyInsets();

    void ApplyInsets()
    {
        var safe = _insets?.SafeAreaPadding ?? default;
        Padding = new Thickness(safe.Left, safe.Top, safe.Right, Math.Max(safe.Bottom, _keyboard));
    }

    /// <summary>How far the keyboard (<paramref name="keyboard"/>, in the window's coordinates) reaches over this view's bottom.</summary>
    double KeyboardOverlap(Rect keyboard)
    {
        if (keyboard.Height <= 0 || TopLevel.GetTopLevel(this) is not { } top || this.TranslatePoint(new Point(0, Bounds.Height), top) is not { } bottom)
            return 0;
        return Math.Max(0, bottom.Y - keyboard.Top);
    }

    void OnPaneTapped(object? sender, TappedEventArgs e)
    {
        if (!_touch || Keyboard is null || e.Source is not Visual source
            || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not Devolutions.Terminal.TermControl focused
            || !(source == focused || focused.IsVisualAncestorOf(source)))
            return;
        Keyboard.Show();
    }

    /// <summary>
    /// Touch density (docs/design/18 D1): bigger targets, the key row, row menus and details always shown.
    /// Set from the head (a phone is touch) and then from whatever pressed last, apart from the width.
    /// </summary>
    void SetTouch(bool touch)
    {
        if (touch == _touch)
            return;
        _touch = touch;
        Classes.Set("touch", touch);
        Tree.Classes.Set("touch", touch);
        _overlay.Touch = touch;
    }

    public MainView()
    {
        InitializeComponent();
        // Made again as it opens too, so the names follow a language changed in Settings.
        LanguageMenu.Opening += (_, _) => FillLanguageMenu();
        Dialogs = _overlay = new OverlayDialogHost(DialogLayer);
        SetTouch(OperatingSystem.IsAndroid() || OperatingSystem.IsIOS());
        AddHandler(PointerPressedEvent, (_, e) => SetTouch(e.Pointer.Type == PointerType.Touch), RoutingStrategies.Tunnel, handledEventsToo: true);
        // A tap on the terminal that already has focus brings back a keyboard the person hid: Avalonia
        // shows it only when focus arrives, which it does not again.
        PaneGrid.AddHandler(TappedEvent, OnPaneTapped, RoutingStrategies.Bubble, handledEventsToo: true);
        // The key row: each key goes to the focused terminal with any held Ctrl or Alt.
        KeyRowKeys.AddHandler(Button.ClickEvent, OnKeyRowClick);
        // A letter typed on the touch keyboard while Ctrl or Alt is held there is that chord (Ctrl+C).
        AddHandler(TextInputEvent, OnHeldText, RoutingStrategies.Tunnel);
        // A row's ⋮ opens the menu a right click would.
        Tree.AddHandler(Button.ClickEvent, OnRowMenuClick);
        Tree.AddHandler(Button.ClickEvent, OnRowToggleClick);
        PaletteHintButton.Click += (_, _) => OpenPalette();
        PaletteSearchButton.Click += (_, _) => OpenPalette();
        // A narrow view (a phone) has no room for the sidebar beside the panes: it becomes a drawer.
        SizeChanged += (_, e) =>
        {
            SetCompact(e.NewSize.Width < CompactWidth);
            ApplySidebarWidth();
        };
        SidebarGrip.PointerPressed += OnSidebarGripPressed;
        SidebarGrip.PointerMoved += OnSidebarGripMoved;
        SidebarGrip.PointerReleased += OnSidebarGripReleased;
        SidebarGrip.PointerCaptureLost += (_, _) => ViewModel?.SaveSidebarWidth(SidebarPane.Width);
        // A narrow view's drawer, or a wide view's sidebar hidden by its own button.
        MenuButton.Click += (_, _) =>
        {
            if (_compact)
                OpenDrawer();
            else
                SetSidebarHidden(false);
        };
        HideSidebarButton.Click += (_, _) => SetSidebarHidden(true);
        CompanionButton.Click += (_, _) =>
        {
            if (ViewModel?.Companion is { } companion)
                ToggleCompanion(companion);
        };
        CompanionScrim.PointerPressed += (_, e) =>
        {
            e.Handled = true;
            if (ViewModel?.Companion is { IsOpen: true } companion)
                companion.Toggle();
        };
        CompanionLayer.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || ViewModel?.Companion is not { IsOpen: true } companion)
                return;
            e.Handled = true;
            companion.Toggle();
            ViewModel?.RefocusPane();
        };
        DrawerLayer.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || !DrawerLayer.IsVisible)
                return;
            e.Handled = true;
            CloseDrawer();
            ViewModel?.RefocusPane();
        };
        DrawerScrim.PointerPressed += (_, e) =>
        {
            e.Handled = true;
            CloseDrawer();
        };
        // Anything done from the drawer (an agent opened, the palette, a new workspace) closes it; a
        // group's expander is a toggle button and keeps it open.
        DrawerHost.AddHandler(Button.ClickEvent, (_, e) =>
        {
            if (e.Source is not ToggleButton && !(e.Source is Button { Classes: var c } && c.Contains("rowMenu")))
                CloseDrawer();
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        // Agents' ages ("5m") move on while nothing else changes; started once the view is up (UI thread).
        var ages = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        ages.Tick += (_, _) =>
        {
            ViewModel?.Agents.RefreshAges();
            // A usage limit's reset time passes with no new report (docs/design/22 step 4).
            ViewModel?.CheckAlerts();
        };
        AttachedToVisualTree += (_, _) =>
        {
            ages.Start();
            // Android's Back closes what is open, the topmost first, before it leaves the app.
            if (TopLevel.GetTopLevel(this) is { } top)
            {
                top.BackRequested += (_, e) => e.Handled = Back();
                // Android's Back arrives as Escape at whatever has focus (a tree row, say, whose own Esc
                // goes back to the pane): close an open menu, else the drawer, on the way down. A dialog
                // on top takes its own Escape; with nothing open, Escape goes on to the program.
                top.AddHandler(KeyDownEvent, (_, e) =>
                {
                    if (e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None || _overlay.HasDialog)
                        return;
                    if (_openMenu is { IsOpen: true } menu)
                        menu.Close();
                    else if (DrawerLayer.IsVisible)
                    {
                        CloseDrawer();
                        ViewModel?.RefocusPane();
                    }
                    else if (ViewModel is { ShowsPasture: true } vm)
                        vm.ShowsPasture = false; // no program under the Pasture to take it: back to the panes
                    else
                        return;
                    e.Handled = true;
                }, RoutingStrategies.Tunnel);
            }
            if (_shown)
                return;
            _shown = true;
            // Once, after the view (and the window around it) shows: a notice needs somewhere to show.
            Dispatcher.Post(() => ViewModel?.ShowStartupProblems());
            // A single view is the app: there is no other window to be active instead (P8).
            if (TopLevel.GetTopLevel(this) is not Window)
                ViewModel?.WindowActive(true);
        };
        DetachedFromVisualTree += (_, _) => ages.Stop();
        // The agents list may take up to half the sidebar (less its header), never pushing the tree out;
        // either can be folded by its heading, and the one left open takes the room (ApplyFolds).
        Sidebar.SizeChanged += (_, _) => ApplyFolds();
        TreeFold.IsCheckedChanged += (_, _) => FoldChanged();
        AgentsFold.IsCheckedChanged += (_, _) => FoldChanged();
        // App chords are taken on the way down, before the terminal control sees the key. On the
        // window, not this view: with focus nowhere (a screen reader moved it off, or the control that
        // had it went away) keys go to the window alone, and Ctrl+Shift+P did nothing.
        TopLevel? chordsOn = null;
        AttachedToVisualTree += (_, _) =>
        {
            chordsOn = TopLevel.GetTopLevel(this);
            chordsOn?.AddHandler(KeyDownEvent, OnChord, RoutingStrategies.Tunnel);
        };
        DetachedFromVisualTree += (_, _) => chordsOn?.RemoveHandler(KeyDownEvent, OnChord);
        // Where keyboard focus is decides what counts as read (P8).
        AddHandler(GotFocusEvent, (_, e) => ViewModel?.KeyboardFocusIn(SlotOf(e.Source)), RoutingStrategies.Bubble, handledEventsToo: true);
        // Tunnel: the terminal control handles its own pointer events.
        PaneGrid.AddHandler(PointerPressedEvent, OnPanePointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        Tree.ContextRequested += OnTreeContextRequested;
        // A right press would select the row, and selecting opens it: the menu alone must not move panes.
        Tree.AddHandler(PointerPressedEvent, IgnoreRightPress, RoutingStrategies.Tunnel);
        // Terminals are dragged from the sidebar or a pane's title bar onto a pane (M9).
        Tree.AddHandler(PointerPressedEvent, OnTreePointerPressed, RoutingStrategies.Tunnel);
        Tree.KeyDown += OnTreeKeyDown;
        PaneGrid.AddHandler(PointerPressedEvent, OnPaneTitlePressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        // The pane header's agent summary opens every fact the agent's hooks reported; its cue to start
        // fresh opens the same confirmation as the row menu's Start fresh with handoff (design 22 D21).
        PaneGrid.AddHandler(Button.ClickEvent, (_, e) =>
        {
            // The title row is scoped to the pane's sidebar row, so these buttons' DataContext is the row itself.
            if (e.Source is Button { Classes: var c, DataContext: TerminalItemViewModel { Agent: not null } item } && c.Contains("agentSummary"))
            {
                e.Handled = true;
                _ = ShowAgentDetailsAsync(item);
            }
            else if (e.Source is Button { Classes: var f, DataContext: TerminalItemViewModel fresh } && f.Contains("freshCue")
                     && ViewModel is { } vm && StartFresh.Offered(fresh))
            {
                e.Handled = true;
                _ = ConfirmStartFreshAsync(vm, fresh);
            }
        });
        // The status bar's usage warning opens the details of the agent it comes from: every window, with its bar.
        AddHandler(Button.ClickEvent, (_, e) =>
        {
            if (e.Source is Button { Classes: var c, DataContext: UsageWarning warning } && c.Contains("usageWarning"))
            {
                e.Handled = true;
                _ = ShowAgentDetailsAsync(warning.Row);
            }
        });
        // A full split opens a terminal by splitting the focused pane along its longer side on screen.
        PaneGrid.SizeChanged += (_, e) =>
        {
            if (ViewModel is { } vm && e.NewSize is { Width: > 0, Height: > 0 } size)
                vm.PaneAreaAspect = size.Width / size.Height;
        };
        AddHandler(PointerMovedEvent, OnDragPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnDragPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        DragDrop.SetAllowDrop(PaneGrid, true);
        // Handled ones too: the terminal control takes every drag over it (seen on Linux, 2026-12-14), so a
        // pane showing a terminal took no drop and only its title or an empty pane did.
        PaneGrid.AddHandler(DragDrop.DragOverEvent, OnPaneDragOver, handledEventsToo: true);
        PaneGrid.AddHandler(DragDrop.DragLeaveEvent, (_, _) => DropPreview.IsVisible = false, handledEventsToo: true);
        PaneGrid.AddHandler(DragDrop.DropEvent, OnPaneDrop, handledEventsToo: true);
        // A terminal dropped on the sidebar moves: onto a workspace, into it; onto a terminal in none or the
        // empty area, out of its workspace.
        DragDrop.SetAllowDrop(Tree, true);
        // Enter too: moving onto another row leaves the last one (which clears the light) and enters this one.
        Tree.AddHandler(DragDrop.DragEnterEvent, OnSidebarDragOver);
        Tree.AddHandler(DragDrop.DragOverEvent, OnSidebarDragOver);
        // Leaving one row for the next raises a leave too: the next move starts the scrolling again.
        Tree.AddHandler(DragDrop.DragLeaveEvent, (_, _) => { ClearSidebarDrop(); StopDragScroll(); });
        Tree.AddHandler(DragDrop.DropEvent, OnSidebarDrop);
        // A double-click puts a divider back in the middle; taken before the thumb sees the press, so it starts no drag.
        DividerLayer.AddHandler(PointerPressedEvent, OnDividerDoublePressed, RoutingStrategies.Tunnel);
        DividerLayer.AddHandler(Thumb.DragDeltaEvent, OnDividerDragDelta);
        DividerLayer.AddHandler(Thumb.DragCompletedEvent, OnDividerDragCompleted);
        // Computers and workspaces open by default and remember it, and their icons read it from the view model.
        Tree.ContainerPrepared += BindExpanded;
        PaletteBox.KeyDown += OnPaletteKey;
        // One click or tap on an entry runs it, as Enter does (the press has already selected it); a tap
        // on the list's scroll bar or padding does nothing.
        PaletteList.Tapped += async (_, e) =>
        {
            if (e.Source is Visual source && source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not null)
                await RunPaletteAsync();
        };
        DataContextChanged += (_, _) =>
        {
            if (ViewModel is not { } vm)
                return;
            vm.OnePane = _compact;
            _sidebarHidden = vm.SidebarHidden;
            ApplySidebarShown();
            ApplySidebarWidth();
            RestoreFolds(vm);
            // The language menu has its items before it is ever opened (an empty MenuFlyout does not open, so filling
            // it only as it opens left the button doing nothing), and again whenever the language changes.
            FillLanguageMenu();
            // Watched from the start, so the Valley's shepherd opening it shows the panel too.
            if (vm.Companion is { } companion)
                WatchCompanion(companion);
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.Language))
                    FillLanguageMenu();
                else if (e.PropertyName == nameof(MainViewModel.Companion) && vm.Companion is { } added)
                    WatchCompanion(added);
                else if (e.PropertyName == nameof(MainViewModel.ShowsPasture))
                    ShowPastureOrPanes(vm, moveFocus: true);
            };
            ShowPastureOrPanes(vm, moveFocus: false);
            vm.NewTerminalRequested += dialog => _ = Dialogs.ShowAsync(Tr.Main_NewTerminal, close =>
            {
                dialog.Closed += _ => close(null);
                return new NewTerminalView { DataContext = dialog };
            });
            vm.AnswerRequested += answer => _ = ConfirmAnswerAsync(vm, answer);
            // Over the new-terminal dialog: an overlay stacks it, a window opens it over the main one.
            vm.TemplateEditorRequested += async editor =>
            {
                await Dialogs.ShowAsync(editor.Title, close =>
                {
                    editor.Closed += _ => close(null);
                    return new TemplateEditorView { DataContext = editor };
                });
                // Escape or the window's close button: cancelled (nothing once it was saved).
                editor.CancelCommand.Execute(null);
            };
            vm.ConfirmSetup = ConfirmSetupAsync;
            vm.SettingsRequested += dialog => _ = Dialogs.ShowAsync(Tr.Main_Settings, close =>
            {
                dialog.Closed += () => close(null);
                return new SettingsView { DataContext = dialog };
            }, DialogSize.Form);
            vm.CompareRequested += compare => _ = Dialogs.ShowAsync(Tr.Compare_Title, close =>
            {
                var view = new Sessions.CompareView { DataContext = compare };
                view.Closed += () => close(null);
                view.RenameRequested += async row =>
                {
                    if (await Prompt(Tr.Compare_RenameTitle, row.Name) is { } name)
                        compare.Rename(row, name);
                };
                return view;
            }, DialogSize.Large);
            vm.SettingsApplied += settings =>
            {
                App.ApplyTheme(settings.Theme);
                App.ApplyMotion(settings);
                var before = Localization.Localizer.Instance.Current;
                Localization.Localizer.Instance.SetLanguage(settings.Language);
                if (Localization.Localizer.Instance.Current != before)
                    vm.RefreshLanguage();
            };
            // A Task, never async void: a failure building the dialog stays in it rather than ending the app.
            vm.PairRequested += link => _ = PairAsync(vm, link);
            vm.Connection.PairRequested += () => vm.RequestPair();
            vm.Connection.RestartHereRequested += () => _ = ConfirmRestartHereAsync(vm.Connection);
            vm.ConfirmPaste = ConfirmPasteAsync;
            vm.AboutRequested += () => _ = Dialogs.ShowAsync(Tr.Palette_About, close => new AboutView(vm.Updates.Version, () => close(null)), DialogSize.Large);
            vm.ShowTip = ShowTip;
            vm.GetStartedRequested += () => _ = Dialogs.ShowAsync(Tr.GetStarted_Title, close =>
            {
                var card = new GetStartedView { DataContext = vm.GetStarted };
                // An overlay titles the card itself; a window's small title bar does not.
                card.Get<TextBlock>("Heading").IsVisible = !Dialogs.ShowsTitle;
                return WithOk(card, close);
            });
            vm.StatesRequested += () => _ = Dialogs.ShowAsync(Tr.GetStarted_StatesTitle, close => WithOk(new AgentStatesView { MaxWidth = 520 }, close));
            vm.Updates.NotesRequested += (version, notes) => _ = Dialogs.ShowAsync(Fmt(Tr.Updates_NotesTitle, version), close => NotesContent(Fmt(Tr.Updates_NotesTitle, version), notes, close), DialogSize.Form);
            vm.ValleyResearchNavigation += inbox =>
            {
                if (PastureHost.Children.FirstOrDefault() is not Pasture.ValleyStudyView study)
                    return;
                if (inbox)
                    study.Inbox();
                else
                    study.Find();
            };
            vm.RecentNoticesRequested += () => _ = Dialogs.ShowAsync(Tr.Notice_Recent, close => RecentNotices(vm, close));
        };
        // The button goes away with the banner once connected: give the keys back to the pane, or they go nowhere.
        BannerAction.Click += (_, _) => Dispatcher.Post(() => ViewModel?.RefocusPane());
        InstallHc.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is { } top)
                await top.Launcher.LaunchUriAsync(new Uri(Connection.ConnectionViewModel.InstallPage));
        };
        ChooseHc.Click += async (_, _) =>
        {
            if (ViewModel is not { } vm || TopLevel.GetTopLevel(this) is not { } top)
                return;
            var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = Tr.Dlg_WhereIsHc, AllowMultiple = false });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path && vm.Connection.UseHc(path) is { } error)
                await Inform(Tr.Dlg_FileCannotBeUsed, error);
        };
        Banner.SizeChanged += (_, e) => PlaceBannerActions(e.NewSize.Width);
        // ssh's questions wait until the view is on screen: a dialog window needs a shown owner.
        Loaded += (_, _) =>
        {
            if (ViewModel?.Questions is { } questions)
                questions.Presenter = AskSshAsync;
        };
        Unloaded += (_, _) =>
        {
            if (ViewModel?.Questions is { } questions)
                questions.Presenter = null;
        };
    }

    MainViewModel? ViewModel => DataContext as MainViewModel;

    /// <summary>The language button's menu (a flyout gets no field of its own from x:Name).</summary>
    MenuFlyout LanguageMenu => (MenuFlyout)LanguageButton.Flyout!;

    /// <summary>
    /// The bar's language menu, made as it opens: radio items like the theme menu's, each language's flag as its
    /// icon (the system's choice its glyph), named in itself, the chosen one checked.
    /// </summary>
    void FillLanguageMenu()
    {
        if (ViewModel is not { } vm)
            return;
        LanguageMenu.Items.Clear();
        foreach (var entry in vm.LanguageMenu)
        {
            Control icon = entry.FlagCountry is { } country
                ? new Image { Source = FlagConverter.Flag(country), Width = 20, Height = 14, Stretch = Stretch.Uniform }
                : new PathIcon { Data = PeguIcons.Get(MaterialIconKind.MonitorCellphone) };
            // The item says the language; its picture is not read on its own.
            AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
            LanguageMenu.Items.Add(new MenuItem
            {
                Header = entry.Name,
                Icon = icon,
                ToggleType = MenuItemToggleType.Radio,
                GroupName = "Language",
                IsChecked = entry.IsCurrent,
                Command = vm.SetLanguageCommand,
                CommandParameter = entry.Code ?? "",
            });
        }
    }

    /// <summary>
    /// One of ssh's questions (ADR-0016): a computer's new key, answered yes or not at all, or something
    /// typed and hidden. ssh's own words are shown as they are. The dialog closes when ssh goes away.
    /// </summary>
    Task<string?> AskSshAsync(SshQuestion question, CancellationToken gone) =>
        Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var hostKey = question.Kind == SshQuestionKind.HostKey;
            var title = Fmt(hostKey ? Tr.Ssh_HostKeyTitle : Tr.Ssh_AskTitle, question.Connection);
            Action<object?>? closeDialog = null;
            using var _ = gone.Register(() => Avalonia.Threading.Dispatcher.UIThread.Post(() => closeDialog?.Invoke(null)));
            var answer = await Dialogs.ShowAsync(title, close =>
            {
                closeDialog = close;
                if (gone.IsCancellationRequested)
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => close(null));
                return SshQuestionContent(title, question, hostKey, close);
            });
            return answer as string;
        });

    Control SshQuestionContent(string title, SshQuestion question, bool hostKey, Action<object?> close)
    {
        var body = new StackPanel { Margin = DialogPadding, Spacing = 12, MaxWidth = 560 };
        if (!Dialogs.ShowsTitle)
            body.Children.Add(new TextBlock { Text = title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap });
        body.Children.Add(new TextBlock { Text = hostKey ? Tr.Ssh_HostKeyNote : Tr.Ssh_AskNote, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap });
        // ssh's words, never translated: they carry the host, the key type and the fingerprint.
        body.Children.Add(new SelectableTextBlock
        {
            Text = question.Prompt.Trim(),
            FontFamily = TokenOf.TerminalFont,
            FontSize = TokenOf.CaptionFontSize(this),
            TextWrapping = TextWrapping.Wrap,
        });
        var cancel = new Button { Content = Tr.Common_Cancel, IsCancel = true, Classes = { "text" } };
        cancel.Click += (_, _) => close(null);
        Button go;
        if (hostKey)
        {
            // Trusting is never the default: Enter and Esc both cancel.
            cancel.IsDefault = true;
            go = new Button { Content = Tr.Ssh_Trust, Classes = { "filled", "primary" } };
            go.Click += (_, _) => close(SshQuestion.Yes);
            FocusWhenShown(cancel);
        }
        else
        {
            var box = new TextBox { PasswordChar = '•', MinWidth = 300 };
            AutomationProperties.SetName(box, Tr.Ssh_Answer);
            body.Children.Add(box);
            go = new Button { Content = Tr.Ssh_Connect, IsDefault = true, Classes = { "filled", "primary" } };
            go.Click += (_, _) => close(box.Text ?? "");
            FocusWhenShown(box);
        }

        body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, go } });
        return body;
    }

    /// <summary>
    /// Where dialogs open: in this view by default; the desktop window puts them in windows. Callers
    /// fire and forget, so a dialog that fails to open would vanish without a word: the host given here
    /// is wrapped to say so (a notice) and log it.
    /// </summary>
    public IDialogHost Dialogs
    {
        get => _dialogs;
        set => _dialogs = new ReportingDialogHost(new ChordDialogHost(value, StopChord, StopBar), e => ViewModel?.ReportDialogFailure(e));
    }

    /// <summary>
    /// The companion's stop as a button above a dialog (FR-17), shown while a turn runs; none without a companion.
    /// A dialog in a window of its own covers the panel's button, so it carries its own.
    /// </summary>
    Control? StopBar()
    {
        if (ViewModel is not { Companion: { } companion })
            return null;
        var stop = new Button
        {
            Name = "DialogStopButton",
            Classes = { "outlined" },
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 0, 0, 8),
            Command = companion.StopCommand,
            Content = Tr.Companion_Stop,
            [!IsVisibleProperty] = new Avalonia.Data.Binding(nameof(Companion.CompanionViewModel.Busy)) { Source = companion },
        };
        AutomationProperties.SetName(stop, Tr.Companion_Stop);
        return stop;
    }

    /// <summary>The companion's stop chord, wherever focus is (FR-17): a dialog open for a proposal included.</summary>
    bool StopChord(KeyEventArgs e)
    {
        if (ViewModel is not { Companion: { } companion } vm || vm.Chords.Find(e.Key.ToChord(), e.KeyModifiers.ToChord()) != ChordMap.CompanionStop)
            return false;
        companion.Stop();
        return true;
    }

    IDialogHost _dialogs = null!;

    /// <summary>
    /// The Pasture or the panes, never both (docs/design/20, owner 2026-12-01), the same on every head: the
    /// Pasture takes the panes' place under the app bar, made the first time it shows and kept after. A
    /// sheep's terminal opened from it brings the panes back (<c>MainViewModel.Show</c>); so do Back and
    /// Escape. Focus follows: into the Pasture as it shows, back to the focused pane as it goes.
    /// </summary>
    void ShowPastureOrPanes(MainViewModel vm, bool moveFocus)
    {
        if (vm.ShowsPasture && PastureHost.Children.Count == 0)
            PastureHost.Children.Add(new Pasture.ValleyStudyView(vm, vm.Valley));
        PastureHost.IsVisible = vm.ShowsPasture;
        PaneArea.IsVisible = !vm.ShowsPasture;
        if (vm.ShowsPasture)
            (PastureHost.Children.FirstOrDefault() as Pasture.ValleyStudyView)?.ShownAgain();
        if (!moveFocus)
            return;
        Dispatcher.Post(() =>
        {
            if (vm.ShowsPasture)
            {
                (PastureHost.Children.FirstOrDefault() as Pasture.ValleyStudyView)?.FocusEntry();
            }
            else
                vm.RefocusPane();
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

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

    /// <summary>What a dragged terminal carries: its pane value, a line break, then the pane it left (empty when none). The Pasture's sheep carry it too.</summary>
    internal static readonly DataFormat<string> TerminalFormat = DataFormat.CreateStringApplicationFormat("peguwire-terminal");
    const double DragThreshold = 6;

    /// <summary>A left press that may become a drag: what it would carry, and where it started.</summary>
    /// A row of a computer whose core was never reached has nothing to carry (<see cref="MainViewModel.PaneRefOf"/>): it only opens.
    /// A touch press never drags: moving the finger scrolls the list, and only a tap opens the row; a
    /// finger held still is a long press (the row's menu), never a tap, whichever comes first.
    sealed record PendingDrag(PointerPressedEventArgs Press, Point Start, string? Address, int? FromPane, TerminalItemViewModel? Row, bool IsTouch = false,
        long PressedAt = 0);

    /// <summary>A finger held at least this long (ms) is a long press, not a tap.</summary>
    const int LongPressMs = 450;

    PendingDrag? _pending;

    /// <summary>A finger's long press opened a row's menu: its release is swallowed.</summary>
    bool _heldTouch;

    /// <summary>
    /// A left press on a terminal row is held back from the tree: selecting opens the terminal, which
    /// a drag must not do first. Let go without moving, and it opens as a click always did.
    /// </summary>
    void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Tree).Properties.IsLeftButtonPressed
            || (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Button>().Any() == true
            || (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<TerminalItemViewModel>().FirstOrDefault() is not { } row)
            return;
        _pending = new PendingDrag(e, e.GetPosition(this), ViewModel?.PaneRefOf(row), null, row, e.Pointer.Type == PointerType.Touch, Environment.TickCount64);
        e.Handled = true;
    }

    void OnPaneTitlePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(PaneGrid).Properties.IsLeftButtonPressed || e.Pointer.Type == PointerType.Touch || e.Source is not Visual source)
            return;
        // A tab may become a drag to another pane (ADR-0020); let go without moving, its button clicks as
        // always (the press is not taken from it). Its × is a button of its own and never drags.
        if (source.GetSelfAndVisualAncestors().OfType<Button>().FirstOrDefault() is { DataContext: PaneTabViewModel paneTab } pressed
            && pressed.Command == ViewModel?.ShowTabCommand)
        {
            _pending = new PendingDrag(e, e.GetPosition(this), paneTab.Ref, paneTab.Slot.Index, null);
            return;
        }
        if (source.GetSelfAndVisualAncestors().OfType<Button>().Any()
            || !source.GetSelfAndVisualAncestors().OfType<Control>().Any(c => c.Classes.Contains("paneTitle"))
            || SlotOf(source) is not { Ref: { } address } slot)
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
        // A finger that moves is scrolling: no drag, and no open when it lifts.
        if (pending.IsTouch)
        {
            _pending = null;
            return;
        }

        if (pending.Address is null)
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
            ClearSidebarDrop();
            StopDragScroll();
        }
    }

    /// <summary>
    /// The row under a drag over the sidebar (null where there is no row), and where dropping there would
    /// put the terminal (<see cref="MainViewModel.SidebarDropTarget"/>: a workspace id, "" for none, null
    /// for nowhere).
    /// </summary>
    (TreeViewItem? Row, string? Target) SidebarDrop(DragEventArgs e)
    {
        // Hit-tested where the pointer is, not the event's source: the list may have scrolled under a still
        // pointer since the last move (ScrollWhileDragging), and the source is the row that was there then.
        var row = (Tree.InputHitTest(e.GetPosition(Tree)) as Visual)?.GetSelfAndVisualAncestors().OfType<TreeViewItem>().FirstOrDefault();
        var target = ViewModel is { } vm && Dragged(e) is { } dragged ? vm.SidebarDropTarget(dragged.Address, row?.DataContext) : null;
        return (row, target);
    }

    void ClearSidebarDrop() => DropHighlight.IsVisible = false;

    /// <summary>
    /// Outlines the whole place a drop would go, never one row: the order inside it is the list's own
    /// (pinned, live, then by number), wherever the terminal is let go. A workspace: its row and every
    /// terminal under it. No workspace: from the first terminal in none to the last, and on to the list's
    /// end when they are last (the empty area below is that place too). Placed again on every move, so it
    /// follows a scroll.
    /// </summary>
    void LightSidebarDrop(string pane, string target)
    {
        if (ViewModel is not { } vm || DropHighlight.Parent is not Visual area)
        {
            ClearSidebarDrop();
            return;
        }

        var rows = Tree.GetVisualDescendants().OfType<TreeViewItem>().Where(r => r.IsEffectivelyVisible).ToList();
        double Top(Visual v) => v.TranslatePoint(default, area)?.Y ?? 0;
        double top, bottom;
        if (target.Length > 0)
        {
            if (rows.FirstOrDefault(r => r.DataContext is WorkspaceGroupViewModel g && g.WorkspaceId == target
                                         && vm.SidebarDropTarget(pane, g) == target) is not { } group)
            {
                ClearSidebarDrop();
                return;
            }
            (top, bottom) = (Top(group), Top(group) + group.Bounds.Height);
        }
        else
        {
            var loose = rows.Where(r => r.DataContext is TerminalItemViewModel && vm.SidebarDropTarget(pane, r.DataContext) == "").ToList();
            var last = rows.Count > 0 ? Top(rows[^1]) + rows[^1].Bounds.Height : 0;
            top = loose.Count > 0 ? Top(loose[0]) : last;
            bottom = loose.Count > 0 && loose[^1] != rows[^1] && !rows[^1].GetVisualAncestors().Contains(loose[^1])
                ? Top(loose[^1]) + loose[^1].Bounds.Height
                : area.Bounds.Height;
        }

        (top, bottom) = (Math.Max(0, top), Math.Min(area.Bounds.Height, bottom));
        if (bottom - top < 4)
        {
            ClearSidebarDrop();
            return;
        }
        DropHighlight.Margin = new Thickness(0, top, 0, 0);
        DropHighlight.Height = bottom - top;
        DropHighlight.IsVisible = true;
    }

    void OnSidebarDragOver(object? sender, DragEventArgs e)
    {
        var (_, target) = SidebarDrop(e);
        e.DragEffects = target is null ? DragDropEffects.None : DragDropEffects.Move;
        if (target is not null && Dragged(e) is { } dragged)
            LightSidebarDrop(dragged.Address, target);
        else
            ClearSidebarDrop();
        if (Dragged(e) is { } carried && TreeScroller() is { } viewer)
            ScrollWhileDragging(carried.Address, e.GetPosition(viewer));
        e.Handled = true;
    }

    // ---- Scrolling the sidebar while a terminal is dragged over it ----------------------------------

    /// <summary>How near the list's top or bottom edge (px) a drag scrolls it, and how fast at the very edge (px per second).</summary>
    const double DragScrollEdge = 40, DragScrollMaxSpeed = 900;

    double _dragScrollStep;
    bool _dragScrolling;
    Point _dragAt;
    string? _dragPane;

    ScrollViewer? TreeScroller() => Tree.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

    /// <summary>
    /// A drag held near the list's top or bottom edge scrolls it, faster the nearer the edge, so a small
    /// screen can still reach a workspace out of sight. A timer keeps it going while the pointer rests
    /// there (a drag reports only moves), and the outline follows whatever comes under the pointer.
    /// </summary>
    async void ScrollWhileDragging(string pane, Point inViewer)
    {
        (_dragPane, _dragAt) = (pane, inViewer);
        var height = TreeScroller()?.Bounds.Height ?? 0;
        // A speed (px per second, signed), deeper into the edge band faster.
        _dragScrollStep = inViewer.Y < DragScrollEdge ? -DragScrollMaxSpeed * (DragScrollEdge - Math.Max(0, inViewer.Y)) / DragScrollEdge
            : inViewer.Y > height - DragScrollEdge ? DragScrollMaxSpeed * (Math.Min(height, inViewer.Y) - (height - DragScrollEdge)) / DragScrollEdge
            : 0;
        if (_dragScrollStep == 0 || _dragScrolling)
            return;
        _dragScrolling = true;
        try
        {
            // Steps as often as the system's timer allows while the pointer stays at the edge, each as far as
            // the time since the last one at that speed (the steps' own work included, so a busy machine
            // scrolls as fast as an idle one, in bigger steps); a move away or the drop ends it.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (_dragScrollStep != 0 && this.IsAttachedToVisualTree())
            {
                await Task.Delay(16);
                var seconds = clock.Elapsed.TotalSeconds;
                clock.Restart();
                DragScrollStep(_dragScrollStep * seconds);
            }
        }
        finally
        {
            _dragScrolling = false;
        }
    }

    void StopDragScroll() => _dragScrollStep = 0;

    void DragScrollStep(double by)
    {
        if (TreeScroller() is not { } viewer || _dragPane is not { } pane || ViewModel is not { } vm)
        {
            StopDragScroll();
            return;
        }
        var y = Math.Clamp(viewer.Offset.Y + by, 0, Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height));
        if (Math.Abs(y - viewer.Offset.Y) >= 0.5)
        {
            viewer.Offset = viewer.Offset.WithY(y);
            viewer.UpdateLayout();
        }
        // The rows moved under a pointer that did not: what it is over now decides the outline. Asked on
        // every tick, at the end of the list too: the hit test reads the drawn scene, which can be a step
        // behind the layout, so the step that reached the end may have seen the rows before it.
        var row = (viewer.InputHitTest(_dragAt) as Visual)?.GetSelfAndVisualAncestors().OfType<TreeViewItem>().FirstOrDefault();
        if (vm.SidebarDropTarget(pane, row?.DataContext) is { } target)
            LightSidebarDrop(pane, target);
        else
            ClearSidebarDrop();
    }

    async void OnSidebarDrop(object? sender, DragEventArgs e)
    {
        StopDragScroll();
        var (row, target) = SidebarDrop(e);
        ClearSidebarDrop();
        if (target is null || ViewModel is not { } vm || Dragged(e) is not { } dragged || vm.ItemOf(dragged.Address) is not { } item)
            return;
        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
        await vm.DropOnSidebarAsync(dragged.Address, row?.DataContext);
        await RevealMovedAsync(item, target);
    }

    /// <summary>How long a moved terminal stays marked in the sidebar (ms).</summary>
    const int MovedMarkMs = 1500;

    /// <summary>
    /// Shows where a dropped terminal went: once the core has its new workspace (the tree regroups on the
    /// next list), its group opens, its row scrolls into view and is marked for a moment. It is not
    /// selected: selecting a row opens it in a pane, which a move must not do.
    /// </summary>
    async Task RevealMovedAsync(TerminalItemViewModel item, string target)
    {
        for (var waited = 0; waited < 3000 && (item.Terminal.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel) ?? "") != target; waited += 100)
            await Task.Delay(100);
        if ((item.Terminal.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel) ?? "") != target || !this.IsAttachedToVisualTree())
            return;
        if (target.Length > 0
            && Tree.GetVisualDescendants().OfType<TreeViewItem>().Select(r => r.DataContext).OfType<WorkspaceGroupViewModel>()
                .FirstOrDefault(g => g.WorkspaceId == target && g.Terminals.Contains(item)) is { IsExpanded: false } group)
            group.IsExpanded = true;
        await Dispatcher.InvokeAsync(() => { }, Avalonia.Threading.DispatcherPriority.Background); // laid out first
        if (Tree.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault(r => r.DataContext == item) is not { } row)
            return;
        row.BringIntoView();
        row.Classes.Add("justMoved");
        await Task.Delay(MovedMarkMs);
        row.Classes.Remove("justMoved");
    }

    void OnDragPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        // A finger held still was a long press (its menu): nothing opens, and the tree must not select (and so
        // open) the row on this release either.
        if (_heldTouch || _pending is { IsTouch: true, Row: not null } held && Environment.TickCount64 - held.PressedAt >= LongPressMs)
        {
            _heldTouch = false;
            _pending = null;
            e.Handled = true;
            return;
        }
        // Pressed and let go on a row without dragging: the click the tree did not get.
        if (_pending is { Row: { } row } && ViewModel is { } vm)
        {
            vm.SelectedNode = row;
            CloseDrawer();
        }
        _pending = null;
    }

    /// <summary>The card's margin and its header's height: the band at a pane's top where a drop makes a tab.</summary>
    const double HeaderBand = 4 + 30 + 1;

    /// <summary>
    /// The pane under the pointer, its pixel rectangle, and where in it the drop would land: on its header,
    /// a tab of it (ADR-0020); else an edge (a new pane) or the middle (it takes the pane).
    /// </summary>
    (PaneSlotViewModel Slot, Rect Rect, SplitSide? Side, bool AsTab)? DropTarget(DragEventArgs e)
    {
        if (ViewModel is not { } vm || PaneGrid.ItemsPanelRoot is not UnitPanel panel)
            return null;
        var p = e.GetPosition(panel);
        foreach (var slot in vm.Slots.Where(s => s.IsShown))
        {
            var rect = panel.PixelRect(slot.ShownRect, panel.Bounds.Size);
            if (rect.Width <= 0 || rect.Height <= 0 || !rect.Contains(p))
                continue;
            if (slot.ShowsHeader && !slot.IsEmpty && p.Y - rect.Y < HeaderBand)
                return (slot, rect, null, true);
            return (slot, rect, SplitGeometry.DropSide((p.X - rect.X) / rect.Width, (p.Y - rect.Y) / rect.Height), false);
        }

        return null;
    }

    static (string Address, int? From)? Dragged(DragEventArgs e) =>
        e.DataTransfer.TryGetValue(TerminalFormat) is { } text && text.Split('\n') is [var address, var from]
            ? (address, int.TryParse(from, out var i) ? i : null)
            : null;

    void OnPaneDragOver(object? sender, DragEventArgs e)
    {
        // Not a terminal (a file over the terminal control, say): what the control said stands.
        if (Dragged(e) is null && e.Handled)
        {
            DropPreview.IsVisible = false;
            return;
        }
        if (Dragged(e) is null || DropTarget(e) is not { } target || PaneGrid.ItemsPanelRoot is not { } panel)
        {
            e.DragEffects = DragDropEffects.None;
            DropPreview.IsVisible = false;
            return;
        }

        e.DragEffects = DragDropEffects.Move;
        e.Handled = true;
        var r = target.Rect;
        var preview = target.AsTab ? r.WithHeight(HeaderBand) : target.Side switch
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
        e.Handled = true;
        await vm.DropAsync(dragged.Address, target.Slot.Index, target.Side, dragged.From, target.AsTab);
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

    // The panes follow the divider while it is dragged (MainViewModel.PreviewRatio); the place is stored
    // once, when it is let go.
    void OnDividerDragDelta(object? sender, VectorEventArgs e)
    {
        if ((e.Source as Control)?.DataContext is DividerViewModel divider && ViewModel is { } vm && DividerRatio(divider, e.Vector) is { } ratio)
            vm.PreviewRatio(divider.Divider.Path, ratio);
    }

    async void OnDividerDoublePressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.ClickCount != 2 || !e.GetCurrentPoint(DividerLayer).Properties.IsLeftButtonPressed
            || (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<Thumb>().FirstOrDefault()?.DataContext is not DividerViewModel divider
            || ViewModel is not { } vm)
            return;
        e.Handled = true;
        await vm.SetRatioAsync(divider.Divider.Path, SplitNode.DefaultRatio);
    }

    async void OnDividerDragCompleted(object? sender, VectorEventArgs e)
    {
        if ((e.Source as Control)?.DataContext is not DividerViewModel divider || ViewModel is not { } vm)
            return;
        if (Math.Abs(e.Vector.X) < 1 && Math.Abs(e.Vector.Y) < 1)
            vm.CancelRatioPreview();   // a click, not a drag: nothing moved, nothing to store
        else if (DividerRatio(divider, e.Vector) is { } ratio)
            await vm.SetRatioAsync(divider.Divider.Path, ratio);
        else
            vm.CancelRatioPreview();   // nowhere to measure: back where it was
    }

    // ---- The sidebar's width: its right edge is a grip (wide views only; the drawer keeps its own) ----

    double _gripFrom, _gripWidth;

    void OnSidebarGripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(SidebarGrip).Properties.IsLeftButtonPressed)
            return;
        if (e.ClickCount == 2)
        {
            // A double-click puts it back at the default width.
            SidebarPane.Width = SidebarWidthFor(SidebarWidths.Default);
            ViewModel?.SaveSidebarWidth(SidebarWidths.Default);
            e.Handled = true;
            return;
        }
        // Measured against the root, which does not move, so the width never drifts from the pointer.
        (_gripFrom, _gripWidth) = (e.GetPosition(Root).X, SidebarPane.Bounds.Width);
        e.Pointer.Capture(SidebarGrip);
        e.Handled = true;
    }

    void OnSidebarGripMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer.Captured != SidebarGrip)
            return;
        SidebarPane.Width = SidebarWidthFor(_gripWidth + e.GetPosition(Root).X - _gripFrom);
    }

    void OnSidebarGripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer.Captured != SidebarGrip)
            return;
        e.Pointer.Capture(null);
        ViewModel?.SaveSidebarWidth(SidebarPane.Width);
    }

    /// <summary>Within <see cref="SidebarWidths"/>, and never so wide the panes have less than they keep.</summary>
    double SidebarWidthFor(double wanted)
    {
        // Before the first layout the view has no width yet: only the fixed bounds apply.
        var room = Bounds.Width > 0 ? Bounds.Width - SidebarWidths.PanesKeep : SidebarWidths.Max;
        return Math.Clamp(wanted, SidebarWidths.Min, Math.Max(SidebarWidths.Min, Math.Min(SidebarWidths.Max, room)));
    }

    /// <summary>Keyboard focus to the sidebar, on the selected row (else the first); Esc there returns to the pane.</summary>
    void FocusSidebar()
    {
        var row = Tree.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault(i => i.IsSelected)
            ?? Tree.GetVisualDescendants().OfType<TreeViewItem>().FirstOrDefault();
        // A finger opened it: focus moves (keys go there, not to the pane behind) without a keyboard's ring.
        var how = _touch ? NavigationMethod.Unspecified : NavigationMethod.Tab;
        if (row is null || !row.Focus(how))
            Tree.Focus(how);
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
        Action? chord = vm.Chords.Find(e.Key.ToChord(), e.KeyModifiers.ToChord()) switch
        {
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
            ChordMap.NextPaneTab => () => _ = vm.ShowNextTabAsync(1),
            ChordMap.PreviousPaneTab => () => _ = vm.ShowNextTabAsync(-1),
            ChordMap.FocusSidebar => FocusSidebar,
            ChordMap.Pasture => () => vm.SwitchPastureCommand.Execute(null),
            ChordMap.Companion when vm.Companion is { } companion => () => ToggleCompanion(companion),
            ChordMap.CompanionStop when vm.Companion is { } companion => companion.Stop,
            ChordMap.CompanionTalk when vm.Companion is { } companion => () => _ = companion.TalkAsync(),
            _ => TabNumber(e) is { } n && n <= vm.FocusedTabCount && vm.FocusedTabCount > 1 ? () => _ = vm.ShowTabNumberAsync(n) : null,
        };
        if (chord is null)
            return;
        e.Handled = true; // never reaches the program
        chord();
    }

    /// <summary>
    /// Alt+1–9 (owner, ADR-0020): the focused pane's n-th tab. Taken only while that pane has n tabs, so a
    /// program that reads Alt+digit (readline, irssi) still gets it everywhere else.
    /// </summary>
    static int? TabNumber(KeyEventArgs e) =>
        e.KeyModifiers == KeyModifiers.Alt && e.Key is >= Key.D1 and <= Key.D9 ? e.Key - Key.D0 : null;

    /// <summary>A paste the program could run line by line, or a large one, is confirmed first; Cancel is the default.</summary>
    Task<bool> ConfirmPasteAsync(string address, int lines, int characters) =>
        Confirm(lines > 1 ? Fmt(Tr.Paste_Lines, lines, address) : Fmt(Tr.Paste_Chars, characters, address),
            lines > 1
                ? Tr.Paste_NotBracketed
                : Tr.Paste_Large,
            Tr.Palette_Paste, destructive: false);

    /// <summary>The recent notices, newest first: the time, then the words (errors in the error colour).</summary>
    static Control RecentNotices(MainViewModel vm, Action<object?> close)
    {
        var list = new StackPanel { Spacing = 12 };
        foreach (var notice in vm.RecentNotices)
        {
            var text = new SelectableTextBlock { Text = notice.Text, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap };
            if (notice.IsError)
                text.Bind(TextBlock.ForegroundProperty, text.GetResourceObservable("FiliErrorTextBrush"));
            list.Children.Add(new StackPanel
            {
                Spacing = 2,
                Children = { new TextBlock { Text = notice.Time, Classes = { "caption" } }, text },
            });
        }
        var ok = new Button { Content = Tr.Common_Close, Classes = { "filled", "primary" }, HorizontalAlignment = HorizontalAlignment.Right, IsDefault = true };
        ok.Click += (_, _) => close(null);
        var body = new DockPanel { Margin = new Thickness(24, 8, 24, 16), MinWidth = 320, MaxWidth = 560 };
        DockPanel.SetDock(ok, Dock.Bottom);
        body.Children.Add(ok);
        body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 420, Margin = new Thickness(0, 0, 0, 16) });
        return body;
    }

    /// <summary>
    /// Android's Back: closes a row's or tab's menu, else the dialog on top, else the palette, else the
    /// drawer; false when nothing was open (the app may then go to the background).
    /// </summary>
    bool Back()
    {
        if (_openMenu is { IsOpen: true } menu)
            menu.Close();
        else if (_overlay.CancelTop())
        {
        }
        else if (ViewModel is { Palette.IsOpen: true } vm)
        {
            vm.Palette.Close();
            vm.FocusPane(FocusedIndex(vm));
        }
        else if (DrawerLayer.IsVisible)
            CloseDrawer();
        else if (ViewModel is { ShowsPasture: true } shown)
            shown.ShowsPasture = false;
        else
            return false;
        return true;
    }

    readonly OverlayDialogHost _overlay;

    /// <summary>The row's or tab's menu last opened, for Back.</summary>
    ContextMenu? _openMenu;

    void OpenMenu(ContextMenu menu, Control? target)
    {
        _openMenu = menu;
        menu.Open(target);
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

    /// <summary>A right click, a long press or the menu key on a row: its menu.</summary>
    void OnTreeContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        // A long press that became a menu is not a tap: the row must not open as well when the finger lifts.
        _heldTouch = _pending is { IsTouch: true };
        _pending = null;
        if ((e.Source as Control)?.DataContext is not { } node || NodeMenu(node) is not { } menu)
            return;
        OpenMenu(menu, e.Source as Control);
        e.Handled = true;
    }

    /// <summary>
    /// Ties a computer's or a workspace's row open state to its view model, two ways, at every level: with
    /// several computers a workspace is a computer's child, prepared by that row and not by the tree, so a
    /// handler on the tree alone left it unbound (its icon never showed it closed, nor was that kept).
    /// </summary>
    void BindExpanded(object? sender, ContainerPreparedEventArgs e)
    {
        if (e.Container is not TreeViewItem item)
            return;
        if (item.DataContext is WorkspaceGroupViewModel or Connection.ComputerNodeViewModel)
            item.Bind(TreeViewItem.IsExpandedProperty, new Binding(nameof(WorkspaceGroupViewModel.IsExpanded)) { Mode = BindingMode.TwoWay });
        else
            item.ClearValue(TreeViewItem.IsExpandedProperty); // a container reused for a terminal row keeps no binding to a property it lacks
        // Its own children (a computer's workspaces): once per container, however often it is prepared.
        item.ContainerPrepared -= BindExpanded;
        item.ContainerPrepared += BindExpanded;
    }

    /// <summary>
    /// A computer's or a workspace's icon: opens or closes its own row (the tree shows no expand arrow). The row's
    /// IsExpanded is bound to its view model's, so the choice is kept as the arrow's was.
    /// </summary>
    void OnRowToggleClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { Classes: var c } button || !c.Contains("rowToggle")
            || button.FindAncestorOfType<TreeViewItem>() is not { } row)
            return;
        e.Handled = true;
        row.IsExpanded = !row.IsExpanded;
    }

    /// <summary>A row's ⋮: the same menu as a right click, under the button.</summary>
    void OnRowMenuClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { Classes: var c } button || !c.Contains("rowMenu") || button.DataContext is not { } node)
            return;
        e.Handled = true;
        if (NodeMenu(node) is { } menu)
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.BottomEdgeAlignedRight;
            OpenMenu(menu, button);
        }
    }

    /// <summary>A key of the touch key row, to the focused terminal; Ctrl and Alt there are toggles.</summary>
    void OnKeyRowClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } vm || e.Source is not Button { Tag: string tag })
            return;
        e.Handled = true;
        switch (tag)
        {
            case "ShiftTab":
                vm.PressKey(ChordKey.Tab, ChordModifiers.Shift);
                break;
            case var name when Enum.TryParse<ChordKey>(name, out var key):
                vm.PressKey(key);
                break;
        }
    }

    /// <summary>Text from the touch keyboard while Ctrl or Alt is held: that chord instead (Ctrl+C), once.</summary>
    void OnHeldText(object? sender, TextInputEventArgs e)
    {
        if (ViewModel is not { } vm || !vm.Keys.IsHeld || TouchKeys.KeyFor(e.Text) is not { } chord)
            return;
        e.Handled = true;
        vm.PressKey(chord.Key, symbol: chord.Symbol);
    }

    /// <summary>
    /// Context menus are built when asked, from the current workspaces. View actions first; below a
    /// separator, the two that end a program or drop its record, each behind a confirmation (P13).
    /// Null for a row with nothing to offer (a computer).
    /// </summary>
    ContextMenu? NodeMenu(object node)
    {
        if (ViewModel is not { } vm)
            return null;
        var items = new List<Control>();
        switch (node)
        {
            case TerminalItemViewModel terminal:
            {
                // ADR-0020: beside the shown terminal of the focused pane, as a tab.
                items.Add(Item(Tr.Menu_OpenAsTab, () => vm.OpenAsTabCommand.ExecuteAsync(terminal), enabled: !vm.IsLayoutReadOnly, icon: MaterialIconKind.TabPlus));
                items.Add(Item(Tr.Palette_MarkRead, () => vm.MarkReadAsync(terminal), enabled: terminal.IsUnread, icon: MaterialIconKind.CheckAll));
                items.Add(Item(terminal.IsPinned ? Tr.Menu_Unpin : Tr.Menu_Pin, () => vm.TogglePinAsync(terminal),
                    icon: terminal.IsPinned ? MaterialIconKind.PinOffOutline : MaterialIconKind.PinOutline));
                items.Add(Item(Tr.Menu_Rename, async () =>
                {
                    if (await Prompt(Tr.Menu_RenameTerminal, terminal.Title, Tr.Menu_RenameTerminalHint) is { } name)
                        await vm.RenameTerminalAsync(terminal, name);
                }, enabled: !vm.IsLayoutReadOnly, icon: MaterialIconKind.PencilOutline));
                // Its own colours and font size, over its workspace's and Settings'; the one in use is checked.
                var look = vm.LookOf(terminal);
                var editable = !terminal.Owner?.Store.IsReadOnly ?? !vm.IsLayoutReadOnly;
                var ownColours = new MenuItem { Header = Tr.Menu_TerminalColours, Icon = Icon(MaterialIconKind.PaletteOutline), IsEnabled = editable };
                ownColours.ItemsSource = new[] { Item(Tr.Menu_AsItsWorkspace, () => vm.SetTerminalSchemeAsync(terminal, null), icon: look?.Scheme is null ? MaterialIconKind.Check : null) }
                    .Concat(TerminalPane.TerminalSchemes.All.Select(s => Item(s, () => vm.SetTerminalSchemeAsync(terminal, s), icon: s == look?.Scheme ? MaterialIconKind.Check : null)))
                    .ToList();
                items.Add(ownColours);
                var ownSize = new MenuItem { Header = Tr.Settings_FontSize, Icon = Icon(MaterialIconKind.FormatSize), IsEnabled = editable };
                ownSize.ItemsSource = new[] { Item(Tr.Menu_AsInSettings, () => vm.SetTerminalFontSizeAsync(terminal, null), icon: look?.FontSize is null ? MaterialIconKind.Check : null) }
                    .Concat(MainViewModel.FontSizes.Select(s => Item(s.ToString(System.Globalization.CultureInfo.CurrentCulture), () => vm.SetTerminalFontSizeAsync(terminal, s),
                        icon: s == look?.FontSize ? MaterialIconKind.Check : null)))
                    .ToList();
                items.Add(ownSize);
                items.Add(Item(terminal.IsKept ? Tr.Menu_StopKeeping : Tr.Menu_Keep, () => vm.ToggleKeepAsync(terminal), enabled: !terminal.IsEnded,
                    icon: terminal.IsKept ? MaterialIconKind.ShieldOffOutline : MaterialIconKind.ShieldOutline));
                var current = terminal.Terminal.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel);
                var move = new MenuItem { Header = Tr.Menu_MoveTo, Icon = Icon(MaterialIconKind.FolderMoveOutline) };
                foreach (var (id, name) in vm.WorkspaceChoices(terminal))
                    move.Items.Add(Item(name, () => vm.MoveToWorkspaceAsync(terminal, id), enabled: id != current));
                items.Add(move);
                // Out of its workspace: it goes back to the sidebar's top level, beside the workspaces.
                if (!string.IsNullOrEmpty(current))
                    items.Add(Item(Tr.Menu_RemoveFromWorkspace, () => vm.MoveToWorkspaceAsync(terminal, null), icon: MaterialIconKind.FolderRemoveOutline));
                // Only for an agent whose hooks report (docs/design/22 §J): nothing to show otherwise.
                if (terminal.HasAgent)
                    items.Add(Item(Tr.Agent_Details, () => ShowAgentDetailsAsync(terminal), icon: MaterialIconKind.ChartBoxOutline));
                items.Add(Item(Tr.Menu_CopyAddress, () => vm.UseClipboardAsync(() => TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(terminal.Address) ?? Task.CompletedTask), icon: MaterialIconKind.ContentCopy));
                items.Add(new Separator());
                // Ended (a reboot, say): a new terminal with its command and folder takes its place.
            {
                // An agent whose session was never recorded: off, and its tooltip says why (design 32 §6).
                var why = terminal.IsEnded ? vm.NotResumable(terminal) : null;
                var again = Item(Tr.Menu_StartAgain, () => vm.StartAgainAsync(terminal), enabled: terminal.IsEnded && why is null, icon: MaterialIconKind.Restart);
                if (why is not null)
                {
                    ToolTip.SetTip(again, why);
                    ToolTip.SetShowOnDisabled(again, true);
                    AutomationProperties.SetHelpText(again, why);
                }
                items.Add(again);
            }
                // A reporting agent between turns: it writes a handoff and starts fresh beside itself (docs/design/22 D19).
                if (StartFresh.Offered(terminal))
                    items.Add(Item(Tr.Handoff_Menu, () => ConfirmStartFreshAsync(vm, terminal), icon: MaterialIconKind.Autorenew));
                items.Add(Item(Tr.Menu_End, () => ConfirmEndAsync(vm, terminal), enabled: !terminal.IsEnded, icon: MaterialIconKind.StopCircleOutline));
                items.Add(Item(Tr.Menu_RemoveFromList, () => ConfirmRemoveAsync(vm, terminal), enabled: terminal.IsEnded, icon: MaterialIconKind.DeleteOutline));
                break;
            }
            case WorkspaceGroupViewModel { WorkspaceId: { } id } group when !vm.IsLayoutReadOnly:
                items.Add(Item(Tr.Menu_Rename, async () =>
                {
                    if (await Prompt(Tr.Menu_RenameWorkspace, group.Name) is { } name)
                        await vm.RenameWorkspaceAsync(id, name);
                }, icon: MaterialIconKind.PencilOutline));
                var colours = new MenuItem { Header = Tr.Menu_TerminalColours, Icon = Icon(MaterialIconKind.PaletteOutline) };
                var scheme = vm.SchemeOf(id);
                // The current scheme carries a check, in the icon column.
                colours.ItemsSource = TerminalPane.TerminalSchemes.All
                    .Select(s => Item(s, () => vm.SetSchemeAsync(id, s), icon: s == scheme ? MaterialIconKind.Check : null))
                    .ToList();
                items.Add(colours);
                items.Add(Item(Tr.Menu_StartAllAgain, () => vm.StartAllAgainAsync(group), enabled: group.Terminals.Any(t => t.IsEnded), icon: MaterialIconKind.Restart));
                items.Add(Item(Tr.Menu_RemoveWorkspace, () => vm.RemoveWorkspaceAsync(id), icon: MaterialIconKind.DeleteOutline));
                break;
            default:
                return null;
        }

        return new ContextMenu { ItemsSource = items };
    }

    async Task ConfirmEndAsync(MainViewModel vm, TerminalItemViewModel terminal)
    {
        var program = terminal.Terminal.Foreground?.Name is { Length: > 0 } fg ? fg : terminal.Detail;
        var where = terminal.Terminal.Cwd is { Length: > 0 } cwd ? Fmt(Tr.End_Where, cwd) : "";
        var title = Fmt(Tr.End_Title, terminal.Address, terminal.Title);
        // Cancel is the default; End, or End and remove (its record goes too, once the core has it finished).
        var answer = await Dialogs.ShowAsync(title, close =>
        {
            var cancel = new Button { Content = Tr.Common_Cancel, IsCancel = true, IsDefault = true, Classes = { "text" } };
            var andRemove = new Button { Content = Tr.End_ActionAndRemove, Classes = { "outlined", "error" } };
            var end = new Button { Content = Tr.End_Action, Classes = { "filled", "error" } };
            cancel.Click += (_, _) => close(null);
            andRemove.Click += (_, _) => close(true);
            end.Click += (_, _) => close(false);
            FocusWhenShown(cancel);
            return Message(title, Fmt(Tr.End_Body, program, where), cancel, andRemove, end);
        });
        if (answer is bool remove)
            await vm.EndConfirmedAsync(terminal, remove);
    }

    /// <summary>
    /// This computer's core runs elevated and turns the window away: restarting it here ends its programs,
    /// so only after a yes (ADR-0009, ADR-0022); Windows then asks too.
    /// </summary>
    async Task ConfirmRestartHereAsync(Connection.ConnectionViewModel connection)
    {
        if (!await Confirm(Tr.Restart_Title, Tr.Restart_Body, Tr.Restart_Action))
            return;
        if (await connection.RestartHereAsync() is { } failed)
            await Inform(Tr.Restart_Title, failed);
    }

    /// <summary>
    /// A companion's suggested answer (design 29, FR-6 as changed in phase 3): the text word for word, for the
    /// person to answer in the terminal themselves, already on screen behind the dialog. Cancel is the
    /// default; the button checks the terminal again and gives it keyboard focus. Nothing is typed.
    /// </summary>
    async Task ConfirmAnswerAsync(MainViewModel vm, AnswerConfirmation answer)
    {
        IDisposable? listening = null;
        bool confirmed;
        try
        {
            // Withdrawn while shown (the stop, its time out): the dialog closes as Cancel would.
            confirmed = await Confirm(answer.Title, answer.Message, Tr.Companion_AnswerGo, destructive: false,
                literals: [(answer.Lead, answer.Text)], closer: cancel => listening = answer.WhenWithdrawn?.Invoke(cancel));
        }
        finally
        {
            listening?.Dispose();
        }
        if (!confirmed)
        {
            answer.Withdraw();
            return;
        }
        if (await answer.GoAsync() is { } refused)
            vm.ShowError(refused);
    }

    async Task ConfirmRemoveAsync(MainViewModel vm, TerminalItemViewModel terminal)
    {
        if (await Confirm(Fmt(Tr.Remove_Title, terminal.Address, terminal.Title), Tr.Remove_Body, Tr.Common_Remove))
            await vm.RemoveConfirmedAsync(terminal);
    }

    static MenuItem Item(string header, Func<Task> action, bool enabled = true, MaterialIconKind? icon = null)
    {
        var item = new MenuItem { Header = header, IsEnabled = enabled, Icon = icon is { } kind ? Icon(kind) : null };
        item.Click += async (_, _) => await action();
        return item;
    }

    /// <summary>A menu item's glyph; its header still says what it does.</summary>
    static PathIcon Icon(MaterialIconKind kind) => new() { Data = PeguIcons.Get(kind) };

    /// <summary>A yes/no question whose safe answer is the default (Esc and Enter both cancel).</summary>
    /// <summary>
    /// *Start fresh with handoff* types into the agent and starts another, so it is said and confirmed
    /// first (D11), showing each text it types and the command it starts word for word (22d step 4); Cancel
    /// is the default. Nothing ends, so it is not drawn as destructive. What cannot be typed safely is not asked.
    /// </summary>
    async Task ConfirmStartFreshAsync(MainViewModel vm, TerminalItemViewModel terminal)
    {
        var now = DateTimeOffset.Now; // the file named here is the one asked for
        if (vm.PlanStartFresh(terminal, now) is not { } plan)
        {
            vm.ShowError(Fmt(Tr.Handoff_NotKnown, terminal.Title));
            return;
        }
        if (plan.Unsafe)
        {
            vm.ShowError(Fmt(Tr.Notice_UnsafeCommand, terminal.Title));
            return;
        }
        // The saving first, when known: opened from "↻ ≈ 51.5k", the dialog says what that number is for.
        var body = Fmt(Tr.Handoff_Body, terminal.Title, plan.File);
        if (terminal.FreshSaving is { Length: > 0 } saving)
            body = $"{saving}\n\n{body}";
        // Destructive: once the fresh agent is up, the old one is ended (the body says so).
        if (await Confirm(Fmt(Tr.Handoff_Title, terminal.Title), body, Tr.Handoff_Confirm, destructive: true, windowTitle: Tr.Handoff_Confirm,
                literals: StartFresh.Shown(plan, terminal.Title)))
            await vm.StartFreshConfirmedAsync(terminal, plan);
    }

    /// <summary>
    /// The sidebar's folds (its tree's and its agents' headings): a folded section keeps its heading only.
    /// While both are open the tree fills and the agents take up to half the sidebar; with the tree folded
    /// the agents take all the room it gave up, so on a short screen either can have it.
    /// </summary>
    void FoldChanged()
    {
        ApplyFolds();
        if (!_restoringFolds)
            ViewModel?.SaveSidebarFolds(TreeFold.IsChecked == true, AgentsFold.IsChecked == true);
    }

    /// <summary>Set while the folds are put back as this device kept them, so the first one set saves nothing over the second.</summary>
    bool _restoringFolds;

    /// <summary>The folds as this device kept them (settings, per device).</summary>
    void RestoreFolds(MainViewModel vm)
    {
        _restoringFolds = true;
        try
        {
            TreeFold.IsChecked = vm.SidebarTreeFolded;
            AgentsFold.IsChecked = vm.SidebarAgentsFolded;
        }
        finally
        {
            _restoringFolds = false;
        }
        ApplyFolds();
    }

    void ApplyFolds()
    {
        var treeOpen = TreeFold.IsChecked != true;
        var agentsOpen = AgentsFold.IsChecked != true;
        TreeHost.IsVisible = treeOpen;
        AgentsScroll.IsVisible = agentsOpen;
        var rows = SidebarSections.RowDefinitions;
        rows[1].Height = treeOpen ? GridLength.Star : GridLength.Auto;
        rows[2].Height = treeOpen || !agentsOpen ? GridLength.Auto : GridLength.Star;
        AgentsScroll.MaxHeight = treeOpen ? Math.Max(120, Sidebar.Bounds.Height / 2 - 40) : double.PositiveInfinity;
    }

    /// <summary>
    /// A question with Cancel (the default) and <paramref name="action"/>. A window's own title bar is
    /// narrow and the heading repeats the question, so <paramref name="windowTitle"/> can name it shorter
    /// there; an overlay, whose card shows the title as its heading, always gets the question.
    /// </summary>
    async Task<bool> Confirm(string title, string message, string action, bool destructive = true, string? windowTitle = null,
        IReadOnlyList<(string Caption, string Text)>? literals = null, Action<Action>? closer = null)
    {
        var answer = await Dialogs.ShowAsync(Dialogs.ShowsTitle ? title : windowTitle ?? title, close =>
        {
            var cancel = new Button { Content = Tr.Common_Cancel, IsCancel = true, IsDefault = true, Classes = { "text" } };
            var go = new Button { Content = action, Classes = { "filled", destructive ? "error" : "primary" } };
            cancel.Click += (_, _) => close(false);
            go.Click += (_, _) => close(true);
            closer?.Invoke(() => close(false));
            FocusWhenShown(cancel);
            return Message(title, message, literals, cancel, go);
        });
        return answer is true;
    }

    /// <summary>
    /// Every fact the agent's hooks reported (docs/design/22 §J), label beside value, as it was when
    /// opened. Numbers and ids only, as the report carries; selectable, so a session id can be copied.
    /// </summary>
    Task ShowAgentDetailsAsync(TerminalItemViewModel terminal)
    {
        if (terminal.Agent is not { } report)
            return Task.CompletedTask;
        var title = $"{Tr.Agent_Details} · {terminal.Title}";
        return Dialogs.ShowAsync(title, close =>
        {
            var rows = AgentTexts.DetailRows(report, terminal.Clock);
            // Label, a usage window's bar (as the sidebar's limits line draws it), value; other facts span the bar's column.
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"), ColumnSpacing = 16, RowSpacing = 6 };
            for (var i = 0; i < rows.Count; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var label = new TextBlock { Text = rows[i].Label, Classes = { "body2" }, Foreground = this.FindResource("FiliTextSecondaryBrush") as IBrush };
                // Heard in reading order, label then value ("Model", "opus"): a text is heard as its text, whatever name it is given.
                var value = new SelectableTextBlock { Text = rows[i].Value, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap };
                Grid.SetRow(label, i);
                Grid.SetRow(value, i);
                grid.Children.Add(label);
                if (rows[i].Bar is { } share)
                {
                    // Drawn only: the value beside it says the share in words, so a screen reader skips it.
                    var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
                    var band = AgentTexts.Band(share);
                    foreach (var filled in AgentTexts.QuotaCells(share))
                    {
                        var cell = new Border { Classes = { "quotaCell" } };
                        cell.Classes.Set("filled", filled);
                        cell.Classes.Set("mid", band == QuotaBand.Mid);
                        cell.Classes.Set("high", band == QuotaBand.High);
                        bar.Children.Add(cell);
                    }
                    AutomationProperties.SetAccessibilityView(bar, AccessibilityView.Raw);
                    Grid.SetRow(bar, i);
                    Grid.SetColumn(bar, 1);
                    Grid.SetColumn(value, 2);
                    grid.Children.Add(value);
                    grid.Children.Add(bar);
                }
                else
                {
                    Grid.SetColumn(value, 1);
                    Grid.SetColumnSpan(value, 2);
                    grid.Children.Add(value);
                }
            }
            var ok = new Button { Content = Tr.Common_Ok, IsDefault = true, IsCancel = true, Classes = { "filled", "primary" } };
            ok.Click += (_, _) => close(null);
            FocusWhenShown(ok);
            var body = new StackPanel { Margin = DialogPadding, Spacing = 16, MinWidth = 320, MaxWidth = 480 };
            if (!Dialogs.ShowsTitle)
                body.Children.Add(new TextBlock { Text = title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap });
            body.Children.Add(grid);
            body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok } });
            return body;
        });
    }

    /// <summary>
    /// Settings › Agents asks before it changes an agent's settings (D9): what Peguwire copies where,
    /// the change itself line by line (added lines marked +, taken out -), and what follows. Cancel is
    /// the default; the change is made only on Set up.
    /// </summary>
    async Task<bool> ConfirmSetupAsync(AgentSetup.SetupPreview preview)
    {
        var answer = await Dialogs.ShowAsync(preview.Title, close =>
        {
            var body = new StackPanel { Margin = DialogPadding, Spacing = 12, MaxWidth = 720 };
            if (!Dialogs.ShowsTitle)
                body.Children.Add(new TextBlock { Text = preview.Title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap });
            body.Children.Add(new SelectableTextBlock { Text = preview.Body, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap });
            var diff = new SelectableTextBlock { FontFamily = TokenOf.TerminalFont, FontSize = TokenOf.CaptionFontSize(this) };
            var added = this.FindResource("FiliSuccessTextBrush") as IBrush;
            var removed = this.FindResource("FiliErrorTextBrush") as IBrush;
            var quiet = this.FindResource("FiliTextSecondaryBrush") as IBrush;
            diff.Inlines = [];
            foreach (var line in preview.Diff)
            {
                // The mark says it as well as the colour: + added, - taken out.
                var (mark, brush) = line.Kind switch { '+' => ("+ ", added), '-' => ("- ", removed), '…' => ("  …", quiet), _ => ("  ", quiet) };
                diff.Inlines.Add(new Avalonia.Controls.Documents.Run(mark + line.Text + "\n") { Foreground = brush });
            }
            body.Children.Add(new Border
            {
                BorderThickness = new Thickness(1), BorderBrush = this.FindResource("FiliDividerBrush") as IBrush,
                CornerRadius = TokenOf.Radius(this), Padding = new Thickness(8),
                Child = new ScrollViewer { MaxHeight = 320, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = diff },
            });
            foreach (var note in preview.Notes)
                body.Children.Add(new TextBlock { Text = note, Classes = { "caption" }, TextWrapping = TextWrapping.Wrap, Foreground = quiet });
            var cancel = new Button { Content = Tr.Common_Cancel, IsCancel = true, IsDefault = true, Classes = { "text" } };
            var go = new Button { Content = preview.Action ?? Tr.Setup_Action, Classes = { "filled", "primary" } };
            cancel.Click += (_, _) => close(false);
            go.Click += (_, _) => close(true);
            FocusWhenShown(cancel);
            body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, go } });
            return body;
        }, DialogSize.Form);
        return answer is true;
    }

    /// <summary>
    /// A one-time tip (design 19 §4 D) beside what it is about: a few words and *Got it*, closed also by a click
    /// elsewhere. False when that is not on screen, so the view model offers it again later.
    /// </summary>
    internal bool ShowTip(string tip)
    {
        var (anchor, text, place) = tip switch
        {
            Shell.Tips.Palette => ((Control?)PaletteHintButton, Fmt(Tr.Tip_Palette, ViewModel?.PaletteGesture ?? ""), PlacementMode.TopEdgeAlignedRight),
            // Beside the first row showing a state (rows with no status show no icon), out over the panes.
            Shell.Tips.States => (Tree.GetVisualDescendants().OfType<PixelIcon>().FirstOrDefault(i => i.IsEffectivelyVisible)
                ?.FindAncestorOfType<TreeViewItem>(), Tr.Tip_States, PlacementMode.Right),
            Shell.Tips.KeepsRunning => (Tree, Tr.Tip_KeepsRunning, PlacementMode.RightEdgeAlignedTop),
            _ => (null, "", PlacementMode.Right),
        };
        if (anchor is not { IsEffectivelyVisible: true } || anchor.Bounds.Width <= 0)
            return false;
        var gotIt = new Button { Content = Tr.Tip_GotIt, HorizontalAlignment = HorizontalAlignment.Right, Classes = { "text", "small" } };
        var flyout = new Flyout
        {
            Placement = place,
            Content = new StackPanel
            {
                Spacing = 8, MaxWidth = 280, Margin = new Thickness(16, 12, 8, 8),
                Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, gotIt },
            },
        };
        gotIt.Click += (_, _) => flyout.Hide();
        flyout.ShowAt(anchor);
        OpenTip = flyout;
        return true;
    }

    /// <summary>The last tip shown, for tests.</summary>
    internal Flyout? OpenTip { get; private set; }

    /// <summary>Below this width the banner's buttons go under its words (design 29's 19, 6d: the sidebar and the companion's panel both open).</summary>
    internal const double BannerStacksBelow = 760;

    /// <summary>The banner's buttons beside its words while it is wide, under them at the right once narrow, so the words keep their room.</summary>
    void PlaceBannerActions(double width)
    {
        var under = width < BannerStacksBelow;
        DockPanel.SetDock(BannerActions, under ? Dock.Bottom : Dock.Right);
        BannerActions.HorizontalAlignment = under ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        BannerActions.Margin = under ? new Thickness(0, 8, 0, 0) : default;
    }

    /// <summary>
    /// A ready update's release notes (<see cref="Updates.ReleaseNotesText"/>): its headings, each item with its bold
    /// headline, and the words, selectable, in a scroll; one button closes it. The version heading the notes open
    /// with is left out: the dialog's title says it.
    /// </summary>
    /// <summary>The pairing dialog; once it closes, *Get started*'s step 4 looks for a paired device.</summary>
    async Task PairAsync(MainViewModel vm, string? link)
    {
        await Dialogs.ShowAsync(Tr.Pair_DeviceTitle,
            close => Pairing.PairingDialogs.PairDevice(vm.PairingMethods, vm.JoinSide, () => close(null), link,
                // Where a typed connection exists (the desktop), the dialog points to it: Settings opens once this closes.
                vm.PairingMethods.Count > 0 ? () => { close(null); vm.OpenSettingsCommand.Execute(null); } : null,
                vm.DeviceArrivals, vm.Links));
        vm.CheckPaired();
    }

    /// <summary>A dialog's content with *OK* under it, which closes it (and Escape, Enter).</summary>
    Control WithOk(Control content, Action<object?> close)
    {
        var ok = new Button { Content = Tr.Common_Ok, IsDefault = true, IsCancel = true, Classes = { "filled", "primary" } };
        ok.Click += (_, _) => close(null);
        FocusWhenShown(ok);
        return new StackPanel
        {
            Margin = DialogPadding, Spacing = 12, MaxWidth = 560,
            Children = { content, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok } } },
        };
    }

    Control NotesContent(string title, string markdown, Action<object?> close)
    {
        var body = new StackPanel { Margin = DialogPadding, Spacing = 12, MaxWidth = 640 };
        if (!Dialogs.ShowsTitle)
            body.Children.Add(new TextBlock { Text = title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap });
        var notes = new StackPanel { Spacing = 8 };
        foreach (var block in Updates.ReleaseNotesText.Read(markdown).SkipWhile(b => b is { Kind: Updates.NoteKind.Heading, Level: 1 }))
        {
            if (block.Kind == Updates.NoteKind.Heading)
            {
                notes.Children.Add(new TextBlock { Text = block.Text, Classes = { block.Level <= 2 ? "subtitle1" : "subtitle2" }, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
                continue;
            }
            var words = new SelectableTextBlock { Classes = { "body2" }, TextWrapping = TextWrapping.Wrap, Inlines = [] };
            if (block.Kind == Updates.NoteKind.Item)
                words.Inlines.Add(new Avalonia.Controls.Documents.Run("• "));
            if (block.Bold.Length > 0)
                words.Inlines.Add(new Avalonia.Controls.Documents.Run(block.Bold + " ") { FontWeight = FontWeight.SemiBold });
            words.Inlines.Add(new Avalonia.Controls.Documents.Run(block.Text));
            notes.Children.Add(words);
        }
        body.Children.Add(new ScrollViewer { MaxHeight = 420, Content = notes });
        var ok = new Button { Content = Tr.Common_Ok, IsDefault = true, IsCancel = true, Classes = { "filled", "primary" } };
        ok.Click += (_, _) => close(null);
        FocusWhenShown(ok);
        body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok } });
        return body;
    }

    /// <summary>A message with one OK button.</summary>
    Task Inform(string title, string message) => Dialogs.ShowAsync(title, close =>
    {
        var ok = new Button { Content = Tr.Common_Ok, IsDefault = true, IsCancel = true, Classes = { "filled", "primary" } };
        ok.Click += (_, _) => close(null);
        FocusWhenShown(ok);
        return Message(title, message, ok);
    });

    /// <summary>A dialog's body: the title as a heading where the host does not show it, the text, the buttons at the right.</summary>
    Control Message(string title, string message, params Button[] buttons) => Message(title, message, null, buttons);

    /// <summary>
    /// As <see cref="Message(string, string, Button[])"/>, then each of <paramref name="literals"/>: its
    /// caption, and below it the text itself in the terminal's font, framed and selectable, so what will be
    /// typed or run stands apart from the dialog's own words.
    /// </summary>
    Control Message(string title, string message, IReadOnlyList<(string Caption, string Text)>? literals, params Button[] buttons)
    {
        var body = new StackPanel { Margin = DialogPadding, Spacing = 16, MaxWidth = literals is { Count: > 0 } ? 520 : 420 };
        if (!Dialogs.ShowsTitle)
            body.Children.Add(new TextBlock { Text = title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap });
        body.Children.Add(new TextBlock { Text = message, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap });
        foreach (var (caption, text) in literals ?? [])
            body.Children.Add(new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = caption, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap, Foreground = this.FindResource("FiliTextSecondaryBrush") as IBrush },
                    new Border
                    {
                        BorderThickness = new Thickness(1), BorderBrush = this.FindResource("FiliDividerBrush") as IBrush,
                        CornerRadius = TokenOf.Radius(this), Padding = new Thickness(8),
                        Child = new SelectableTextBlock { Text = text, FontFamily = TokenOf.TerminalFont, FontSize = TokenOf.CaptionFontSize(this), TextWrapping = TextWrapping.Wrap },
                    },
                },
            });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        row.Children.AddRange(buttons);
        body.Children.Add(row);
        return body;
    }

    /// <summary>Focuses <paramref name="control"/> once it is on screen, in a window or an overlay alike.</summary>
    static void FocusWhenShown(Control control, Action? then = null) =>
        control.AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            control.Focus();
            then?.Invoke();
        });

    /// <summary>A one-line text prompt; null when cancelled.</summary>
    async Task<string?> Prompt(string title, string text, string? hint = null) =>
        await Dialogs.ShowAsync(title, close =>
        {
            var box = new TextBox { Text = text, MinWidth = 280 };
            var hintText = new TextBlock { Text = hint ?? "", Classes = { "caption" }, IsVisible = hint is not null, TextWrapping = TextWrapping.Wrap, MaxWidth = 280 };
            var ok = new Button { Content = Tr.Common_Ok, IsDefault = true, Classes = { "filled", "primary" } };
            var cancel = new Button { Content = Tr.Common_Cancel, IsCancel = true, Classes = { "text" } };
            ok.Click += (_, _) => close(box.Text);
            cancel.Click += (_, _) => close(null);
            FocusWhenShown(box, box.SelectAll);
            var body = new StackPanel { Margin = DialogPadding, Spacing = 12 };
            // Like every other dialog: a heading where the host shows no title (a window shows it only in its bar).
            if (!Dialogs.ShowsTitle)
                body.Children.Add(new TextBlock { Text = title, Classes = { "h6" }, TextWrapping = TextWrapping.Wrap, MaxWidth = 280 });
            body.Children.Add(box);
            body.Children.Add(hintText);
            body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } });
            return body;
        }) as string;

    /// <summary>The dialogs' inner padding (token <c>PeguDialogPadding</c>).</summary>
    Thickness DialogPadding => this.TryFindResource("PeguDialogPadding", out var value) && value is Thickness padding ? padding : new Thickness(24, 16);
}
