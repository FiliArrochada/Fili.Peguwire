using System.Diagnostics;
using System.Text.Json;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Store;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>The companion's store (ADR-0026, FR-16, FR-21; 16 § 3b): one folder, shared by every process on the device.</summary>
public sealed class CompanionStoreTests : IDisposable
{
    readonly TempFolder _dir = new();

    public void Dispose() => _dir.Dispose();

    CompanionStore Store() => new(_dir.Path);

    static string Exe(string name) => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? name + ".exe" : name);

    [Fact]
    public async Task Two_processes_writing_at_once_lose_nothing_and_tear_nothing()
    {
        // 16 § Riskiest part 2: the desktop runs one process per core, each writing the store.
        const int each = 60;
        var store = Store();
        var conversation = store.StartConversation("br5");
        var writers = new[] { "a", "b" }.Select(tag => Process.Start(new ProcessStartInfo(Exe("Fili.Peguwire.StubAgent"),
            ["store", _dir.Path, conversation, each.ToString(System.Globalization.CultureInfo.InvariantCulture), tag]) { UseShellExecute = false })!).ToArray();
        try
        {
            // This process writes meanwhile too, so three share the lock.
            for (var i = 0; i < each; i++)
                store.AddNote($"c {i}");
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            foreach (var writer in writers)
            {
                await writer.WaitForExitAsync(timeout.Token);
                Assert.Equal(0, writer.ExitCode);
            }
        }
        finally
        {
            foreach (var writer in writers)
                if (!writer.HasExited)
                    writer.Kill();
        }

        var texts = store.Notes().Select(n => n.Text).ToHashSet();
        Assert.Equal(3 * each, texts.Count);
        foreach (var tag in new[] { "a", "b", "c" })
            for (var i = 0; i < each; i++)
                Assert.Contains($"{tag} {i}", texts);
        var entries = store.FindConversation(conversation)!.Entries;
        Assert.Equal(2 * each, entries.Select(e => e.Text).Distinct().Count());
        // Every file reads whole, and no temporary file is left.
        foreach (var file in Directory.EnumerateFiles(_dir.Path, "*.json", SearchOption.AllDirectories))
            JsonDocument.Parse(File.ReadAllBytes(file)).Dispose();
        Assert.Empty(Directory.EnumerateFiles(_dir.Path, "*.tmp"));
    }

    [Fact]
    public void A_damaged_file_is_unreadable_never_written_over_and_delete_all_clears_it()
    {
        var store = Store();
        var id = store.StartConversation("br5");
        var notes = Path.Combine(_dir.Path, "notes.json");
        File.WriteAllText(notes, "{ torn");
        File.WriteAllText(Path.Combine(_dir.Path, "conversations", id + ".json"), "not json");

        Assert.Throws<StoreUnreadableException>(() => store.Notes());
        Assert.Throws<StoreUnreadableException>(() => store.AddNote("kept?"));
        Assert.Throws<StoreUnreadableException>(() => store.Conversations());
        Assert.IsAssignableFrom<IOException>(Assert.Throws<StoreUnreadableException>(() => store.FindConversation(id)));
        Assert.Equal("{ torn", File.ReadAllText(notes)); // what it held is not lost

        store.DeleteAll();
        Assert.Empty(store.Notes());
        Assert.Empty(store.Conversations());
    }

    [Fact]
    public void A_note_is_added_edited_found_by_keywords_and_deleted_keeping_its_source()
    {
        var store = Store();
        var a = store.AddNote("  The relay key rotates on Fridays ")!;
        var b = store.AddNote("Café opens at eight", NoteSource.Conversation)!;

        Assert.Equal("The relay key rotates on Fridays", a.Text); // trimmed
        Assert.Equal([b.Id], store.FindNotes("cafe").Select(n => n.Id)); // accents and case ignored
        Assert.Equal([a.Id], store.FindNotes("RÉLAY").Select(n => n.Id)); // either way round
        Assert.Equal([a.Id], store.FindNotes("RELAY fridays").Select(n => n.Id)); // every keyword
        Assert.Empty(store.FindNotes("relay cafe"));
        Assert.Empty(store.FindNotes("   ")); // a search for nothing shares nothing

        var edited = store.EditNote(b.Id, "Café opens at nine")!;
        Assert.Equal(NoteSource.Conversation, edited.Source); // FR-31: the mark stays
        Assert.NotNull(edited.Edited);
        Assert.Equal("Café opens at nine", Assert.Single(new CompanionStore(_dir.Path).Notes(), n => n.Id == b.Id).Text); // on disk

        Assert.True(store.DeleteNote(a.Id));
        Assert.False(store.DeleteNote(a.Id));
        Assert.Equal([b.Id], store.Notes().Select(n => n.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_or_too_long_note_is_refused(string text)
    {
        var store = Store();
        Assert.Null(store.AddNote(text));
        Assert.Null(store.AddNote(new string('x', CompanionStore.MaxNoteLength + 1)));
        Assert.NotNull(store.AddNote(new string('x', CompanionStore.MaxNoteLength)));
    }

    [Fact]
    public void A_conversation_keeps_what_the_person_saw_in_order_and_delete_all_empties_the_folder()
    {
        var store = Store();
        var id = store.StartConversation("br5");
        Assert.True(store.Append(id, new() { Kind = EntryKind.Asked, Text = "who needs me?" }));
        Assert.True(store.Append(id, new() { Kind = EntryKind.Tool, Tool = "peguwire_agents", Outcome = "ok" }));
        Assert.True(store.Append(id, new() { Kind = EntryKind.Answered, Text = "build-2 asks a question", Usage = new() { InputTokens = 10, OutputTokens = 4 } }));
        store.AddNote("keep me");

        var read = new CompanionStore(_dir.Path).FindConversation(id)!;
        Assert.Equal("br5", read.Brain);
        Assert.Equal([EntryKind.Asked, EntryKind.Tool, EntryKind.Answered], read.Entries.Select(e => e.Kind));
        Assert.All(read.Entries, e => Assert.True(e.At > 0));
        Assert.Equal(4, read.Entries[2].Usage!.OutputTokens);
        Assert.Equal([id], store.Conversations().Select(c => c.Id));

        Assert.False(store.Append("../notes", new() { Kind = EntryKind.Asked, Text = "x" })); // ids only, no paths
        Assert.False(store.DeleteConversation("../notes"));
        Assert.Single(store.Notes());
        Assert.True(store.DeleteConversation(id));
        Assert.False(store.Append(id, new() { Kind = EntryKind.Asked, Text = "late" })); // deleted meanwhile: not made again

        store.StartConversation("br5");
        store.DeleteAll();
        Assert.Empty(store.Notes());
        Assert.Empty(store.Conversations());
        Assert.Equal([".lock"], Directory.EnumerateFileSystemEntries(_dir.Path).Select(Path.GetFileName));
    }

    [Fact]
    public async Task A_held_lock_makes_a_call_wait_then_go_on()
    {
        var store = Store();
        store.AddNote("first");
        var held = new FileStream(Path.Combine(_dir.Path, ".lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var adding = Task.Run(() => store.AddNote("second"));
        Thread.Sleep(200);
        Assert.False(adding.IsCompleted); // waits for the other holder
        held.Dispose();
        await adding.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, store.Notes().Count);
    }

    [Fact]
    public void The_desktop_store_is_local_never_under_the_logs_the_roaming_settings_or_the_install()
    {
        var root = Path.GetFullPath(CompanionSetup.DesktopRoot);
        var logs = Path.GetFullPath(Fili.Peguwire.Common.AppLog.Folder);
        var settings = Path.GetFullPath(new Fili.Peguwire.Settings.SettingsStore().Folder!);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        Assert.True(Under(root, local));
        Assert.False(Under(root, logs));
        Assert.False(Under(root, settings));
        if (OperatingSystem.IsWindows())
            Assert.False(Under(root, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))); // roaming
        // The install, which Setup.exe deletes when run again (D76); elsewhere that folder is only the app's data.
        Assert.False(Under(CompanionSetup.DesktopRootIn(local, windows: true), Path.Combine(local, "Peguwire")));
        Assert.Equal(Path.Combine(local, "Peguwire", "companion"), CompanionSetup.DesktopRootIn(local, windows: false));

        static bool Under(string path, string folder) =>
            path.StartsWith(folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
