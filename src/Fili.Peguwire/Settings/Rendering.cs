namespace Fili.Peguwire.Settings;

/// <summary>
/// Whether the app draws on the graphics card or the processor (settings <c>softwareRendering</c>, read
/// once at start). Automatic uses the graphics card unless a start found that the computer has none,
/// where drawing through a software graphics stack costs a GPU path's memory for nothing
/// (docs/design/13, Performance).
/// </summary>
public static class Rendering
{
    /// <summary>Draw on the processor this run.</summary>
    public static bool UseSoftware(AppSettings settings) => settings.SoftwareRendering ?? settings.NoGpuFound == true;

    /// <summary>
    /// Read the graphics renderer this run: automatic, and not already drawing on the processor
    /// (which has no renderer to read). What it finds is kept until the person picks a choice again.
    /// </summary>
    public static bool ShouldProbe(AppSettings settings) => settings.SoftwareRendering is null && settings.NoGpuFound != true;

    /// <summary>
    /// True for a renderer that is itself software: Mesa's llvmpipe, softpipe and swrast, Google's
    /// SwiftShader, and Windows' Basic Render Driver (WARP, behind ANGLE when there is no GPU driver).
    /// </summary>
    public static bool IsSoftwareRenderer(string? renderer) =>
        renderer is not null && SoftwareRenderers.Any(s => renderer.Contains(s, StringComparison.OrdinalIgnoreCase));

    static readonly string[] SoftwareRenderers = ["llvmpipe", "softpipe", "swrast", "SwiftShader", "Basic Render Driver"];
}
