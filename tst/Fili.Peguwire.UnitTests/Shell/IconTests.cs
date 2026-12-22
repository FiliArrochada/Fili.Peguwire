using System.Xml.Linq;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.UnitTests;

/// <summary>Icons never stand alone: words stay for people who need them.</summary>
public class IconTests
{
    static readonly XNamespace Avalonia = "https://github.com/avaloniaui";

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    [Fact]
    public void Every_field_has_an_accessible_name()
    {
        // A label beside a field is only text to a screen reader: the field itself must say what it is.
        // A text box's placeholder counts (the theme floats it above as its label, and it is read as the name).
        string[] named = ["ComboBox", "AutoCompleteBox", "NumericUpDown"];
        var missing = Directory.GetFiles(Path.Combine(RepoRoot(), "src"), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(f => XDocument.Load(f).Descendants().Select(e => (File: Path.GetFileName(f), Field: e)))
            .Where(x => x.Field.Name.Namespace == Avalonia && (named.Contains(x.Field.Name.LocalName) || x.Field.Name.LocalName == "TextBox"))
            .Where(x => x.Field.Attribute("AutomationProperties.Name") is null
                        && !(x.Field.Name.LocalName == "TextBox" && x.Field.Attribute("PlaceholderText") is not null))
            .Select(x => $"{x.File}: {x.Field.Name.LocalName} {x.Field.Attribute("Text")?.Value ?? x.Field.Attribute("SelectedItem")?.Value}")
            .ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void No_button_is_words_alone()
    {
        // Icons first (workspace rule, 2026-12-22): a button with translated words leads with an icon, as an icon
        // button or an icon beside its label (DialogParts.WithIcon in code). The touch key row's caps are the
        // exception: a key's name is what it says.
        var src = Path.Combine(RepoRoot(), "src");
        bool Built(string f) => f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}");
        var inViews = Directory.GetFiles(src, "*.axaml", SearchOption.AllDirectories).Where(f => !Built(f))
            .SelectMany(f => XDocument.Load(f).Descendants(Avalonia + "Button").Select(b => (File: Path.GetFileName(f), Button: b)))
            .Where(x => x.Button.Attribute("Content")?.Value is { } c && c.StartsWith("{loc:Localize ", StringComparison.Ordinal)
                        && !c.StartsWith("{loc:Localize Keys_", StringComparison.Ordinal))
            .Select(x => $"{x.File}: {x.Button.Attribute("Content")!.Value}");
        var wordsInCode = new System.Text.RegularExpressions.Regex(@"new Button\s*\{[^}]*\bContent = (Tr\.|Fmt\()|\b\w+\.Content = (Tr\.|Fmt\()");
        var inCode = Directory.GetFiles(Path.Combine(src, "Fili.Peguwire.GUI"), "*.cs", SearchOption.AllDirectories).Where(f => !Built(f))
            .SelectMany(f => wordsInCode.Matches(File.ReadAllText(f)).Select(m => $"{Path.GetFileName(f)}: {m.Value}"))
            .Where(s => !s.Contains("RadioButton", StringComparison.Ordinal));

        Assert.Empty(inViews.Concat(inCode));
    }

    [Fact]
    public void Every_icon_only_button_has_a_tooltip_and_an_accessible_name()
    {
        var views = Directory.GetFiles(Path.Combine(RepoRoot(), "src"), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
        var iconButtons = views
            .SelectMany(f => XDocument.Load(f).Descendants(Avalonia + "Button").Select(b => (File: Path.GetFileName(f), Button: b)))
            .Where(x => x.Button.Elements().Count(e => !e.Name.LocalName.Contains('.')) == 1
                        && x.Button.Elements().Single(e => !e.Name.LocalName.Contains('.')).Name == Avalonia + "PathIcon")
            .ToList();

        Assert.NotEmpty(iconButtons);
        var missing = iconButtons
            .Where(x => x.Button.Attribute("ToolTip.Tip") is null || x.Button.Attribute("AutomationProperties.Name") is null)
            .Select(x => $"{x.File}: {x.Button.Attribute("Command")?.Value ?? x.Button.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value}")
            .ToList();
        Assert.Empty(missing);
    }
}
