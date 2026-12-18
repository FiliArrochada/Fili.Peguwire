using Avalonia.Controls;

namespace Fili.Peguwire.Templates;

public partial class TemplateEditorView : UserControl
{
    /// <summary>The form's width in a window of its own; in a view (a phone, a browser) its most.</summary>
    const double FormWidth = 560;

    public TemplateEditorView()
    {
        InitializeComponent();
        // As the new-terminal dialog: a window sizes itself to the form; in a view the card gives the width.
        AttachedToVisualTree += (_, _) =>
        {
            var inWindow = TopLevel.GetTopLevel(this) is Window;
            Form.Width = inWindow ? FormWidth : double.NaN;
            Form.MaxWidth = inWindow ? double.PositiveInfinity : FormWidth;
        };
    }
}
