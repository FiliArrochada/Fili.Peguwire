namespace Fili.Peguwire.Workspaces;

/// <summary>
/// What a pane of the layout document shows (docs/design/16, phase D). A terminal on the document's
/// own core is its bare address; one on another core is <c>@&lt;coreId&gt;:&lt;address&gt;</c> (core
/// addresses never start with <c>@</c>). An older build reads the second as a terminal it does not
/// know, shows nothing in that pane, and keeps the value.
/// </summary>
public static class PaneRef
{
    const char Mark = '@';

    /// <summary>
    /// The pane value for <paramref name="address"/> on core <paramref name="core"/>, written in the
    /// document of core <paramref name="documentCore"/>: bare on its own core.
    /// </summary>
    public static string Of(string address, string? core, string? documentCore) =>
        core is null || core == documentCore ? address : $"{Mark}{core}:{address}";

    /// <summary>
    /// The core and address a pane value names; <c>Core</c> is null for the document's own core. A value
    /// starting with <c>@</c> without a <c>:</c> after a core id is read as a bare address.
    /// </summary>
    public static (string? Core, string Address) Parse(string pane)
    {
        if (pane.Length > 2 && pane[0] == Mark && pane.IndexOf(':', 1) is var colon and > 1 && colon < pane.Length - 1)
            return (pane[1..colon], pane[(colon + 1)..]);
        return (null, pane);
    }
}
