using System.Text.RegularExpressions;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Sizes, radii and fonts in views are tokens (Themes/Tokens.axaml, the theme's, or <c>TokenOf</c> in code),
/// never literals, so a density or a look changes in one place (repo rule). A radius of 0 is no look of its own.
/// </summary>
public partial class TokenTests
{
    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    [GeneratedRegex("""\b(FontSize|CornerRadius)="[1-9]|\bFontSize = \d|new CornerRadius\([1-9]|new FontFamily\("|FontFamily="[A-Z]""")]
    private static partial Regex Literal();

    [Fact]
    public void No_view_has_a_literal_font_size_radius_or_font()
    {
        var sep = Path.DirectorySeparatorChar;
        var found = Directory.GetFiles(Path.Combine(RepoRoot(), "src"), "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".axaml", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal))
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .Where(f => !f.EndsWith($"{sep}Tokens.axaml", StringComparison.Ordinal) && !f.EndsWith($"{sep}TokenOf.cs", StringComparison.Ordinal))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: f, Line: i + 1, Text: line)))
            .Where(x => Literal().IsMatch(x.Text) && !x.Text.TrimStart().StartsWith("//", StringComparison.Ordinal))
            .Select(x => $"{Path.GetFileName(x.File)}:{x.Line}: {x.Text.Trim()}")
            .ToList();

        Assert.Empty(found);
    }
}
