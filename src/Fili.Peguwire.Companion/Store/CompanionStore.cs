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
/// person's notes, in an <see cref="IStoreMedium"/>: a folder the caller makes user-only (<see cref="FolderMedium"/>),
/// or the page's site storage under a budget (<see cref="KeyValueMedium"/>). Each read and each change happens under
/// the medium's lock, and an item is replaced whole.
/// <list type="bullet">
/// <item><c>notes</c>: <see cref="NotesFile"/>, version 1.</item>
/// <item><c>conversations/&lt;id&gt;</c>: one <see cref="Conversation"/> each.</item>
/// </list>
/// A conversation that finds no room drops the oldest other conversations first (<see cref="Dropped"/>); the
/// person's notes are never dropped, and a note that finds no room is refused with <see cref="StoreFullException"/>.
/// Nothing a tool passed or returned is kept (ADR-0026); no tool can reach the notes' writing side.
/// </summary>
public sealed class CompanionStore
{
    /// <summary>How long a call waits for another process's lock before <see cref="StoreBusyException"/>.</summary>
    public static readonly TimeSpan LockWait = TimeSpan.FromSeconds(10);

    /// <summary>A note's longest text, in characters.</summary>
    public const int MaxNoteLength = 4000;

    const string NotesName = "notes", ConversationsName = "conversations/";

    readonly TimeProvider _time;
    readonly IStoreMedium _medium;

    /// <summary>The store in <paramref name="folder"/> (<see cref="FolderMedium"/>).</summary>
    public CompanionStore(string folder, TimeProvider? time = null) : this(new FolderMedium(folder), time)
    {
    }

    public CompanionStore(IStoreMedium medium, TimeProvider? time = null)
    {
        _medium = medium;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Where the store is, for the person: its folder, or the site's storage.</summary>
    public string Folder => _medium.Where;

    /// <summary>Conversations were dropped, oldest first, to make room for the current one: how many. Raised on the writer's thread.</summary>
    public event Action<int>? Dropped;

    long Now => _time.GetUtcNow().ToUnixTimeMilliseconds();

    // ---- notes ----

    public IReadOnlyList<Note> Notes()
    {
        using var _ = _medium.Lock();
        return ReadNotes().Notes;
    }

    /// <summary>Adds the person's note; null when its text is empty or too long.</summary>
    public Note? AddNote(string text, NoteSource source = NoteSource.Person)
    {
        if (Clean(text) is not { } clean)
            return null;
        using var _ = _medium.Lock();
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
        using var _ = _medium.Lock();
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
        using var _ = _medium.Lock();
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
        using var _ = _medium.Lock();
        WriteConversation(conversation);
        return conversation.Id;
    }

    /// <summary>Adds an entry, stamped now unless it carries a time; false if the conversation is gone (deleted meanwhile).</summary>
    public bool Append(string conversationId, ConversationEntry entry)
    {
        if (!IsId(conversationId))
            return false;
        using var _ = _medium.Lock();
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
        using var _ = _medium.Lock();
        return ReadConversation(id);
    }

    /// <summary>Every conversation, newest first.</summary>
    public IReadOnlyList<Conversation> Conversations()
    {
        using var _ = _medium.Lock();
        return [.. _medium.Names(ConversationsName).Where(IsId).Select(ReadConversation).OfType<Conversation>().OrderByDescending(c => c.Started)];
    }

    public bool DeleteConversation(string id)
    {
        if (!IsId(id))
            return false;
        using var _ = _medium.Lock();
        return _medium.Delete(ConversationsName + id);
    }

    /// <summary>Deletes every conversation and note (F8).</summary>
    public void DeleteAll()
    {
        using var _ = _medium.Lock();
        _medium.Clear();
    }

    // ---- files ----

    static string NewId() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    internal static bool IsId(string? id) => id is { Length: 32 } && id.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    NotesFile ReadNotes()
    {
        var file = Read(NotesName, StoreJson.Default.NotesFile) ?? new NotesFile();
        return file with { Notes = [.. (file.Notes ?? []).Where(n => n is { Id: not null, Text: not null })] };
    }

    void WriteNotes(NotesFile file) => _medium.Write(NotesName, JsonSerializer.SerializeToUtf8Bytes(file, StoreJson.Default.NotesFile));

    Conversation? ReadConversation(string id)
    {
        var conversation = Read(ConversationsName + id, StoreJson.Default.Conversation);
        return conversation is { Id: not null, Brain: not null } ? conversation with { Entries = conversation.Entries ?? [] } : null;
    }

    T? Read<T>(string name, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        if (_medium.Read(name) is not { } bytes)
            return default;
        try
        {
            return JsonSerializer.Deserialize(bytes, type);
        }
        catch (JsonException e)
        {
            throw new StoreUnreadableException(e);
        }
    }

    /// <summary>Writes the conversation; with no room, drops the oldest other conversations one by one until it fits.</summary>
    void WriteConversation(Conversation conversation)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(conversation, StoreJson.Default.Conversation);
        var name = ConversationsName + conversation.Id;
        var dropped = 0;
        while (true)
        {
            try
            {
                _medium.Write(name, bytes);
                break;
            }
            catch (StoreFullException) when (dropped > 0 || FitsAlone(name, bytes, conversation.Id))
            {
                // Dropped one by one, oldest first; a delete that removed nothing ends it, refused.
                if (OldestOther(conversation.Id) is not { } oldest || !_medium.Delete(ConversationsName + oldest))
                    throw;
                dropped++;
            }
        }
        if (dropped > 0)
            Dropped?.Invoke(dropped);
    }

    /// <summary>The conversation would fit with every other conversation gone (the notes stay): only then is any dropped for it.</summary>
    bool FitsAlone(string name, byte[] bytes, string id) =>
        _medium.FitsWithout(name, bytes.Length, [.. _medium.Names(ConversationsName).Where(other => other != id).Select(other => ConversationsName + other)]);

    /// <summary>The oldest conversation but <paramref name="keep"/>; an unreadable one counts as oldest.</summary>
    string? OldestOther(string keep) =>
        _medium.Names(ConversationsName).Where(id => IsId(id) && id != keep)
            .Select(id => (Id: id, Started: Started(id))).OrderBy(c => c.Started).Select(c => c.Id).FirstOrDefault();

    long Started(string id)
    {
        try
        {
            return ReadConversation(id)?.Started ?? long.MinValue;
        }
        catch (StoreUnreadableException)
        {
            return long.MinValue;
        }
    }
}
