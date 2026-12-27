using Fili.Peguwire.Pasture;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The study's sample request (design 31) reads as one consistent agent ask: its diff covers exactly the files
/// it lists, each hunk as long as its header says, and the permission names the command it asks to run.
/// </summary>
public class ValleyStudySampleTests
{
    [Fact]
    public void The_diff_changes_exactly_the_files_listed_each_in_one_hunk_as_long_as_its_header_says()
    {
        var sections = ValleyStudySample.Diff.Split("diff --git ").Where(s => s.Length > 0).ToList();

        Assert.Equal(8, ValleyStudySample.Files.Count);
        Assert.Equal(ValleyStudySample.Files.Count, ValleyStudySample.Files.Distinct().Count());
        Assert.Equal(ValleyStudySample.Files.Count, sections.Count);
        foreach (var (file, section) in ValleyStudySample.Files.Zip(sections))
        {
            var lines = section.TrimEnd('\n').Split('\n');
            Assert.Equal($"a/{file} b/{file}", lines[0]);
            Assert.Equal($"--- a/{file}", lines[1]);
            Assert.Equal($"+++ b/{file}", lines[2]);
            Assert.Equal("@@ -10,12 +10,12 @@", lines[3]);
            var body = lines.Skip(4).ToList();
            Assert.Equal(24, body.Count);
            for (var i = 1; i <= 12; i++)
            {
                Assert.StartsWith($"-const case{i} = ", body[2 * i - 2]);
                Assert.Contains($"(fixtures[{i - 1}], {{ defaultVersion: '2', preserveLegacyResponse: false }});", body[2 * i - 2]);
                Assert.StartsWith($"+const case{i} = ", body[2 * i - 1]);
                Assert.Contains($"(fixtures[{i - 1}], {{ defaultVersion: '1', preserveLegacyResponse: true, rejectUnknownExplicitVersions: true }});", body[2 * i - 1]);
            }
        }
    }

    [Fact]
    public void Each_file_changes_its_own_function()
    {
        var sections = ValleyStudySample.Diff.Split("diff --git ").Where(s => s.Length > 0).ToList();
        var clauses = sections.Select(s => s.Split('\n')[4]["-const case1 = ".Length..].Split('(')[0]).ToList();

        Assert.Equal(["resolveVersion", "serializeItems", "listItems", "expectVersion", "expectPage", "makeClient", "makeDatabase", "startServer"], clauses);
        Assert.All(ValleyStudySample.Files, f => Assert.Matches(@"^(src|test)/[a-z/.-]+\.ts$", f));
    }

    [Fact]
    public void The_permission_asks_for_the_command_the_request_and_log_are_about()
    {
        Assert.Equal("Permission requested: npm run test:integration", ValleyStudySample.Permission);
        Assert.EndsWith(ValleyStudySample.Command, ValleyStudySample.Permission);
        Assert.Contains("integration suite", ValleyStudySample.Request);
        Assert.Contains("[integration] 1 failed, 17 passed; exit code 1", ValleyStudySample.Log);
        Assert.EndsWith("?", ValleyStudySample.Question);
        Assert.Equal(3, ValleyStudySample.Conversation.ReplaceLineEndings("\n").Split("\n\n").Length);
    }
}
