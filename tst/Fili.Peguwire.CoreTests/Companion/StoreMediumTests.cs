using System.Text;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Store;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>
/// The companion's store on the phone and the page (design 29 phase 6a): the page's site storage under a budget it
/// shares with the settings and the device's tokens, the oldest conversations dropped for room and never a note, and
/// the phone's folder out of backups.
/// </summary>
public sealed class StoreMediumTests
{
    const string SettingsKey = "Peguwire.settings";

    [Fact]
    public void The_pages_store_keeps_to_its_budget_and_a_refused_write_keeps_what_was_there()
    {
        var site = new FakeSite();
        var medium = new KeyValueMedium(site, budget: 1000, "here");
        medium.Write("notes", Bytes(new string('a', 400)));
        Assert.Throws<StoreFullException>(() => medium.Write("conversations/x", Bytes(new string('b', 700))));
        Assert.Equal(new string('a', 400), Text(medium.Read("notes")));
        Assert.Null(medium.Read("conversations/x"));
        // Replacing an item counts only its new size, not both.
        medium.Write("notes", Bytes(new string('c', 900)));
        // Budget counted in UTF-8 bytes: 'ã' is two.
        Assert.Throws<StoreFullException>(() => medium.Write("notes", Bytes(new string('ã', 490))));
        Assert.Equal(new string('c', 900), Text(medium.Read("notes")));
    }

    [Fact]
    public void The_site_refusing_a_write_is_a_full_store_and_loses_nothing()
    {
        var site = new FakeSite { Quota = 300 };
        var medium = new KeyValueMedium(site, KeyValueMedium.PageBudget, "here");
        medium.Write("notes", Bytes("kept"));
        Assert.Throws<StoreFullException>(() => medium.Write("notes", Bytes(new string('x', 400))));
        Assert.Equal("kept", Text(medium.Read("notes")));
    }

