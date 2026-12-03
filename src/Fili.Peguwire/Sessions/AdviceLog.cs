using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Sessions;

/// <summary>The advice this device logs (design 28 §2); the words are frozen once published.</summary>
public static class AdviceKinds
{
    /// <summary>The *Start fresh* cue (design 22 D21).</summary>
    public const string Fresh = "fresh";

    /// <summary>*May be stuck* (design 27, D28).</summary>
    public const string Stuck = "stuck";

    /// <summary>Two live agents in one working tree (design 26, D27).</summary>
    public const string SharedTree = "sharedTree";

    /// <summary>Every one, in the order the *Advice* tab lists them.</summary>
    public static readonly IReadOnlyList<string> All = [Fresh, Stuck, SharedTree];
}

/// <summary>What followed a piece of advice, and why it stopped showing (design 28 §2); frozen once published.</summary>
public static class AdviceEvents
{
    /// <summary>The agent's turn ended (it left *working*).</summary>
    public const string TurnEnded = "turnEnded";

    /// <summary>The terminal ended, or its agent stopped reporting.</summary>
    public const string SessionEnded = "sessionEnded";

    /// <summary>Another session began in that terminal.</summary>
    public const string NewSession = "newSession";

    /// <summary>The agents sharing a working tree no longer do.</summary>
    public const string Apart = "apart";

    /// <summary>Why only: a turn began (the *Start fresh* cue is not offered while the agent works).</summary>
    public const string Working = "working";

    /// <summary>Why only: it stopped showing for none of the others (the numbers it fired on changed).</summary>
    public const string Gone = "gone";

    /// <summary>What the person did: started the agent fresh, and its handoff arrived.</summary>
    public const string StartedFresh = "startedFresh";

    /// <summary>What the person did: opened that terminal in a pane.</summary>
    public const string Opened = "opened";
}

/// <summary>
/// The numbers a piece of advice fired on, as the agent last reported them (design 28 §2): numbers only.
/// <see cref="Turns"/>, <see cref="Cost"/> and <see cref="Compactions"/> are the session's own so far, so
/// what came after is the archived session's totals less these.
/// </summary>
public sealed record AdviceFacts
{
    /// <summary>How full the context was, 0–100, rounded; null when not reported.</summary>
    public int? Context { get; init; }

    public int Compactions { get; init; }

    public int SameFails { get; init; }

    /// <summary>How many other live agents shared its working tree.</summary>
    public int Shared { get; init; }

    /// <summary>It and one of those were working at once.</summary>
    public bool BothWorking { get; init; }

    public int Turns { get; init; }

    public double? Cost { get; init; }
}

/// <summary>
/// One piece of advice as this device first showed it, what the person did through Peguwire, and what followed
/// (design 28 §2). Numbers and ids only: never a prompt, a path, a title or the failing call. Its identity is
/// <see cref="Advice"/>, <see cref="Agent"/>, <see cref="Session"/> and <see cref="At"/>.
/// </summary>
public sealed record AdviceEntry
{
    public required string Advice { get; init; }

    /// <summary>When it was first shown, Unix ms, this device's clock.</summary>
    public long At { get; init; }

    public string? Agent { get; init; }
    public string? Session { get; init; }
    public string? Model { get; init; }

    public AdviceFacts Facts { get; init; } = new();

    /// <summary><see cref="AdviceEvents.StartedFresh"/> or <see cref="AdviceEvents.Opened"/>; null: nothing through Peguwire.</summary>
    public string? Acted { get; init; }

    public long? ActedAt { get; init; }

    /// <summary>What followed (<see cref="AdviceEvents"/>), each the first time it happened, Unix ms.</summary>
    public IReadOnlyDictionary<string, long> After { get; init; } = new Dictionary<string, long>();

    /// <summary>Why it first stopped showing (<see cref="AdviceEvents"/>); null while it shows, or it was not seen stop.</summary>
    public string? Cleared { get; init; }

    public long? ClearedAt { get; init; }

    internal (string, string?, string?, long) Identity => (Advice, Agent, Session, At);

