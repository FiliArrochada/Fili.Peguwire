using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fili.Peguwire.Sessions;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.UnitTests.Agents;

/// <summary>
/// The formats the reporter writes and the app reads, through the same types (<c>Fili.Peguwire.Agents</c>):
/// the bytes stay as published, and one bad field never costs a record or a history entry.
/// </summary>
public class AgentContractTests
{
    static string Label(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void A_record_is_written_as_published_every_field_its_frozen_name()
    {
        var record = new AgentRecord
        {
            Seq = 3, At = 1_700, Agent = "claude", Session = "s-1", Model = "opus",
            Ctx = new ContextUse(18_000, 200_000, 9.0) { CacheRead = 16_000, CacheWrite = 1_500, Out = 300, Over200k = false },
            Tokens = new TokenCounts(1, 2, 3, 4), Cost = 0.25, TurnStartCost = 0.1, TurnCost = 0.15, Turns = 2,
            FromStart = true, Origin = Origins.Handoff, From = "claude:s-0", Began = 1_000, Project = "0123456789abcdef", BaseCtx = 18_000, TurnStart = 1_500,
            Premium = 1.5, Compactions = 1, LastCompact = 1_200, Limits = [new UsageLimit("5h", 300, 62.5, 9_000)], RateLimitedAt = 1_600, Tree = "fedcba9876543210", SameFails = 3,
            Cache = new PromptCache { Warm = true, Ttl = 60, ExpiresAt = 2_000, Requests = 14, Misses = 2, HitRatio = 0.91, Writes = 352_000, Recache = 45_000 },
        };

        Assert.Equal(
            """{"v":1,"seq":3,"at":1700,"agent":"claude","session":"s-1","model":"opus","ctx":{"used":18000,"size":200000,"pct":9,"cacheRead":16000,"cacheWrite":1500,"out":300,"over200k":false},"tokens":{"in":1,"out":2,"cacheRead":3,"cacheWrite":4},"cost":0.25,"turnStartCost":0.1,"turnCost":0.15,"turns":2,"fromStart":true,"origin":"handoff","from":"claude:s-0","began":1000,"project":"0123456789abcdef","baseCtx":18000,"turnStart":1500,"premium":1.5,"compactions":1,"lastCompact":1200,"limits":[{"name":"5h","minutes":300,"pct":62.5,"resetsAt":9000}],"rateLimitedAt":1600,"tree":"fedcba9876543210","sameFails":3,"cache":{"warm":true,"ttl":60,"expiresAt":2000,"requests":14,"misses":2,"hitRatio":0.91,"writes":352000,"recache":45000}}""",
            Encoding.UTF8.GetString(Convert.FromBase64String(record.ToLabel())));
    }

    [Fact]
    public void A_field_not_of_its_type_is_not_reported_and_the_rest_of_the_record_is_read()
    {
        var r = AgentReport.Parse(Label("""{"v":1,"agent":"claude","turns":"many","ctx":7,"tokens":{"in":"x","out":5},"limits":[1,{"name":"5h","pct":50},"7d"],"model":3,"fromStart":"yes","compactions":2}"""))!;

        Assert.Equal((0, (long?)null, (long?)null, (long?)5, (string?)null, 2), (r.Turns, r.ContextUsed, r.TokensIn, r.TokensOut, r.Model, r.Compactions));
        Assert.Equal("5h", Assert.Single(r.Limits).Name);
    }

    [Fact]
    public void A_bad_field_of_many_tokens_is_passed_over_whole_and_the_next_field_still_read()
    {
        // Each bad value is an object or array, so reading past it takes more than one token.
        var r = AgentRecord.FromLabel(Label("""
            {"v":1,"agent":"claude","model":{"name":["opus"]},"session":"s-1","seq":[1,2],"at":5,"turns":{"n":1},"compactions":3,
             "cost":{"usd":1},"premium":2.5,"fromStart":[true],"origin":"startup","ctx":[1,2],"tree":"t1",
             "baseCtx":{"a":1},"began":9,"sameFails":[3],"lastCompact":7,
             "limits":[[1,2],{"name":"5h","minutes":[300],"pct":50},{"name":"7d","pct":"x","resetsAt":{"t":1}}],"rateLimitedAt":4}
            """))!;

        Assert.Equal(((string?)null, "s-1", 0L, 5L, 0, 3), (r.Model, r.Session, r.Seq, r.At, r.Turns, r.Compactions));
        Assert.Equal(((double?)null, (double?)2.5, (bool?)null, "startup", (ContextUse?)null, "t1"), (r.Cost, r.Premium, r.FromStart, r.Origin, r.Ctx, r.Tree));
        Assert.Equal(((long?)null, (long?)9, (int?)null, (long?)7, (long?)4), (r.BaseCtx, r.Began, r.SameFails, r.LastCompact, r.RateLimitedAt));
        Assert.Equal([new UsageLimit("5h", null, 50, null), new UsageLimit("7d", null, null, null)], r.Limits);
    }

    [Fact]
    public void A_number_out_of_its_range_is_not_reported()
    {
        var r = AgentRecord.FromLabel(Label("""
            {"v":1,"agent":"codex","seq":1e30,"turns":3000000000,"compactions":2.5,"began":1.5,"sameFails":4,"cost":1e400,"premium":-0.5,"at":-7,
             "limits":{"name":"5h"},"cache":{"ttl":99999999999,"warm":"yes","hitRatio":0.5}}
            """))!;

        Assert.Equal((0L, 0, 0, (long?)null, (int?)4, -7L), (r.Seq, r.Turns, r.Compactions, r.Began, r.SameFails, r.At));
        Assert.Equal(((double?)null, (double?)-0.5), (r.Cost, r.Premium));   // a cost too big to hold is none, not infinity
        Assert.Null(r.Limits);                                                 // not a list
        Assert.Equal(((int?)null, (bool?)null, (double?)0.5), (r.Cache!.Ttl, r.Cache.Warm, r.Cache.HitRatio));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("not base64!")]
    public void Something_that_is_not_a_label_reads_as_no_record(string? value) => Assert.Null(AgentRecord.FromLabel(value));

    [Fact]
    public void Only_a_version_1_record_that_names_its_agent_is_read()
    {
        Assert.Null(AgentRecord.FromLabel(Label("""{"v":2,"agent":"claude"}""")));
        Assert.Null(AgentRecord.FromLabel(Label("""{"v":1,"agent":""}""")));
        Assert.Null(AgentRecord.FromLabel(Label("""{"v":1}""")));
        Assert.Null(AgentRecord.FromLabel(Label("""[1]""")));
        Assert.Equal("claude", AgentRecord.FromLabel(" " + Label("""{"v":1,"agent":"claude"}""") + "\n")!.Agent);   // as a label may come back
    }

    [Fact]
    public void A_history_entry_with_a_bad_field_is_still_archived_and_measured()
    {
        var entries = JsonNode.Parse("""[{"agent":"claude","session":"s-1","start":1,"end":5,"firstCtx":52000,"cost":"x","tokens":5,"models":[1],"turns":"n"}]""")!.AsArray();

        Assert.Single(HistoryArchive.Merge([], entries));
        Assert.Equal(52_000, FreshSizes.Measure(entries)["claude"]);
    }

    [Fact]
    public void The_writer_still_leaves_a_document_it_cannot_read_whole_alone()
    {
        // Tolerant per field, but an entry that is no object at all is not something to write back over.
        Assert.Null(HistoryDocument.Read(JsonDocument.Parse("""{"v":1,"entries":[3]}""").RootElement));
    }

    [Theory]
    [InlineData("claude", "s-1", "claude:s-1")]
    [InlineData("claude", "a:b", null)]        // would not read back
    [InlineData("claude", "two words", null)]
    [InlineData("claude", null, null)]
    [InlineData("", "s-1", null)]
    public void A_session_reference_holds_two_plain_ids_and_reads_back(string? agent, string? session, string? expected)
    {
        Assert.Equal(expected, SessionRef.Format(agent, session));
        if (expected is not null)
            Assert.Equal((agent!, session!), SessionRef.Parse(expected));
    }
}
