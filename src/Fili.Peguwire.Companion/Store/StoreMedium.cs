using System.Text;

namespace Fili.Peguwire.Companion.Store;

/// <summary>
/// The store has no room for a change: the site's storage is full, or the change would take the store past its budget.
/// Nothing is written; what was stored is kept.
/// </summary>
public sealed class StoreFullException() : IOException("The companion's store is full.");

/// <summary>
/// Where the companion's store keeps its items (ADR-0026): named items, each read and replaced whole. A folder on the
/// desktop and the phone (<see cref="FolderMedium"/>), the site's storage on the page (<see cref="KeyValueMedium"/>).
/// Names are <c>notes</c> and <c>conversations/&lt;id&gt;</c>.
/// </summary>
public interface IStoreMedium
{
    /// <summary>Where the store is, for the person: a folder, or this site's storage.</summary>
    string Where { get; }

    /// <summary>Held around each read and change of the store.</summary>
    IDisposable Lock();

    /// <summary>The item's bytes; null when there is none. <see cref="StoreUnreadableException"/> when it cannot be read.</summary>
    byte[]? Read(string name);

    /// <summary>Replaces the item whole, or not at all; <see cref="StoreFullException"/> when there is no room.</summary>
    void Write(string name, byte[] bytes);

    /// <summary>Removes the item; false when there was none.</summary>
    bool Delete(string name);

    /// <summary>The names under <paramref name="prefix"/> (<c>conversations/</c>), without it.</summary>
    IReadOnlyList<string> Names(string prefix);

    /// <summary>Removes every item (F8).</summary>
    void Clear();

    /// <summary>
    /// Whether <paramref name="bytes"/> under <paramref name="name"/> would fit were the items <paramref name="without"/>
    /// gone: asked before any is dropped for room, so none is dropped for a write that could never fit. A medium with no
    /// budget answers true.
    /// </summary>
    bool FitsWithout(string name, int bytes, IReadOnlyCollection<string> without);
}

/// <summary>
/// The store in a folder the caller makes user-only (the desktop's beside the logs; the phone's in the app's own
/// no-backup folder). The desktop runs one process per core and every one writes here, so each read and each change
/// happens under one file lock (<c>.lock</c>, opened unshared), and a file is replaced whole through a temporary
/// file: no change is lost to another process, and none is read torn. <c>notes</c> is <c>notes.json</c>,
/// <c>conversations/&lt;id&gt;</c> is <c>conversations/&lt;id&gt;.json</c>.
/// </summary>
public sealed class FolderMedium(string folder) : IStoreMedium
{
    const string LockName = ".lock";

    public string Folder { get; } = Path.GetFullPath(folder);

    public string Where => Folder;

    string PathOf(string name) => Path.Combine(Folder, name.Replace('/', Path.DirectorySeparatorChar) + ".json");

    public byte[]? Read(string name)
    {
        var path = PathOf(name);
        if (!File.Exists(path))
            return null;
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (UnauthorizedAccessException e)
        {
            throw new StoreUnreadableException(e);
        }
    }

    /// <summary>Whole or not at all: the bytes go to a temporary file in the folder, flushed, then moved over the item.</summary>
    public void Write(string name, byte[] bytes)
    {
        var path = PathOf(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = Path.Combine(Folder, Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)) + ".tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    public bool Delete(string name)
    {
        var path = PathOf(name);
        if (!File.Exists(path))
            return false;
        File.Delete(path);
        return true;
    }

    public IReadOnlyList<string> Names(string prefix)
    {
        var folder = Path.Combine(Folder, prefix.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar));
        return Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f))] : [];
    }

    public bool FitsWithout(string name, int bytes, IReadOnlyCollection<string> without) => true;

    /// <summary>The folder is left empty but for the lock.</summary>
    public void Clear()
    {
        if (!Directory.Exists(Folder))
            return;
        foreach (var sub in Directory.EnumerateDirectories(Folder))
            Directory.Delete(sub, recursive: true);
        foreach (var file in Directory.EnumerateFiles(Folder).Where(f => Path.GetFileName(f) != LockName))
            File.Delete(file);
    }

    /// <summary>
    /// <c>.lock</c> opened with no sharing, which every process here asks for the same way (on Unix .NET takes an
    /// advisory lock for it). Held for file work only; <see cref="StoreBusyException"/> after <see cref="CompanionStore.LockWait"/>.
    /// </summary>
    public IDisposable Lock()
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, LockName);
        var deadline = Environment.TickCount64 + (long)CompanionStore.LockWait.TotalMilliseconds;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.None);
            }
            catch (IOException) when (Environment.TickCount64 < deadline)
            {
                Thread.Sleep(Math.Min(2 + attempt, 25));
            }
            catch (IOException)
            {
                throw new StoreBusyException();
            }
        }
    }
}

