using System.Text.Json;
using System.Text.Json.Nodes;
using Fili.Peguwire.Sessions;

namespace Fili.Peguwire.UnitTests;

/// <summary>This device's copy of every agent session the computers' history documents showed (design 22 step 5, D14).</summary>
public sealed class HistoryArchiveTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-history-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    static JsonArray Entries(string json) => (JsonArray)JsonNode.Parse(json)!;

    static string Sessions(JsonArray entries) =>
        string.Join(",", entries.Select(e => $"{e!["session"]}@{e["end"]}/{e["turns"]}"));

    [Fact]
    public void Every_archived_session_is_read_back_with_its_computer_and_a_file_that_cannot_be_read_is_skipped()
    {
        // A core id with characters a file name cannot hold is still told by its own id.
        HistoryArchive.Save(Path.Combine(_dir, "history", "core_a.json"), Entries("""[{"agent":"claude","session":"a","end":10}]"""));
        HistoryArchive.Save(Path.Combine(_dir, "history", "core-b.json"), Entries("""[{"agent":"codex","session":"b","end":20},{"agent":7}]"""));
        File.WriteAllText(Path.Combine(_dir, "history", "broken.json"), "{not json");

        var read = HistoryArchive.ReadAll(_dir, ["core:a"]);

        Assert.Equal(["core-b/codex/b", "core:a/claude/a"], read.Select(e => $"{e.CoreId}/{e.Entry.Agent}/{e.Entry.Session}").Order(StringComparer.Ordinal));
        Assert.Empty(HistoryArchive.ReadAll(Path.Combine(_dir, "none"), []));
        Assert.Empty(HistoryArchive.ReadAll(null, []));
    }

    [Fact]
    public void Sessions_rotated_out_of_the_document_stay_in_the_archive()
    {
        var archived = Entries("""[{"agent":"claude","session":"old","end":10,"turns":3}]""");
        var document = Entries("""[{"agent":"claude","session":"new","end":20,"turns":1}]""");

        Assert.Equal("old@10/3,new@20/1", Sessions(HistoryArchive.Merge(archived, document)));
    }

    [Fact]
    public void A_session_seen_again_takes_its_latest_numbers_and_keeps_unknown_fields()
    {
        var archived = Entries("""[{"agent":"claude","session":"s","end":10,"turns":1}]""");
        var document = Entries("""[{"agent":"claude","session":"s","end":30,"turns":4,"outcome":{"tests":2}}]""");

        var merged = HistoryArchive.Merge(archived, document);

        Assert.Equal("s@30/4", Sessions(merged));
        Assert.Equal(2, merged[0]!["outcome"]!["tests"]!.GetValue<int>());
    }

    [Fact]
    public void An_older_copy_never_replaces_a_newer_one()
    {
        var archived = Entries("""[{"agent":"claude","session":"s","end":30,"turns":4}]""");
        var stale = Entries("""[{"agent":"claude","session":"s","end":10,"turns":1}]""");

        Assert.Equal("s@30/4", Sessions(HistoryArchive.Merge(archived, stale)));
    }

    [Fact]
    public void A_session_the_document_began_again_after_rotating_it_out_never_replaces_the_fuller_copy()
    {
        // Rotated out of the document, then resumed: the reporter starts a new entry, later, from nothing.
        var archived = Entries("""[{"agent":"claude","session":"s","start":10,"end":90,"turns":40,"firstCtx":21000}]""");
        var rebuilt = Entries("""[{"agent":"claude","session":"s","start":500,"end":520,"turns":2}]""");

        var merged = HistoryArchive.Merge(archived, rebuilt);

        Assert.Equal("s@90/40,s@520/2", Sessions(merged));
        Assert.Equal(21000, merged[0]!["firstCtx"]!.GetValue<int>());
        // The rebuilt one goes on updating in place.
        Assert.Equal("s@90/40,s@700/5", Sessions(HistoryArchive.Merge(merged,
            Entries("""[{"agent":"claude","session":"s","start":500,"end":700,"turns":5}]"""))));
    }

    [Fact]
    public void The_same_session_id_of_another_agent_is_another_session_and_entries_without_ids_are_left_out()
    {
        var merged = HistoryArchive.Merge([], Entries("""
            [{"agent":"claude","session":"s","end":1},{"agent":"codex","session":"s","end":2},
             {"agent":"claude","end":3},{"session":"x","end":4},"junk"]
            """));

        Assert.Equal(["claude", "codex"], merged.Select(e => e!["agent"]!.GetValue<string>()));
    }

    [Fact]
    public void The_file_grows_by_merging_and_a_second_window_merges_into_the_same_file()
    {
        var file = Path.Combine(_dir, "history", "core-1.json");

        Assert.Equal(1, HistoryArchive.Save(file, Entries("""[{"agent":"claude","session":"a","end":1}]""")).Count);
        Assert.Equal(2, HistoryArchive.Save(file, Entries("""[{"agent":"claude","session":"b","end":2}]""")).Count);
        // Two windows at once (one process per core, one settings folder): both sessions land.
        Parallel.For(0, 8, i => HistoryArchive.Save(file, Entries($$"""[{"agent":"claude","session":"p{{i}}","end":{{10 + i}}}]""")));

        var saved = JsonNode.Parse(File.ReadAllText(file))!;
        Assert.Equal(1, saved["v"]!.GetValue<int>());
        Assert.Equal(10, saved["entries"]!.AsArray().Count);
    }

    [Fact]
    public void A_file_that_is_not_an_archive_is_kept_aside_never_written_over()
    {
        var file = Path.Combine(_dir, "history", "core-1.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "not json");

        Assert.Equal(1, HistoryArchive.Save(file, Entries("""[{"agent":"claude","session":"a","end":1}]""")).Count);

        var aside = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(file)!, "core-1.json.unreadable-*"));
        Assert.Equal("not json", File.ReadAllText(aside));
    }

    [Theory]
    [InlineData("""{"v":1,"entries":[{"agent":"claude","session":"s"}]}""", 1)]
    [InlineData("""{"v":2,"entries":[{"agent":"claude","session":"s"}]}""", -1)] // a newer build's: not read
    [InlineData("""{"v":1}""", -1)]
    [InlineData("""null""", -1)]
    [InlineData("""[1]""", -1)]
    public void Only_a_history_this_build_reads_is_copied(string json, int count) =>
        Assert.Equal(count, HistoryArchive.Entries(JsonDocument.Parse(json).RootElement)?.Count ?? -1);
}