    /// <summary>The entry as stored.</summary>
    public JsonObject ToJson()
    {
        var facts = new JsonObject();
        if (Facts.Context is { } ctx)
            facts["ctx"] = ctx;
        facts["compactions"] = Facts.Compactions;
        if (Facts.SameFails > 0)
            facts["sameFails"] = Facts.SameFails;
        if (Facts.Shared > 0)
        {
            facts["shared"] = Facts.Shared;
            facts["bothWorking"] = Facts.BothWorking;
        }
        facts["turns"] = Facts.Turns;
        if (Facts.Cost is { } cost)
            facts["cost"] = cost;
        var o = new JsonObject { ["advice"] = Advice, ["at"] = At };
        if (Agent is not null)
            o["agent"] = Agent;
        if (Session is not null)
            o["session"] = Session;
        if (Model is not null)
            o["model"] = Model;
        o["facts"] = facts;
        if (Acted is not null)
            o["acted"] = new JsonObject { ["how"] = Acted, ["at"] = ActedAt };
        if (After.Count > 0)
            o["after"] = new JsonObject(After.OrderBy(a => a.Value).Select(a => KeyValuePair.Create(a.Key, (JsonNode?)JsonValue.Create(a.Value))));
        if (Cleared is not null)
            o["cleared"] = new JsonObject { ["why"] = Cleared, ["at"] = ClearedAt };
        return o;
    }

    /// <summary>An entry as stored; null when it is not one (no advice, no time). A field not of its type reads as not there.</summary>
    public static AdviceEntry? Read(JsonNode? node)
    {
        if (node is not JsonObject o || Text(o["advice"]) is not { Length: > 0 } advice || Long(o["at"]) is not { } at)
            return null;
        var f = o["facts"] as JsonObject;
        var after = new Dictionary<string, long>(StringComparer.Ordinal);
        if (o["after"] is JsonObject a)
            foreach (var (what, when) in a)
                if (Long(when) is { } ms)
                    after[what] = ms;
        return new AdviceEntry
        {
            Advice = advice,
            At = at,
            Agent = Text(o["agent"]),
            Session = Text(o["session"]),
            Model = Text(o["model"]),
            Facts = new AdviceFacts
            {
                Context = (int?)Long(f?["ctx"]),
                Compactions = (int)(Long(f?["compactions"]) ?? 0),
                SameFails = (int)(Long(f?["sameFails"]) ?? 0),
                Shared = (int)(Long(f?["shared"]) ?? 0),
                BothWorking = f?["bothWorking"] is JsonValue b && b.TryGetValue(out bool both) && both,
                Turns = (int)(Long(f?["turns"]) ?? 0),
                Cost = Number(f?["cost"]),
            },
            Acted = Text(o["acted"]?["how"]),
            ActedAt = Long(o["acted"]?["at"]),
            After = after,
            Cleared = Text(o["cleared"]?["why"]),
            ClearedAt = Long(o["cleared"]?["at"]),
        };

        static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) ? s : null;

        static double? Number(JsonNode? n) => n is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.GetValue<double>() is var d && double.IsFinite(d) ? d : null;

        static long? Long(JsonNode? n) => Number(n) is { } d && d >= 0 && d < 1e15 ? (long)d : null;
    }
}

/// <summary>
/// This device's log of the advice it showed (design 28, D29): one file per computer
/// (<c>advice/&lt;core id&gt;.json</c> beside the settings), written whole under an exclusive open, as the
/// history archive is, so several windows can share it. Kept <see cref="KeepFor"/> or <see cref="MaxEntries"/>
/// entries, whichever is less, the oldest going first. Nothing leaves the device.
/// </summary>
public sealed class AdviceLog
{
    /// <summary>The most entries kept per computer.</summary>
    public const int MaxEntries = 2000;

    /// <summary>How long an entry is kept.</summary>
    public static readonly TimeSpan KeepFor = TimeSpan.FromDays(180);

    readonly string? _folder;
    readonly ILogger _logger;
    readonly SemaphoreSlim _gate = new(1, 1);

    /// <param name="settingsFolder">Where the settings are; null where this device keeps no files: nothing is logged.</param>
    public AdviceLog(string? settingsFolder, ILogger? logger = null)
    {
        _folder = Folder(settingsFolder);
        _logger = logger ?? NullLogger.Instance;
    }

