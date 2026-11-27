using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The app icon's badge (<see cref="Common.IAppBadge"/>): how many agents need the person, in the
/// needs-you colour, and how many are done, in the done colour. With both, needs you is the left half and
/// done the right, always in that order; with one, it fills the badge. Its words say the same
/// (<see cref="Description"/>), so colour is never the only cue.
/// </summary>
public static class AppBadgeArt
{
    /// <summary>The badge's size in device-independent pixels, as Windows draws a taskbar overlay.</summary>
    public const int Size = 16;

    /// <summary>A count as the badge writes it: past 9 it says "9+", which still fits.</summary>
    public static string Label(int count) => count > 9 ? "9+" : count.ToString(CultureInfo.InvariantCulture);

    /// <summary>"2 need action, 1 done": the badge's words; empty when it shows nothing.</summary>
    public static string Description(int needsYou, int done)
    {
        var parts = new List<string>(2);
        if (needsYou > 0)
            parts.Add(Count(needsYou, Tr.Summary_NeedYouOne, Tr.Summary_NeedYouMany));
        if (done > 0)
            parts.Add(Count(done, Tr.Summary_DoneOne, Tr.Summary_DoneMany));
        return string.Join(", ", parts);
    }

    /// <summary>The badge as a PNG, <see cref="Size"/> × <paramref name="scaling"/> pixels square; null when both counts are 0.</summary>
    public static byte[]? Png(int needsYou, int done, double scaling)
    {
        if (needsYou <= 0 && done <= 0)
            return null;
        var side = Math.Max(Size, (int)Math.Round(Size * scaling));
        using var bitmap = new RenderTargetBitmap(new PixelSize(side, side), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        // Grey antialiasing: subpixel text, drawn into a picture the taskbar then places, fringes in colour.
        using (context.PushTextOptions(new TextOptions { TextRenderingMode = TextRenderingMode.Antialias }))
        {
            var whole = new Rect(0, 0, side, side);
            if (needsYou > 0 && done > 0)
            {
                // Whole pixels, with a gap of one or two between the halves, so two counts never read as one number.
                var half = (side - 1) / 2;
                Draw(context, new Rect(0, 0, half, side), TerminalDisplayState.NeedsYou, needsYou);
                Draw(context, new Rect(side - half, 0, half, side), TerminalDisplayState.Done, done);
            }
            else if (needsYou > 0)
                Draw(context, whole, TerminalDisplayState.NeedsYou, needsYou);
            else
                Draw(context, whole, TerminalDisplayState.Done, done);
        }
        using var png = new MemoryStream();
        bitmap.Save(png, new PngBitmapEncoderOptions());
        return png.ToArray();
    }

    static void Draw(DrawingContext context, Rect area, TerminalDisplayState state, int count)
    {
        var fill = StateColor(state);
        var radius = Math.Min(area.Width, area.Height) / 2;
        context.DrawRectangle(new SolidColorBrush(fill), null, area, radius, radius);

        var ink = new SolidColorBrush(Luminance(fill) > 0.179 ? Colors.Black : Colors.White);
        var typeface = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);
        var label = Label(count);
        var text = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, area.Height * 0.72, ink);
        // Shrunk to fit its half ("9+" in a narrow one), keeping a sliver of the colour on each side.
        var room = area.Width * 0.9;
        if (text.Width > room)
            text = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, area.Height * 0.72 * room / text.Width, ink);
        context.DrawText(text, new Point(Math.Round(area.X + (area.Width - text.Width) / 2), Math.Round(area.Y + (area.Height - text.Height) / 2)));
    }

    /// <summary>The state's colour in the app's theme (<see cref="ShellConverters.StateBrush"/>), or a fixed one outside the app.</summary>
    static Color StateColor(TerminalDisplayState state) =>
        ShellConverters.StateBrush.Convert(state, typeof(IBrush), null, CultureInfo.InvariantCulture) is ISolidColorBrush brush
            ? brush.Color
            : state == TerminalDisplayState.NeedsYou ? Color.FromRgb(0xD3, 0x2F, 0x2F) : Color.FromRgb(0x2E, 0x7D, 0x32);

    /// <summary>Relative luminance (WCAG), to pick black or white ink on <paramref name="c"/>: above 0.179 black contrasts more.</summary>
    internal static double Luminance(Color c)
    {
        static double Channel(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }
}
