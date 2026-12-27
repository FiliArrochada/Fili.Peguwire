using System.Text;
using System.Text.Json;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.UnitTests.Agents;

/// <summary>
/// Edges of the agents' formats that the reporter meets first: the project salt, the origin words, a history
/// document with gaps and a usage-limit list of the wrong shape. The app reads them through the same types.
/// </summary>
public sealed class AgentFormatEdgesTests
{
    [Fact]
    public void Only_a_salt_of_its_own_length_is_read_and_a_missing_one_is_none()
    {
        using var folder = new TempFolder();
        var file = Path.Join(folder.Path, ProjectId.SaltFile);

        Assert.Null(ProjectId.ReadSalt(file));

        File.WriteAllBytes(file, new byte[ProjectId.SaltBytes - 1]);
        Assert.Null(ProjectId.ReadSalt(file));

        var salt = Enumerable.Range(1, ProjectId.SaltBytes).Select(i => (byte)i).ToArray();
        File.WriteAllBytes(file, salt);
        Assert.Equal(salt, ProjectId.ReadSalt(file));
    }

    [Theory]
    [InlineData(@"C:\Src\App", true, @"c:\src\app")]
    [InlineData("C:/Src/App/", true, @"c:\src\app")]
    [InlineData(@"C:\src\\", true, @"c:\src")]
    [InlineData(@"C:\", true, @"c:\")]                  // a drive's root keeps its separator
    [InlineData("C:/", true, @"c:\")]
    [InlineData(@"\\", true, @"\\")]                    // nothing left after trimming: kept as it was
    [InlineData("/src/App/", false, "/src/App")]
    [InlineData("/src//", false, "/src")]
    [InlineData(@"/src/A\b", false, @"/src/A\b")]       // elsewhere a backslash is a letter
    [InlineData("/", false, "/")]
    [InlineData("/data/x:/", false, "/data/x:")]        // a colon is a drive only on Windows
    public void A_folder_has_one_spelling_per_computer(string folder, bool windows, string normal) =>
        Assert.Equal(normal, ProjectId.Normal(folder, windows));

    [Fact]
    public void A_projects_id_is_the_first_16_lowercase_hex_digits_of_the_salted_hash_of_its_spelling()
    {
        var salt = Enumerable.Range(1, ProjectId.SaltBytes).Select(i => (byte)i).ToArray();
        var hash = System.Security.Cryptography.HMACSHA256.HashData(salt, Encoding.UTF8.GetBytes(@"c:\src\app"));

        Assert.Equal(Convert.ToHexStringLower(hash)[..16], ProjectId.Of("C:/Src/App/", salt, windows: true));
        Assert.Equal("project.salt", ProjectId.SaltFile);
    }

    [Fact]
    public void A_session_seen_from_its_first_moment_is_fresh_and_a_resumed_one_is_not()
    {
        Assert.True(Origins.Fresh("startup"));
        Assert.True(Origins.Fresh("clear"));
        Assert.True(Origins.Fresh(Origins.Handoff));
        Assert.False(Origins.Fresh("resume"));
        Assert.False(Origins.Fresh("compact"));
        Assert.False(Origins.Fresh(null));
        Assert.Equal(["clear", "compact", "fork", "resume", "startup"], Origins.Sources.Order());
    }

    [Fact]
    public void A_history_with_no_entries_or_an_empty_one_reads_as_the_entries_it_has()
    {
        var gaps = HistoryDocument.Read(JsonDocument.Parse("""{"v":1,"entries":[null,{"agent":"claude","session":"s-1","start":1,"end":2}]}""").RootElement)!;
        Assert.Equal("s-1", Assert.Single(gaps.Entries).Session);

        Assert.Empty(HistoryDocument.Read(JsonDocument.Parse("""{"v":1,"entries":null}""").RootElement)!.Entries);
    }

    [Fact]
    public void Usage_limits_that_are_not_a_list_are_not_reported_and_the_rest_is_read()
    {
        var label = Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"v":1,"agent":"claude","limits":{"name":"5h"},"turns":3}"""));

        var report = AgentReport.Parse(label)!;

        Assert.Empty(report.Limits);
        Assert.Equal(3, report.Turns);
    }
}