    static string? Folder(string? settingsFolder) => settingsFolder is null ? null : Path.Combine(settingsFolder, "advice");

    /// <summary>Adds or updates <paramref name="changed"/>, each in its computer's file, off the caller's thread.</summary>
    public Task SaveAsync(IReadOnlyList<(string CoreId, AdviceEntry Entry)> changed, DateTimeOffset now)
    {
        if (_folder is null || changed.Count == 0)
            return Task.CompletedTask;
        return Task.Run(async () =>
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                foreach (var core in changed.GroupBy(c => c.CoreId))
                    Save(Path.Combine(_folder, HistoryArchive.FileName(core.Key)), core.Select(c => c.Entry), now);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _logger.LogDebug("Advice not logged: {Message}", e.Message);
            }
            finally
            {
                _gate.Release();
            }
        });
    }

    /// <summary>Deletes every computer's log on this device (*Settings › Agents › Clear the advice log*).</summary>
    public async Task ClearAsync()
    {
        if (_folder is null)
            return;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Directory.Exists(_folder))
                foreach (var file in Directory.EnumerateFiles(_folder, "*.json"))
                    File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogDebug("Advice log not cleared: {Message}", e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Merges <paramref name="changed"/> into <paramref name="file"/> (an entry with the same identity is replaced),
    /// drops what is past keeping, and gives back what it holds. A file that cannot be read as a log is kept
    /// aside, never written over.
    /// </summary>
    internal static IReadOnlyList<AdviceEntry> Save(string file, IEnumerable<AdviceEntry> changed, DateTimeOffset now)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var f = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                var kept = new List<AdviceEntry>();
                if (f.Length > 0)
                {
                    try
                    {
                        var entries = JsonNode.Parse(f)?["entries"] as JsonArray ?? throw new JsonException("no entries");
                        kept.AddRange(entries.Select(AdviceEntry.Read).OfType<AdviceEntry>());
                    }
                    catch (JsonException)
                    {
                        f.Dispose();
                        File.Move(file, $"{file}.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}");
                        continue;
                    }
                }
                var byIdentity = kept.ToDictionary(e => e.Identity);
                foreach (var e in changed)
                    byIdentity[e.Identity] = e;
                var since = (now - KeepFor).ToUnixTimeMilliseconds();
                var result = byIdentity.Values.Where(e => e.At >= since).OrderBy(e => e.At).ToList();
                if (result.Count > MaxEntries)
                    result = result[^MaxEntries..];
                f.SetLength(0);
                f.Position = 0;
                JsonSerializer.Serialize(f, new JsonObject { ["v"] = 1, ["entries"] = new JsonArray([.. result.Select(e => (JsonNode)e.ToJson())]) });
                return result;
            }
            catch (IOException) when (attempt < 20)
            {
                Thread.Sleep(25); // another window is writing the same computer's log
            }
        }
    }

    /// <summary>
    /// Every logged entry on this device, each with its computer's core id (<see cref="HistoryArchive.ReadAll"/>'s
    /// rule: a file of none of <paramref name="coreIds"/> keeps its file name). One that cannot be read is skipped.
    /// </summary>
    public static IReadOnlyList<(string CoreId, AdviceEntry Entry)> ReadAll(string? settingsFolder, IEnumerable<string> coreIds)
    {
        var folder = Folder(settingsFolder);
        if (folder is null || !Directory.Exists(folder))
            return [];
        var byFile = coreIds.Distinct().ToDictionary(HistoryArchive.FileName, id => id, StringComparer.OrdinalIgnoreCase);
        var all = new List<(string, AdviceEntry)>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            var coreId = byFile.GetValueOrDefault(Path.GetFileName(file)) ?? Path.GetFileNameWithoutExtension(file);
            for (var attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                    if (JsonNode.Parse(f)?["entries"] is JsonArray entries)
                        all.AddRange(entries.Select(AdviceEntry.Read).OfType<AdviceEntry>().Select(e => (coreId, e)));
                    break;
                }
                catch (IOException) when (attempt < 9)
                {
                    Thread.Sleep(25); // a window is writing this computer's log
                }
                catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
                {
                    break;
                }
            }
        }
        return all;
    }
}
