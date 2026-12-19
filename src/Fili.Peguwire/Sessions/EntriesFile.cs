using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fili.Peguwire.Sessions;

/// <summary>
/// A file of entries, <c>{"v":1,"entries":[…]}</c>, one per computer, that several windows share: the history
/// archive (<see cref="HistoryArchive"/>) and the advice log (<see cref="AdviceLog"/>). Written under an exclusive
/// open, waited for while another window holds it; a file that cannot be read as entries is kept aside, never
/// written over.
/// </summary>
internal static class EntriesFile
{
    /// <summary>
    /// Every file's entries in <paramref name="folder"/>, each with its computer's core id. <paramref name="coreIds"/>
    /// are the computers known, so a file is told by its own core id; a file of none of them keeps its file name.
    /// A file being written is waited for briefly, then skipped; one that cannot be read is skipped.
    /// </summary>
    internal static IReadOnlyList<(string CoreId, JsonArray Entries)> ReadAll(string? folder, IEnumerable<string> coreIds)
    {
        if (folder is null || !Directory.Exists(folder))
            return [];
        var byFile = coreIds.Distinct().ToDictionary(HistoryArchive.FileName, id => id, StringComparer.OrdinalIgnoreCase);
        var all = new List<(string, JsonArray)>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            var coreId = byFile.GetValueOrDefault(Path.GetFileName(file)) ?? Path.GetFileNameWithoutExtension(file);
            for (var attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                    if (JsonNode.Parse(f)?["entries"] is JsonArray entries)
                        all.Add((coreId, entries));
                    break;
                }
                catch (IOException) when (attempt < 9)
                {
                    Thread.Sleep(25); // a window is writing this file
                }
                catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
                {
                    break;
                }
            }
        }
        return all;
    }

    /// <summary>
    /// Replaces <paramref name="file"/>'s entries with <paramref name="merge"/> of them (none for a new file), under
    /// an exclusive open, and gives back a copy of what it wrote. A file that cannot be read as entries is moved
    /// aside and the merge starts from none.
    /// </summary>
    internal static JsonArray Save(string file, Func<JsonArray, JsonArray> merge)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var f = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                var entries = new JsonArray();
                if (f.Length > 0)
                {
                    try
                    {
                        entries = JsonNode.Parse(f)?["entries"] as JsonArray ?? throw new JsonException("no entries");
                    }
                    catch (JsonException)
                    {
                        f.Dispose();
                        File.Move(file, $"{file}.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}");
                        continue;
                    }
                }
                var merged = merge(entries);
                f.SetLength(0);
                f.Position = 0;
                var copy = (JsonArray)merged.DeepClone(); // the document takes merged as its child
                JsonSerializer.Serialize(f, new JsonObject { ["v"] = 1, ["entries"] = merged });
                return copy;
            }
            catch (IOException) when (attempt < 20)
            {
                Thread.Sleep(25); // another window is writing the same file
            }
        }
    }
}
