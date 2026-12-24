using System.Text;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Fili.Peguwire.Shell;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Companion;

/// <summary>Settings › Companion (design 29): the companion's own settings, acting at once on the companion's view model.</summary>
public partial class CompanionSettingsView : UserControl
{
    public CompanionSettingsView()
    {
        InitializeComponent();
        CompanionView.HidePageButtons(Scroller);
        ExportButton.Click += async (_, _) => await ExportAsync();
        DeleteAllButton.Flyout = DeleteFlyout();
        // Enter in an address, model or key box uses it. Left alone, it would press the window's Save, which closes
        // it and drops what was typed.
        OnEnter(vm => vm.Server?.UseCommand, ServerAddressBox, ServerModelBox);
        OnEnter(vm => vm.Keyed?.UseCommand, KeyedAddressBox, KeyedModelBox, KeyedKeyBox);
    }

    void OnEnter(Func<CompanionViewModel, ICommand?> command, params TextBox[] boxes)
    {
        foreach (var box in boxes)
            box.AddHandler(KeyDownEvent, (_, e) =>
            {
                if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || DataContext is not CompanionViewModel vm)
                    return;
                e.Handled = true;
                command(vm)?.Execute(null);
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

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
        var confirm = new Button { Classes = { "outlined" }, HorizontalAlignment = HorizontalAlignment.Right }.WithIcon(Material.Icons.MaterialIconKind.DeleteSweep, Tr.Companion_DeleteAll);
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
