using Avalonia.Controls;
using Avalonia.Platform.Storage;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.NewTerminal;

public partial class NewTerminalView : UserControl
{
    /// <summary>The form's width in a window of its own; in a view (a phone, a browser) its most.</summary>
    const double FormWidth = 520;

    public NewTerminalView()
    {
        InitializeComponent();
        // A window sizes itself to the form, which needs a width to ask for. Inside a view the dialog's
        // card gives the width, and on a phone that is less than the form's: it fits, never clips.
        AttachedToVisualTree += (_, _) =>
        {
            var inWindow = TopLevel.GetTopLevel(this) is Window;
            Form.Width = inWindow ? FormWidth : double.NaN;
            Form.MaxWidth = inWindow ? double.PositiveInfinity : FormWidth;
        };
        Browse.Click += async (_, _) =>
        {
            if (DataContext is not NewTerminalViewModel vm)
                return;
            var picked = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Tr.NewTerminal_Folder, AllowMultiple = false });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path)
                vm.Folder = path;
        };
    }
}
