using Fili.Peguwire.Settings;

namespace Fili.Peguwire.UnitTests;

public sealed class SettingsStoreTests : IDisposable
{
    readonly TempFolder _temp = new("peguwire-settings-");

    /// <summary>The settings' folder, not made yet: a test makes it, or saving does.</summary>
    string _dir => Path.Combine(_temp.Path, "Peguwire");

    string FilePath => Path.Combine(_dir, "settings.json");

    [Fact]
    public void Missing_file_gives_defaults()
    {
        var store = new SettingsStore(FilePath);

        Assert.Null(store.Current.Session);
        Assert.Empty(store.Current.LastViewByCore);
    }

    [Fact]
    public void An_update_survives_a_new_store()
    {
        new SettingsStore(FilePath).Update(s => s with { Session = "work", LastViewByCore = new() { ["core-a"] = new("w1", "t2") } });

        var again = new SettingsStore(FilePath).Current;

        Assert.Equal(("work", new LastView("w1", "t2")), (again.Session, again.LastViewByCore["core-a"]));
    }

    [Fact]
    public void A_confirmed_link_reaches_the_bridge_which_reads_the_file_in_a_process_of_its_own()
    {
        var machine = new Fili.Peguwire.Transport.PairedMachine("desk", "host", 22, "me", "fingerprint", "d1", "ssh");
        new SettingsStore(FilePath).Update(s => s with
        {
            Connections = [new Connection.ConnectionProfile("desk", "") { Paired = machine, Linked = true }, new Connection.ConnectionProfile("box", "") { Paired = machine with { Id = "b1" } }],
        });

        var read = new SettingsStore(FilePath).Current.Connections; // as BridgeCommand reads them

        Assert.Equal([("desk", (bool?)true), ("box", null)], read.Select(c => (c.Name, c.Linked)));
    }

    [Fact]
    public void A_file_from_an_older_build_gets_the_new_defaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, """{ "session": "work", "lastTerminalByCore": { "core-a": "t7" } }""");

        var current = new SettingsStore(FilePath).Current;

        Assert.Equal("work", current.Session);
        Assert.Empty(current.LastViewByCore);
        Assert.Empty(current.Chords);
        Assert.Null(current.Theme);
    }

    [Fact]
    public void A_broken_file_gives_defaults_instead_of_failing()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{ not json");

        Assert.Null(new SettingsStore(FilePath).Current.Session);
    }

    [Fact]
    public void A_broken_file_is_kept_before_a_save_writes_over_it_and_the_store_says_so()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, """{ "session": "work", "connections": [ { "name": "vm", "command": "C:\Windows" } ] }""");
        var store = new SettingsStore(FilePath);

        _ = store.Current;
        store.Update(s => s with { Theme = Themes.Light });

        var copy = Assert.Single(Directory.GetFiles(_dir, "settings.unreadable-*.json"));
        Assert.Contains(@"C:\Windows", File.ReadAllText(copy)); // the person's text, as it was
        Assert.Contains(Path.GetFileName(copy), store.Problem);
        Assert.Contains(_dir, store.Problem);
        Assert.Equal(Themes.Light, new SettingsStore(FilePath).Current.Theme); // the next save still works
    }

    [Fact]
    public void A_readable_file_has_no_problem() =>
        Assert.Null(new SettingsStore(FilePath).Problem);

    [Fact]
    public void Settings_in_another_medium_survive_a_new_store_and_a_refused_write_keeps_them_in_memory()
    {
        var site = new MemoryMedium();
        new SettingsStore(site).Update(s => s with { Language = "pt-PT", Theme = Themes.Light });

        Assert.Equal(("pt-PT", Themes.Light), (new SettingsStore(site).Current.Language, new SettingsStore(site).Current.Theme));

        site.Refuse = true;
        var store = new SettingsStore(site);
        store.Update(s => s with { Theme = Themes.Dark });
        Assert.Equal(Themes.Dark, store.Current.Theme);
        Assert.Equal(Themes.Light, new SettingsStore(site).Current.Theme);
    }

    [Fact]
    public void While_writes_are_refused_each_change_keeps_the_ones_before_it_and_they_are_saved_once_writing_works()
    {
        // Seen live: a settings file the app could not replace. The relay's address went into memory only, the
        // next change (the device let in) was made on the file read again, and the address was gone.
        var site = new MemoryMedium();
        var store = new SettingsStore(site);
        var told = 0;
        store.ProblemChanged += () => told++;
        site.Refuse = true;

        store.Update(s => s with { RelayAddress = "https://relay.example.org" });
        store.Update(s => s with { RelayRoom = "room-0123456789abcdef" });

        Assert.Equal(("https://relay.example.org", "room-0123456789abcdef"), (store.Current.RelayAddress, store.Current.RelayRoom));
        Assert.NotNull(store.Problem);
        Assert.Equal(1, told);

        site.Refuse = false;
        store.Update(s => s with { Theme = Themes.Light });

        var saved = new SettingsStore(site).Current;
        Assert.Equal(("https://relay.example.org", "room-0123456789abcdef", Themes.Light), (saved.RelayAddress, saved.RelayRoom, saved.Theme));
        Assert.Null(store.Problem);
    }

    [Fact]
    public void Unreadable_settings_in_another_medium_are_kept_through_it()
    {
        var site = new MemoryMedium { Text = "{ not json" };
        var store = new SettingsStore(site);

        _ = store.Current;

        Assert.Equal(["{ not json"], site.Kept);
        Assert.Equal("kept", store.Problem);
    }

    sealed class MemoryMedium : ISettingsMedium
    {
        public string? Text { get; set; }
        public bool Refuse { get; set; }
        public List<string> Kept { get; } = [];

        public string? Read() => Text;

        public void Write(string text) => Text = Refuse ? throw new IOException("full") : text;

        public string KeepUnreadable()
        {
            Kept.Add(Text!);
            return "kept";
        }
    }

    public void Dispose() => _temp.Dispose();
}
