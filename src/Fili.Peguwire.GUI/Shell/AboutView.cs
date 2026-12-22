using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>Version, the app's licence and the third-party notices, read from the files shipped beside the executable.</summary>
public sealed class AboutView : UserControl
{
    /// <summary>Files shipped beside the executable (see the project file).</summary>
    public const string LicenceFile = "LICENSE.txt", NoticesFile = "THIRD-PARTY-NOTICES.md";

    /// <summary>Shown through a dialog host (DialogSize.Large); <paramref name="close"/> closes it.</summary>
    public AboutView(string version, Action close)
    {
        var closeButton = new Button { IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right }.WithIcon(Material.Icons.MaterialIconKind.Close, Tr.Common_Close);
        closeButton.Click += (_, _) => close();
        var text = $"{Read(LicenceFile)}\n\n{Read(NoticesFile)}";
        var page = new DockPanel
        {
            Children =
            {
                Top(new TextBlock { Text = $"Peguwire {version}", Classes = { "h6" } }),
                Top(new TextBlock
                {
                    Text = Tr.About_Text,
                    Classes = { "body2" }, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 12),
                }),
                Bottom(closeButton),
                // Licence files are already broken into lines; wrapping them again makes ragged text.
                new ScrollViewer
                {
                    Margin = new Thickness(0, 0, 0, 12),
                    HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                    Content = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.NoWrap, FontFamily = TokenOf.TerminalFont, FontSize = TokenOf.CaptionFontSize(this) },
                },
            },
        };
        // The dialogs' padding token, following the theme.
        page.Bind(MarginProperty, page.GetResourceObservable("PeguDialogPadding"));
        Content = page;
    }

    static Control Top(Control c)
    {
        DockPanel.SetDock(c, Dock.Top);
        return c;
    }

    static Control Bottom(Control c)
    {
        DockPanel.SetDock(c, Dock.Bottom);
        return c;
    }

    /// <summary>
    /// The prefix a single-view head embeds these files under (<c>LogicalName</c> in its project): a
    /// phone or a page has no files beside an executable.
    /// </summary>
    public const string ResourcePrefix = "Peguwire/";

    /// <summary>The file beside the executable (the desktop), else the copy a head embeds; null when neither is there.</summary>
    public static string? ReadShipped(string file)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, file);
            if (File.Exists(path))
                return File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.IsDynamic)
                continue;
            using var stream = assembly.GetManifestResourceStream(ResourcePrefix + file);
            if (stream is not null)
                return new StreamReader(stream).ReadToEnd();
        }

        return null;
    }

    static string Read(string file) => ReadShipped(file) ?? Fmt(Tr.About_Missing, file);
}
