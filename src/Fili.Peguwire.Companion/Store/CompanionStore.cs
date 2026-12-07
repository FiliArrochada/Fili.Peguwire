using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Fili.Peguwire.Companion.Store;

/// <summary>The store is held by another process for longer than <see cref="CompanionStore.LockWait"/>.</summary>
public sealed class StoreBusyException() : IOException("The companion's store is busy.");

/// <summary>
/// A file of the store cannot be read: not the store's JSON (damaged, or edited by hand) or not readable by this
/// user. Nothing is written over it, so what it holds is not lost; delete all (F8) clears it.
/// </summary>
public sealed class StoreUnreadableException(Exception inner) : IOException("A file of the companion's store cannot be read.", inner);

/// <summary>
/// The companion's store on this device (ADR-0026, FR-16, FR-21): conversations as the person saw them and the
/// person's notes, in one folder the caller makes user-only. The desktop runs one process per core and every one
/// writes here, so each read and each change happens under one file lock (<c>.lock</c>, opened unshared), and a
/// file is replaced whole through a temporary file: no change is lost to another process, and none is read torn.
/// <list type="bullet">
/// <item><c>notes.json</c>: <see cref="NotesFile"/>, version 1.</item>
/// <item><c>conversations/&lt;id&gt;.json</c>: one <see cref="Conversation"/> each.</item>
/// </list>
/// Nothing a tool passed or returned is kept (ADR-0026); no tool can reach the notes' writing side.
/// </summary>
public sealed class CompanionStore
{
    /// <summary>How long a call waits for another process's lock before <see cref="StoreBusyException"/>.</summary>
    public static readonly TimeSpan LockWait = TimeSpan.FromSeconds(10);

    /// <summary>A note's longest text, in characters.</summary>
    public const int MaxNoteLength = 4000;

    const string LockName = ".lock", NotesName = "notes.json", ConversationsName = "conversations";

    readonly TimeProvider _time;

    public CompanionStore(string folder, TimeProvider? time = null)
    {
        Folder = Path.GetFullPath(folder);
        _time = time ?? TimeProvider.System;
    }

    public string Folder { get; }

    long Now => _time.GetUtcNow().ToUnixTimeMilliseconds();

    // ---- notes ----

    public IReadOnlyList<Note> Notes()
    {
        using var _ = Lock();
        return ReadNotes().Notes;
    }

    /// <summary>Adds the person's note; null when its text is empty or too long.</summary>
    public Note? AddNote(string text, NoteSource source = NoteSource.Person)
    {
        if (Clean(text) is not { } clean)
            return null;
        using var _ = Lock();
        var file = ReadNotes();
        var note = new Note { Id = NewId(), Text = clean, Source = source, Made = Now };
        file.Notes.Add(note);
        WriteNotes(file);
        return note;
    }

    /// <summary>Changes a note's text, keeping its source (a note from a conversation stays marked so); null if not found or refused.</summary>
    public Note? EditNote(string id, string text)
    {
        if (Clean(text) is not { } clean)
            return null;
        using var _ = Lock();
        var file = ReadNotes();
        var i = file.Notes.FindIndex(n => n.Id == id);
        if (i < 0)
            return null;
        var note = file.Notes[i] with { Text = clean, Edited = Now };
        file.Notes[i] = note;
        WriteNotes(file);
        return note;
    }

    public bool DeleteNote(string id)
    {
        using var _ = Lock();
        var file = ReadNotes();
        if (file.Notes.RemoveAll(n => n.Id == id) == 0)
            return false;
        WriteNotes(file);
        return true;
    }

    /// <summary>
    /// The notes holding every keyword (FR-21: words, no embedding model), newest first. Case and accents are
    /// ignored; no keyword means none (a search for nothing shares nothing).
    /// </summary>
    public IReadOnlyList<Note> FindNotes(string? keywords)
    {
        var words = (keywords ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Fold).Distinct().ToArray();
        if (words.Length == 0)
            return [];
        return [.. Notes().Where(n => Fold(n.Text) is var text && words.All(w => text.Contains(w, StringComparison.Ordinal))).OrderByDescending(n => n.Made)];
    }

