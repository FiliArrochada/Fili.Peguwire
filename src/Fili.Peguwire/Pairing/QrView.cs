using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// Draws a QR code's modules, black on white with the four-module quiet zone scanners need, whatever
/// the theme: a dark-theme QR (light on dark) is one many scanners cannot read.
/// </summary>
public sealed class QrView : Control
{
    readonly bool[,] _modules;

    public QrView(bool[,] modules)
    {
        _modules = modules;
        AutomationProperties.SetName(this, Localization.Texts.Tr.Pair_QrCode);
    }

    const int Quiet = 4;

    int Cells => _modules.GetLength(0) + 2 * Quiet;

    // Whole pixels per module, so edges stay crisp.
    double ModuleFor(double side) => Math.Max(1, Math.Floor(side / Cells));

    /// <summary>
    /// Asks for exactly the square it draws (whole modules, at most 320), so a long code that rounds
    /// down to smaller modules leaves no empty band under it.
    /// </summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        var limit = Math.Min(320, Math.Min(availableSize.Width, availableSize.Height));
        var side = ModuleFor(double.IsInfinity(limit) ? 320 : limit) * Cells;
        return new Size(side, side);
    }

    public override void Render(DrawingContext context)
    {
        var count = _modules.GetLength(0);
        var module = ModuleFor(Math.Min(Bounds.Width, Bounds.Height));
        var side = module * Cells;
        context.FillRectangle(Brushes.White, new Rect(0, 0, side, side));
        for (var y = 0; y < count; y++)
            for (var x = 0; x < count; x++)
                if (_modules[y, x])
                    context.FillRectangle(Brushes.Black, new Rect((x + Quiet) * module, (y + Quiet) * module, module, module));
    }
}
