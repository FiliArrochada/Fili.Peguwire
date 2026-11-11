using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Fili.Peguwire.NewTerminal;

public partial class NewTerminalView : UserControl
{
    public NewTerminalView()
    {
        InitializeComponent();
        Browse.Click += async (_, _) =>
        {
            if (DataContext is not NewTerminalViewModel vm)
                return;
            var picked = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Folder", AllowMultiple = false });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path)
                vm.Folder = path;
        };
    }
}
