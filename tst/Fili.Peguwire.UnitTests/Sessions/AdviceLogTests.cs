using System.Text.Json.Nodes;
using Fili.Peguwire.Sessions;

namespace Fili.Peguwire.UnitTests;

/// <summary>This device's log of the advice it showed (design 28 §2–§3).</summary>
public sealed class AdviceLogTests : IDisposable
{
    static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(100_000_000_000);

    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-advice-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    string File(string core = "core1") => Path.Combine(_dir, "advice", $"{core}.json");

    static AdviceEntry E(long at, string session = "s1", string? acted = null, string advice = AdviceKinds.Stuck) => new()
    {
        Advice = advice, At = at, Agent = "claude", Session = session, Model = "opus",
        Facts = new AdviceFacts { Context = 40, Compactions = 2, SameFails = 3, Turns = 7, Cost = 0.25 },
        Acted = acted, ActedAt = acted is null ? null : at + 5,
        After = new Dictionary<string, long> { [AdviceEvents.TurnEnded] = at + 60_000 },
        Cleared = AdviceEvents.TurnEnded, ClearedAt = at + 60_000,
    };

    long Ago(double days) => (Now - TimeSpan.FromDays(days)).ToUnixTimeMilliseconds();

    [Fact]
    public void An_entry_reads_back_as_written()
    {
        var entry = E(Ago(1), acted: AdviceEvents.Opened);

        var back = AdviceEntry.Read(JsonNode.Parse(entry.ToJson().ToJsonString()));

        Assert.NotNull(back);
        Assert.Equal(entry with { After = back!.After }, back);
        Assert.Equal(entry.After, back.After);
    }

    [Theory]
    [InlineData("""{"at":5}""")]
    [InlineData("""{"advice":"stuck"}""")]
    [InlineData("""{"advice":"stuck","at":"soon"}""")]
    [InlineData("""[1]""")]
    public void What_is_not_an_entry_is_not_read(string json) => Assert.Null(AdviceEntry.Read(JsonNode.Parse(json)));

    [Fact]
    public void A_field_not_of_its_type_reads_as_not_there()
    {
        var e = AdviceEntry.Read(JsonNode.Parse("""{"advice":"stuck","at":5,"agent":7,"facts":{"ctx":"full","turns":3},"after":{"turnEnded":"x","apart":9}}"""))!;

        Assert.Null(e.Agent);
        Assert.Null(e.Facts.Context);
        Assert.Equal(3, e.Facts.Turns);
        Assert.Equal(new Dictionary<string, long> { ["apart"] = 9 }, e.After);
    }

    [Fact]
    public void An_entry_changed_later_replaces_itself_and_others_are_kept()
    {
        var first = E(Ago(2)) with { Cleared = null, ClearedAt = null };
        AdviceLog.Save(File(), [first, E(Ago(1), "s2")], Now);

        var kept = AdviceLog.Save(File(), [first with { Acted = AdviceEvents.Opened, ActedAt = 1 }], Now);

        Assert.Equal(2, kept.Count);
        Assert.Equal(AdviceEvents.Opened, kept[0].Acted);
        Assert.Equal("s2", kept[1].Session);
    }

    [Fact]
    public void Entries_past_180_days_or_beyond_the_newest_2000_go()
    {
        AdviceLog.Save(File(), [E(Ago(181)), E(Ago(179))], Now);
        Assert.Equal([Ago(179)], AdviceLog.Save(File(), [], Now).Select(e => e.At));

        var many = Enumerable.Range(0, AdviceLog.MaxEntries + 3).Select(i => E(Ago(10) + i)).ToList();
        var kept = AdviceLog.Save(File(), many, Now);

        // 2 004 in all: the oldest four go first, the one from 179 days ago among them.
        Assert.Equal(AdviceLog.MaxEntries, kept.Count);
        Assert.Equal(Ago(10) + 3, kept[0].At);
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_kept_aside_never_written_over()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File())!);
        System.IO.File.WriteAllText(File(), "{not json");

        AdviceLog.Save(File(), [E(Ago(1))], Now);

        Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(File())!, "core1.json.unreadable-*"));
        Assert.Single(AdviceLog.ReadAll(_dir, ["core1"]));
    }

    [Fact]
    public void Every_computer_s_log_is_read_with_its_core_id_and_clearing_deletes_them()
    {
        var log = new AdviceLog(_dir);
        AdviceLog.Save(File("core_a"), [E(Ago(1))], Now);
        AdviceLog.Save(File("core-b"), [E(Ago(2), "s2")], Now);

        var read = AdviceLog.ReadAll(_dir, ["core:a"]);

        Assert.Equal(["core-b/s2", "core:a/s1"], read.Select(r => $"{r.CoreId}/{r.Entry.Session}").Order(StringComparer.Ordinal));
        log.ClearAsync().GetAwaiter().GetResult();
        Assert.Empty(AdviceLog.ReadAll(_dir, ["core:a"]));
        Assert.Empty(AdviceLog.ReadAll(null, []));
    }

    [Fact]
    public async Task Saving_writes_each_entry_to_its_computer_s_file()
    {
        var log = new AdviceLog(_dir);

        await log.SaveAsync([("core1", E(Ago(1))), ("core2", E(Ago(1), "s2")), ("core1", E(Ago(3), "s3"))], Now);

        Assert.Equal(["core1/s1", "core1/s3", "core2/s2"], AdviceLog.ReadAll(_dir, ["core1", "core2"])
            .Select(r => $"{r.CoreId}/{r.Entry.Session}").Order(StringComparer.Ordinal));
        await new AdviceLog(null).SaveAsync([("core1", E(1))], Now); // a page keeps no files: nothing, and no error
    }
}
