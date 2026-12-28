using Avalonia.Controls;

namespace Fili.Peguwire.Workspaces;

/// <summary>A computer's Board page (design 38 §5), drawn from <see cref="BoardViewModel"/>; read-only but for Show.</summary>
public partial class BoardView : UserControl
{
    /// <summary>Raised when the person closes it.</summary>
    public event Action? Closed;

    public BoardView()
    {
        InitializeComponent();
        CloseButton.Click += (_, _) => Closed?.Invoke();
    }
}