    /// <summary>Text as keywords compare it: decomposed, marks dropped, lower case (invariant).</summary>
    public static string Fold(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    static string? Clean(string? text)
    {
        var trimmed = text?.Trim();
        return trimmed is { Length: > 0 and <= MaxNoteLength } ? trimmed.Normalize(NormalizationForm.FormC) : null;
    }

    // ---- conversations ----

    /// <summary>Starts a conversation answered by <paramref name="brain"/> (its kind, e.g. <c>br5</c>); returns its id.</summary>
    public string StartConversation(string brain)
    {
        var conversation = new Conversation { Id = NewId(), Started = Now, Brain = brain };
        using var _ = Lock();
        WriteConversation(conversation);
        return conversation.Id;
    }

    /// <summary>Adds an entry, stamped now unless it carries a time; false if the conversation is gone (deleted meanwhile).</summary>
    public bool Append(string conversationId, ConversationEntry entry)
    {
        if (!IsId(conversationId))
            return false;
        using var _ = Lock();
        if (ReadConversation(conversationId) is not { } conversation)
            return false;
        conversation.Entries.Add(entry.At == 0 ? entry with { At = Now } : entry);
        WriteConversation(conversation);
        return true;
    }

    public Conversation? FindConversation(string id)
    {
        if (!IsId(id))
            return null;
        using var _ = Lock();
        return ReadConversation(id);
    }

    /// <summary>Every conversation, newest first.</summary>
    public IReadOnlyList<Conversation> Conversations()
    {
        using var _ = Lock();
        var folder = Path.Combine(Folder, ConversationsName);
        if (!Directory.Exists(folder))
            return [];
        return [.. Directory.EnumerateFiles(folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).Where(IsId)
            .Select(ReadConversation).OfType<Conversation>().OrderByDescending(c => c.Started)];
    }

    public bool DeleteConversation(string id)
    {
        if (!IsId(id))
            return false;
        using var _ = Lock();
        var path = ConversationPath(id);
        if (!File.Exists(path))
            return false;
        File.Delete(path);
        return true;
    }

    /// <summary>Deletes every conversation and note (F8): the folder is left empty but for the lock.</summary>
    public void DeleteAll()
    {
        using var _ = Lock();
        var conversations = Path.Combine(Folder, ConversationsName);
        if (Directory.Exists(conversations))
            Directory.Delete(conversations, recursive: true);
        File.Delete(Path.Combine(Folder, NotesName));
        foreach (var leftover in Directory.EnumerateFiles(Folder, "*.tmp"))
            File.Delete(leftover);
    }

    // ---- files ----

    static string NewId() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    internal static bool IsId(string? id) => id is { Length: 32 } && id.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    string ConversationPath(string id) => Path.Combine(Folder, ConversationsName, id + ".json");

    NotesFile ReadNotes()
    {
        var path = Path.Combine(Folder, NotesName);
        if (!File.Exists(path))
            return new NotesFile();
        var file = Read(path, StoreJson.Default.NotesFile) ?? new NotesFile();
        return file with { Notes = [.. (file.Notes ?? []).Where(n => n is { Id: not null, Text: not null })] };
    }

    void WriteNotes(NotesFile file) => Replace(Path.Combine(Folder, NotesName), JsonSerializer.SerializeToUtf8Bytes(file, StoreJson.Default.NotesFile));

    Conversation? ReadConversation(string id)
    {
        var path = ConversationPath(id);
        if (!File.Exists(path))
            return null;
        var conversation = Read(path, StoreJson.Default.Conversation);
        return conversation is { Id: not null, Brain: not null } ? conversation with { Entries = conversation.Entries ?? [] } : null;
    }

    static T? Read<T>(string path, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(path), type);
        }
        catch (Exception e) when (e is JsonException or UnauthorizedAccessException)
        {
            throw new StoreUnreadableException(e);
        }
    }

    void WriteConversation(Conversation conversation)
    {
        Directory.CreateDirectory(Path.Combine(Folder, ConversationsName));
        Replace(ConversationPath(conversation.Id), JsonSerializer.SerializeToUtf8Bytes(conversation, StoreJson.Default.Conversation));
    }

    /// <summary>Whole or not at all: the bytes go to a temporary file beside the target, flushed, then moved over it.</summary>
    void Replace(string path, byte[] bytes)
    {
        var temporary = Path.Combine(Folder, NewId() + ".tmp");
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

    /// <summary>
    /// The store's lock: <c>.lock</c> opened with no sharing, which every process here asks for the same way (on Unix
    /// .NET takes an advisory lock for it). Held for file work only.
    /// </summary>
    IDisposable Lock()
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, LockName);
        var deadline = Environment.TickCount64 + (long)LockWait.TotalMilliseconds;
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
