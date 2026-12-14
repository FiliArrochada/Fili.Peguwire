using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Fili.Peguwire.Shell;

/// <summary>How each state of an agent shows, for *Get started*'s *Show me*.</summary>
public partial class AgentStatesView : UserControl
{
    public AgentStatesView() => AvaloniaXamlLoader.Load(this);
}
