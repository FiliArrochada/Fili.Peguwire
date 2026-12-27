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
