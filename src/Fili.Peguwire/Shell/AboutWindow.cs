using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Fili.Peguwire.Shell;

/// <summary>Version, the app's licence and the third-party notices, read from the files shipped beside the executable.</summary>
public sealed class AboutWindow : Window
{
    /// <summary>Files shipped beside the executable (see the project file).</summary>
    public const string LicenceFile = "LICENSE.txt", NoticesFile = "THIRD-PARTY-NOTICES.md";

    AboutWindow(string version)
    {
        Title = "About Peguwire";
        Width = 860;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var close = new Button { Content = "Close", IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => Close();
        var text = $"{Read(LicenceFile)}\n\n{Read(NoticesFile)}";
        Content = new DockPanel
        {
            Margin = new Thickness(24, 16),
            Children =
            {
                Top(new TextBlock { Text = $"Peguwire {version}", Classes = { "h6" } }),
                Top(new TextBlock
                {
                    Text = "A viewer for Herdr Core. Herdr Core is a separate program with its own licence; Peguwire does not ship it.",
                    Classes = { "body2" }, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 12),
                }),
                Bottom(close),
                // Licence files are already broken into lines; wrapping them again makes ragged text.
                new ScrollViewer
                {
                    Margin = new Thickness(0, 0, 0, 12),
                    HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                    Content = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.NoWrap, FontFamily = new FontFamily("Cascadia Mono,Consolas,monospace"), FontSize = 12 },
                },
            },
        };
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

    static string Read(string file)
    {
        try
        {
            return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"({file} is missing from this copy.)";
        }
    }

    /// <summary>Shows the window.</summary>
    public static Task ShowAsync(Window owner, string version) => new AboutWindow(version).ShowDialog(owner);
}