    [Fact]
    public void Delete_all_on_the_page_leaves_the_settings_and_tokens_alone()
    {
        var site = new FakeSite();
        site.Set(SettingsKey, "{}");
        site.Set("Peguwire.secret.abc", "token");
        var store = new CompanionStore(new KeyValueMedium(site, KeyValueMedium.PageBudget, "here"));
        store.AddNote("a note");
        store.Append(store.StartConversation("br5"), new ConversationEntry { Kind = EntryKind.Asked, Text = "hello" });
        Assert.Single(store.Conversations());
        Assert.Equal("here", store.Folder);

        store.DeleteAll();

        Assert.Empty(store.Notes());
        Assert.Empty(store.Conversations());
        Assert.Equal(["Peguwire.secret.abc", SettingsKey], site.Keys().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_conversation_needing_room_drops_the_oldest_others_first_and_says_how_many()
    {
        var time = new StepTime();
        var store = new CompanionStore(new KeyValueMedium(new FakeSite(), budget: 4000, "here"), time);
        var old1 = store.StartConversation("br5");
        var old2 = store.StartConversation("br5");
        var current = store.StartConversation("br5");
        // The oldest is big and the next empty: dropping the oldest makes room at once, dropping the newer first would not.
        for (var i = 0; i < 5; i++)
            Assert.True(store.Append(old1, new ConversationEntry { Kind = EntryKind.Asked, Text = new string('o', 200) }));
        var dropped = 0;
        store.Dropped += n => dropped += n;

        for (var i = 0; i < 11; i++)
            Assert.True(store.Append(current, new ConversationEntry { Kind = EntryKind.Asked, Text = new string('w', 200) }));

        Assert.Equal([current, old2], store.Conversations().Select(c => c.Id)); // newest first
        Assert.Equal(1, dropped);
        Assert.Equal(11, store.FindConversation(current)!.Entries.Count);
    }

    [Fact]
    public void A_note_is_never_dropped_for_room_and_one_with_no_room_is_refused()
    {
        var store = new CompanionStore(new KeyValueMedium(new FakeSite(), budget: 3000, "here"), new StepTime());
        var note = store.AddNote(new string('n', 1000))!;
        var old = store.StartConversation("br5");
        Assert.True(store.Append(old, new ConversationEntry { Kind = EntryKind.Asked, Text = new string('o', 600) })); // enough that dropping it makes room
        var conversation = store.StartConversation("br5");
        // Conversations make room only from other conversations, never from the person's notes: with none left to
        // drop, the entry is refused (a turn's Keep then drops it) and the note stays.
        var refused = 0;
        for (var i = 0; i < 20; i++)
        {
            try
            {
                store.Append(conversation, new ConversationEntry { Kind = EntryKind.Asked, Text = new string('w', 200) });
            }
            catch (StoreFullException)
            {
                refused++;
            }
        }
        Assert.True(refused > 0);
        Assert.Null(store.FindConversation(old)); // the other conversation made room
        Assert.Equal(note.Id, Assert.Single(store.Notes()).Id);
        Assert.Throws<StoreFullException>(() => store.AddNote(new string('m', 3000)));
        Assert.Single(store.Notes());
    }

    [Fact]
    public void A_conversation_that_could_never_fit_drops_nothing_and_is_refused()
    {
        var store = new CompanionStore(new KeyValueMedium(new FakeSite(), budget: 3000, "here"), new StepTime());
        var old = store.StartConversation("br5");
        Assert.True(store.Append(old, new ConversationEntry { Kind = EntryKind.Asked, Text = "kept" }));
        var current = store.StartConversation("br5");
        var dropped = 0;
        store.Dropped += n => dropped += n;

        // Bigger than the whole budget: dropping every other conversation would still leave no room, so none is dropped.
        Assert.Throws<StoreFullException>(() => store.Append(current, new ConversationEntry { Kind = EntryKind.Asked, Text = new string('w', 4000) }));

        Assert.Equal("kept", Assert.Single(store.FindConversation(old)!.Entries).Text);
        Assert.Empty(store.FindConversation(current)!.Entries);
        Assert.Equal(0, dropped);
    }

    [Fact]
    public void The_phones_store_is_in_the_no_backup_folder_never_beside_the_settings()
    {
        var noBackup = Path.Combine(Path.GetTempPath(), "app", "no_backup");
        var files = Path.Combine(Path.GetTempPath(), "app", "files");
        var root = CompanionSetup.PhoneRoot(noBackup);
        Assert.Equal(Path.Combine(noBackup, "companion"), root);
        Assert.False(root.StartsWith(files, StringComparison.Ordinal));
    }

    [Fact]
    public void The_full_store_says_so_in_the_panels_words()
    {
        Assert.Equal(Fili.Peguwire.Localization.Texts.Tr.Companion_StoreFull, Peguwire.Companion.CompanionViewModel.StoreMessage(new StoreFullException()));
        Assert.Equal(Fili.Peguwire.Localization.Texts.Tr.Companion_StoreBusy, Peguwire.Companion.CompanionViewModel.StoreMessage(new StoreBusyException()));
    }

    static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    static string? Text(byte[]? bytes) => bytes is null ? null : Encoding.UTF8.GetString(bytes);

    /// <summary>A site's storage: whole values, a write past its quota (UTF-8 bytes of keys and values) refused and the old value kept.</summary>
    sealed class FakeSite : IKeyValueStorage
    {
        readonly Dictionary<string, string> _items = new(StringComparer.Ordinal);
        public long Quota { get; init; } = long.MaxValue;
        public string? Get(string key) => _items.GetValueOrDefault(key);
        public bool Set(string key, string value)
        {
            var after = _items.Where(i => i.Key != key).Sum(i => Size(i.Key, i.Value)) + Size(key, value);
            if (after > Quota)
                return false;
            _items[key] = value;
            return true;
        }
        public void Remove(string key) => _items.Remove(key);
        public IReadOnlyList<string> Keys() => [.. _items.Keys];
        static long Size(string k, string v) => Encoding.UTF8.GetByteCount(k) + Encoding.UTF8.GetByteCount(v);
    }

    /// <summary>A clock a second further on at every reading, so conversations start in order.</summary>
    sealed class StepTime : TimeProvider
    {
        long _ms = 1_700_000_000_000;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeMilliseconds(_ms += 1000);
    }
}
