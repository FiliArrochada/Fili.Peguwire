using System.Text.Json;
using System.Text.Json.Nodes;
using Fili.Peguwire.Connection;
using HerdrNet;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Sessions;

/// <summary>
/// Keeps every agent session the computers' history documents ever showed this device (design 22
/// step 5, D14): the reporter writes core document <see cref="Document"/> with no viewer running and
/// drops the oldest sessions to stay under the core's size limit, so this device copies each entry it
/// sees into a file per core (<c>history/&lt;core id&gt;.json</c> beside the settings) before it can go.
/// Read when a computer connects and whenever its document changes. Entries are kept as written
/// (numbers and ids only, fields of later builds included); this device never writes the document.
/// </summary>
public sealed class HistoryArchive
{
    /// <summary>The core document the reporter writes; frozen once published.</summary>
    public const string Document = "peguwire.history";

    readonly MachineRegistry _registry;
    readonly string? _folder;
    readonly ILogger _logger;
    readonly HashSet<Machine> _followed = [];
    readonly HashSet<TerminalMirror> _watched = new(ReferenceEqualityComparer.Instance);
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly FreshSizes _fresh;

    /// <param name="folder">Where the files go; null where this device keeps no files (a page): nothing is archived.</param>
    /// <param name="fresh">Told each core's fresh session sizes from its archive (design 22 D21); <see cref="FreshSizes.Shared"/> by default.</param>
    public HistoryArchive(MachineRegistry registry, string? folder, ILogger? logger = null, FreshSizes? fresh = null)
    {
        _registry = registry;
        _folder = folder is null ? null : Path.Combine(folder, "history");
        _logger = logger ?? NullLogger.Instance;
        _fresh = fresh ?? FreshSizes.Shared;
    }

    /// <summary>Follows every computer in the window, and those added later. UI thread.</summary>
    public void Start()
    {
        if (_folder is null)
            return;
        _registry.Changed += FollowAll;
        FollowAll();
    }

    void FollowAll()
    {
        foreach (var machine in _registry.All)
            if (_followed.Add(machine))
            {
                machine.Supervisor.StateChanged += s =>
                {
                    if (s.State == HerdrConnectionState.Connected)
                        Watch(machine);
                };
                Watch(machine);
            }
    }

    void Watch(Machine machine)
    {
        if (machine.Supervisor.Mirror is not { } mirror)
            return;
        lock (_watched)
            if (!_watched.Add(mirror))
                return;
        mirror.Changed += change =>
        {
            if (change.Kind == MirrorChangeKind.Reset
                || change is { Kind: MirrorChangeKind.DocumentChanged, Event: { } e } && e.AsDoc() is { Name: Document })
                _ = CopyAsync(machine);
        };
        _ = CopyAsync(machine);
    }

    /// <summary>Reads the computer's history document and adds what it holds to that core's file.</summary>
    async Task CopyAsync(Machine machine)
    {
        try
        {
            if (machine.Supervisor.Current is not { } core || core.Hello.Core.Id is not { Length: > 0 } coreId)
                return;
            var got = await core.Documents.GetAsync(Document).ConfigureAwait(false);
            var entries = Entries(got.Value) ?? new JsonArray();
            var file = FileFor(coreId);
            // An empty document still reads the archive: the sizes come from every session kept.
            if (entries.Count == 0 && !File.Exists(file))
                return;
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                var kept = Save(file, entries);
                _fresh.Set(coreId, kept);
                _logger.LogDebug("History: {Count} sessions kept for core {Core}", kept.Count, coreId);
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception e) when (e is HerdrException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _logger.LogDebug("History not copied: {Message}", e.Message);
        }
    }

    string FileFor(string coreId) =>
        Path.Combine(_folder!, string.Concat(coreId.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_')) + ".json");

    /// <summary>The entries of a history document this build reads (version 1), else null.</summary>
    internal static JsonArray? Entries(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object || JsonNode.Parse(value.GetRawText()) is not JsonObject doc
            || doc["v"]?.GetValueKind() != JsonValueKind.Number || doc["v"]!.GetValue<double>() != 1)
            return null;
        return doc["entries"] as JsonArray;
    }

    /// <summary>
    /// Merges <paramref name="incoming"/> into the archive file under an exclusive open (several windows
    /// share the folder), and gives back every session it holds. A file that cannot be read as an archive
    /// is kept aside, never written over.
    /// </summary>
    internal static JsonArray Save(string file, JsonArray incoming)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var f = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                var archived = new JsonArray();
                if (f.Length > 0)
                {
                    try
                    {
                        archived = JsonNode.Parse(f)?["entries"] as JsonArray ?? throw new JsonException("no entries");
                    }
                    catch (JsonException)
                    {
                        f.Dispose();
                        File.Move(file, $"{file}.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}");
                        continue;
                    }
                }
                var merged = Merge(archived, incoming);
                f.SetLength(0);
                f.Position = 0;
                var copy = (JsonArray)merged.DeepClone(); // the document takes merged as its child
                JsonSerializer.Serialize(f, new JsonObject { ["v"] = 1, ["entries"] = merged });
                return copy;
            }
            catch (IOException) when (attempt < 20)
            {
                Thread.Sleep(25); // another window is merging the same core's sessions
            }
        }
    }

    /// <summary>
    /// Every session in either, one entry each per lifetime in the document (by agent, session id and
    /// start): the one that ended later, so the archive follows the document; ordered by when each ended.
    /// A session the document dropped (rotation) and the reporter began again (a resume) starts a new
    /// entry there, with a later start: it is kept beside the first, never over it, so the fuller one is
    /// not lost (design 22d); readers add a session's entries up. An entry without both ids is left out.
    /// </summary>
    internal static JsonArray Merge(JsonArray archived, JsonArray incoming)
    {
        var byKey = new Dictionary<(string, string, double), JsonNode>();
        foreach (var entry in archived.Concat(incoming))
        {
            if (entry is not JsonObject o || Text(o, "agent") is not { } agent || Text(o, "session") is not { } session)
                continue;
            var key = (agent, session, Number(o, "start"));
            if (!byKey.TryGetValue(key, out var kept) || End(o) >= End((JsonObject)kept))
                byKey[key] = o;
        }
        return new JsonArray([.. byKey.Values.OrderBy(e => End((JsonObject)e)).Select(e => e.DeepClone())]);
    }

    static string? Text(JsonObject o, string name) =>
        o[name] is JsonValue v && v.GetValueKind() == JsonValueKind.String && v.GetValue<string>() is { Length: > 0 } s ? s : null;

    static double End(JsonObject o) => Number(o, "end");

    static double Number(JsonObject o, string name) =>
        o[name] is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? v.GetValue<double>() : 0;
}
