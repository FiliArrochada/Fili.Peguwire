using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Companion.Containment;

/// <summary>One agent version's self-test state on disk.</summary>
public sealed class SelfTestEntry
{
    public string Kind { get; set; } = "";
    public string Path { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string Version { get; set; } = "";
    public string Profile { get; set; } = "";
    public SelfTestState State { get; set; }

    /// <summary>When the state was last set, Unix ms.</summary>
    public long At { get; set; }

    /// <summary>While a run holds the version: until when, Unix ms (0 when none does).</summary>
    public long RunningUntil { get; set; }

    internal bool Is(AgentVersion v) =>
        Kind == v.Kind && Path == v.Path && Sha256 == v.Sha256 && Version == v.Version && Profile == v.Profile;
}

/// <summary>The file's shape: its version and the entries.</summary>
public sealed class SelfTestFile
{
    public int V { get; set; } = 1;
    public List<SelfTestEntry> Entries { get; set; } = [];
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, WriteIndented = true)]
[JsonSerializable(typeof(SelfTestFile))]
internal sealed partial class SelfTestJson : JsonSerializerContext;

/// <summary>
/// The self-test states of this computer's agent versions (09 § Containment), one JSON file shared by the
/// desktop's processes (one per core) and changed only under a file lock, so one self-test runs per version.
/// Ids, versions, hashes and states only. A file that does not read is treated as empty: every version
/// is then untested, the safe side (D46).
/// </summary>
public sealed class SelfTestBook(string file, TimeProvider? time = null)
{
    /// <summary>
    /// How long a started run holds its version against a second run, unless the run gives its own (longer than
    /// it can last, so a second process never takes a version from a run still going): past it, a run a crash
    /// cut short may start again.
    /// </summary>
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(3);

    readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>The version's state; <see cref="SelfTestState.Pending"/> when it was never seen.</summary>
    public SelfTestState StateOf(AgentVersion version) =>
        Locked(f => f.Entries.FirstOrDefault(e => e.Is(version))?.State ?? SelfTestState.Pending, write: false);

    /// <summary>Whether any version passed: without one, no agent needs starting to ask its version.</summary>
    public bool AnyPassed() => Locked(f => f.Entries.Any(e => e.State == SelfTestState.Passed), write: false);

    /// <summary>
    /// Starts a run if the version may be tested and no other run holds it (one self-test per version, across
    /// the desktop's processes): the state becomes <see cref="SelfTestState.Interrupted"/> at once, so an app
    /// that dies mid-test leaves it to run again once its lease (<paramref name="lease"/>, at least <see cref="Lease"/>) has passed. False when the version is
    /// decided (passed or failed) or another run holds it.
    /// </summary>
    public bool Begin(AgentVersion version, TimeSpan? lease = null) => Locked(f =>
    {
        var e = Entry(f, version);
        var now = _time.GetUtcNow().ToUnixTimeMilliseconds();
        if (!ContainmentSelfTest.MayRun(e.State) || e.RunningUntil > now)
            return false;
        Set(e, SelfTestState.Interrupted);
        e.RunningUntil = now + (long)(lease is { } l && l > Lease ? l : Lease).TotalMilliseconds;
        return true;
    }, write: true);

    /// <summary>
    /// A turn of the person's found the version's offered tools changed (its check failed at init): the version
    /// is failed from now on, whatever it was, and never takes the person's words again.
    /// </summary>
    public void Revoke(AgentVersion version) => Locked(f =>
    {
        Set(Entry(f, version), SelfTestState.Failed);
        return 0;
    }, write: true);

    /// <summary>Records a run's result (<see cref="ContainmentSelfTest.Judge"/>) and lets the version go.</summary>
    public void Finish(AgentVersion version, SelfTestState result) => Locked(f =>
    {
        var e = Entry(f, version);
        if (ContainmentSelfTest.MayRun(e.State))
            Set(e, result);
        e.RunningUntil = 0;
        return 0;
    }, write: true);

    /// <summary>The person put the test off for this version (D31 as amended by D46): it stays unused for their words.</summary>
    public SelfTestState Skip(AgentVersion version) => Locked(f =>
    {
        var e = Entry(f, version);
        Set(e, ContainmentSelfTest.Skip(e.State));
        return e.State;
    }, write: true);

    SelfTestEntry Entry(SelfTestFile f, AgentVersion v)
    {
        if (f.Entries.FirstOrDefault(e => e.Is(v)) is { } found)
            return found;
        var e = new SelfTestEntry { Kind = v.Kind, Path = v.Path, Sha256 = v.Sha256, Version = v.Version, Profile = v.Profile, State = SelfTestState.Pending };
        f.Entries.Add(e);
        return e;
    }

    void Set(SelfTestEntry e, SelfTestState state)
    {
        e.State = state;
        e.At = _time.GetUtcNow().ToUnixTimeMilliseconds();
    }

    /// <summary>Reads, and when <paramref name="write"/> writes back, under an exclusive open of the file.</summary>
    T Locked<T>(Func<SelfTestFile, T> work, bool write)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file))!);
        for (var attempt = 0; ; attempt++)
        {
            FileStream stream;
            try
            {
                stream = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (attempt < 50)
            {
                Thread.Sleep(40); // another process holds it: wait for its read and write to finish
                continue;
            }
            using (stream)
            {
                SelfTestFile current;
                try
                {
                    current = stream.Length == 0 ? new SelfTestFile() : JsonSerializer.Deserialize(stream, SelfTestJson.Default.SelfTestFile) ?? new SelfTestFile();
                }
                catch (JsonException)
                {
                    current = new SelfTestFile();
                }
                current.Entries ??= [];
                var result = work(current);
                if (write)
                {
                    // Made whole first, then written at once: a crash leaves the shortest window for a cut file.
                    var bytes = JsonSerializer.SerializeToUtf8Bytes(current, SelfTestJson.Default.SelfTestFile);
                    stream.SetLength(0);
                    stream.Write(bytes);
                    stream.Flush(flushToDisk: true);
                }
                return result;
            }
        }
    }
}
