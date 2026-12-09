using System.Collections.Specialized;
using System.Text;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Companion;

/// <summary>Converters the companion's view binds.</summary>
public static class CompanionConverters
{
    public static readonly IValueConverter QuestionLabel = new FuncValueConverter<Br5Question, string>(Br5Brain.Label);

    /// <summary>A failure or the stop is a state, set apart in italics from what a brain said.</summary>
    public static readonly IValueConverter StateStyle = new FuncValueConverter<bool, FontStyle>(state => state ? FontStyle.Italic : FontStyle.Normal);
}

public partial class CompanionView : UserControl
{
    public CompanionView()
    {
        InitializeComponent();
        // Enter asks; Shift+Enter is a new line only where the box takes one (it does not: one question at a time).
        InputBox.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && DataContext is CompanionViewModel vm)
            {
                e.Handled = true;
                vm.AskCommand.Execute(null);
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        // Hold to talk: the button listens from the press (ClickMode Press); letting go after a hold ends the listen.
        // The button handles both events itself, so these see handled ones too.
        ulong pressedAt = 0;
        TalkButton.AddHandler(PointerPressedEvent, (_, e) => pressedAt = e.Timestamp,
            Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        TalkButton.AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if (pressedAt != 0 && DataContext is CompanionViewModel vm)
                vm.LetGo(TimeSpan.FromMilliseconds(e.Timestamp - pressedAt));
            pressedAt = 0;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        ExportButton.Click += async (_, _) => await ExportAsync();
        DeleteAllButton.Flyout = DeleteFlyout();
        // The scroll bar's page buttons are its empty track, nameless in the theme; a screen reader scrolls the
        // viewer itself. Set from code: no style reaches two templates down.
        Scroller.LayoutUpdated += (_, _) =>
        {
            foreach (var page in Scroller.GetVisualDescendants().OfType<RepeatButton>())
                if (page.Name is "PART_PageUpButton" or "PART_PageDownButton"
                    && Avalonia.Automation.AutomationProperties.GetAccessibilityView(page) != Avalonia.Automation.AccessibilityView.Raw)
                    Avalonia.Automation.AutomationProperties.SetAccessibilityView(page, Avalonia.Automation.AccessibilityView.Raw);
        };
        DataContextChanged += (_, _) =>
        {
            if (DataContext is CompanionViewModel vm)
                vm.Lines.CollectionChanged += (_, e) =>
                {
                    if (e.Action == NotifyCollectionChangedAction.Add)
                        Avalonia.Threading.Dispatcher.UIThread.Post(() => Scroller.ScrollToEnd(), Avalonia.Threading.DispatcherPriority.Loaded);
                };
        };
    }

    /// <summary>Keyboard focus in the question box (the panel was just opened).</summary>
    public void FocusInput() => InputBox.Focus();

    /// <summary>F8: one readable file, where the person picks; the view says it is a readable copy.</summary>
    async Task ExportAsync()
    {
        if (DataContext is not CompanionViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanSave: true } storage)
            return;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Tr.Companion_Export,
            SuggestedFileName = "peguwire-companion.md",
            DefaultExtension = "md",
        });
        if (file is null)
            return;
        try
        {
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(new UTF8Encoding(false).GetBytes(vm.ExportText()));
            vm.Message = Tr.Companion_Exported;
        }
        catch (IOException e)
        {
            vm.Message = CompanionViewModel.StoreMessage(e);
        }
    }

    /// <summary>Delete all asks first, beside its button: what goes, and that it cannot be undone.</summary>
    Flyout DeleteFlyout()
    {
        var flyout = new Flyout { Placement = PlacementMode.Top };
        var confirm = new Button { Classes = { "outlined" }, Content = Tr.Companion_DeleteAll, HorizontalAlignment = HorizontalAlignment.Right };
        confirm.Click += (_, _) =>
        {
            flyout.Hide();
            (DataContext as CompanionViewModel)?.DeleteAll();
        };
        flyout.Content = new StackPanel
        {
            Spacing = 8,
            MaxWidth = 320,
            Children = { new TextBlock { Text = Tr.Companion_DeleteAllConfirm, TextWrapping = TextWrapping.Wrap }, confirm },
        };
        return flyout;
    }
}
