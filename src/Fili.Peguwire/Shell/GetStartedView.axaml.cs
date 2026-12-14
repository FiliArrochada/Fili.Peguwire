using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Fili.Peguwire.Shell;

/// <summary>The *Get started* card (<see cref="GetStartedViewModel"/>): in the empty pane area, and as a dialog from the palette.</summary>
public partial class GetStartedView : UserControl
{
    public GetStartedView() => AvaloniaXamlLoader.Load(this);
}
