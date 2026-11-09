using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Fili.Peguwire.NewTerminal;

public partial class NewTerminalWindow : Window
{
    public NewTerminalWindow()
    {
        InitializeComponent();
        Browse.Click += async (_, _) =>
        {
            if (DataContext is not NewTerminalViewModel vm)
                return;
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Folder", AllowMultiple = false });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path)
                vm.Folder = path;
        };
    }

    /// <summary>Shows the dialog for <paramref name="vm"/>; it closes itself when the terminal started or on Cancel.</summary>
    public static Task ShowAsync(Window owner, NewTerminalViewModel vm)
    {
        var window = new NewTerminalWindow { DataContext = vm };
        vm.Closed += _ => window.Close();
        return window.ShowDialog(owner);
    }
}
