using System.Text.RegularExpressions;

namespace Fili.Peguwire.UnitTests.Build;

/// <summary>
/// An app-data folder is asked for even before it exists. Without
/// <see cref="Environment.SpecialFolderOption.DoNotVerify"/>, .NET answers "" on Linux for a home with no
/// <c>~/.config</c> or <c>~/.local/share</c> yet (a new account, a container), and the settings went to a
/// relative path (seen 2026-12-14: "Access to the path '/Peguwire' is denied").
/// </summary>
public sealed partial class AppFolderTests
{
    [GeneratedRegex(@"GetFolderPath\(\s*Environment\.SpecialFolder\.(Local)?ApplicationData\s*\)")]
    private static partial Regex Unverified();

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    [Fact]
    public void Every_app_data_folder_is_asked_for_without_checking_it_exists()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var found = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => Unverified().IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(src, f))
            .ToList();
        Assert.Empty(found);
    }
}
