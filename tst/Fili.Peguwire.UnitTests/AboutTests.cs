using System.Xml.Linq;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>About shows the licence and the notices of the build it is in, on every head.</summary>
public class AboutTests
{
    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    [Theory]
    [InlineData("Android")]
    [InlineData("iOS")]
    [InlineData("Browser")]
    public void A_single_view_head_embeds_the_licence_and_its_own_notices(string head)
    {
        var dir = Path.Combine(RepoRoot(), "src", $"Fili.Peguwire.{head}");
        var embedded = XDocument.Load(Path.Combine(dir, $"Fili.Peguwire.{head}.csproj"))
            .Descendants("EmbeddedResource")
            .ToDictionary(e => (string)e.Attribute("LogicalName")!, e => (string)e.Attribute("Include")!);

        Assert.Equal(@"..\..\LICENSE", embedded[AboutView.ResourcePrefix + AboutView.LicenceFile]);
        Assert.Equal(AboutView.NoticesFile, embedded[AboutView.ResourcePrefix + AboutView.NoticesFile]);
        Assert.Contains($"for the {head} head", File.ReadAllText(Path.Combine(dir, AboutView.NoticesFile)));
    }

    [Fact]
    public void A_file_neither_beside_the_executable_nor_embedded_is_missing() =>
        Assert.Null(AboutView.ReadShipped("no-such-file.txt"));
}
