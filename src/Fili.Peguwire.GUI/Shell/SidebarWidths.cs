namespace Fili.Peguwire.Shell;

/// <summary>
/// How wide the sidebar may be dragged on a wide view (px). Narrower than <see cref="Min"/> the rows'
/// titles are cut to a few letters; the panes always keep <see cref="PanesKeep"/>.
/// </summary>
public static class SidebarWidths
{
    public const double Default = 280, Min = 200, Max = 600, PanesKeep = 360;
}