/// <summary>A string store with keys (the page's <c>localStorage</c>): whole values, a write refused when full.</summary>
public interface IKeyValueStorage
{
    string? Get(string key);

    /// <summary>False when the storage refused the value (full, or turned off); the old value is kept.</summary>
    bool Set(string key, string value);

    void Remove(string key);

    IReadOnlyList<string> Keys();
}

/// <summary>
/// The store in a string store (the page's site storage, which settings and device secrets share): each item a key
/// <c>Peguwire.companion.&lt;name&gt;</c> holding its UTF-8 text, and the store's keys together kept under
/// <paramref name="budget"/> bytes of UTF-8, so the companion never fills what the rest of the page needs. Measured in
/// Chrome (2026-12-08): about 5 MB per site counted in UTF-8 bytes, a refused write keeping the old value, and a 1 MB
/// write taking 3 ms. A page runs on one thread, so the lock is only for the store's own calls.
/// </summary>
public sealed class KeyValueMedium(IKeyValueStorage storage, long budget, string where) : IStoreMedium
{
    /// <summary>The prefix of the store's keys (frozen once published, like the desktop's folder).</summary>
    public const string Prefix = "Peguwire.companion.";

    /// <summary>The page's budget: 2 MB of its site's 5, the rest left to settings and secrets.</summary>
    public const long PageBudget = 2 * 1024 * 1024;

    readonly SemaphoreSlim _gate = new(1, 1);

    public string Where => where;

    public IDisposable Lock()
    {
        _gate.Wait();
        return new Release(_gate);
    }

    sealed class Release(SemaphoreSlim gate) : IDisposable
    {
        int _done;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) == 0)
                gate.Release();
        }
    }

    public byte[]? Read(string name) => storage.Get(Prefix + name) is { } text ? Encoding.UTF8.GetBytes(text) : null;

    public void Write(string name, byte[] bytes)
    {
        var key = Prefix + name;
        var text = Encoding.UTF8.GetString(bytes);
        var used = Used() - Size(key, storage.Get(key));
        if (used + Size(key, text) > budget || !storage.Set(key, text))
            throw new StoreFullException();
    }

    public bool Delete(string name)
    {
        var key = Prefix + name;
        if (storage.Get(key) is null)
            return false;
        storage.Remove(key);
        return true;
    }

    public IReadOnlyList<string> Names(string prefix) =>
        [.. storage.Keys().Where(k => k.StartsWith(Prefix + prefix, StringComparison.Ordinal)).Select(k => k[(Prefix.Length + prefix.Length)..])];

    public void Clear()
    {
        foreach (var key in Mine())
            storage.Remove(key);
    }

    public bool FitsWithout(string name, int bytes, IReadOnlyCollection<string> without)
    {
        var gone = without.Append(name).Select(n => Prefix + n).ToHashSet(StringComparer.Ordinal);
        var kept = Mine().Where(k => !gone.Contains(k)).Sum(k => Size(k, storage.Get(k)));
        return kept + Encoding.UTF8.GetByteCount(Prefix + name) + bytes <= budget;
    }

    IEnumerable<string> Mine() =>storage.Keys().Where(k => k.StartsWith(Prefix, StringComparison.Ordinal)).ToList();

    long Used() => Mine().Sum(k => Size(k, storage.Get(k)));

    static long Size(string key, string? value) => value is null ? 0 : Encoding.UTF8.GetByteCount(key) + Encoding.UTF8.GetByteCount(value);
}
