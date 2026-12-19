namespace Fili.Peguwire.Shell;

/// <summary>
/// How wide the sidebar may be dragged on a wide view (px). Narrower than <see cref="Min"/> the rows'
/// titles are cut to a few letters; the panes always keep <see cref="PanesKeep"/>.
/// </summary>
public static class SidebarWidths
{
    public const double Default = 280, Min = 200, Max = 600, PanesKeep = 360;

    /// <summary>
    /// <paramref name="wanted"/> within <see cref="Min"/> and <see cref="Max"/>, and never so wide the panes of a
    /// view <paramref name="viewWidth"/> wide have less than <see cref="PanesKeep"/>; a view too narrow for both
    /// still gets <see cref="Min"/>. Before the first layout the view has no width (0): only the fixed bounds apply.
    /// </summary>
    public static double Clamp(double wanted, double viewWidth)
    {
        var room = viewWidth > 0 ? viewWidth - PanesKeep : Max;
        return Math.Clamp(wanted, Min, Math.Max(Min, Math.Min(Max, room)));
    }
}
