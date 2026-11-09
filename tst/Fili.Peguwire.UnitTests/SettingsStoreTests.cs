using Fili.Peguwire.Settings;

namespace Fili.Peguwire.UnitTests;

public sealed class SettingsStoreTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "peguwire-tests-" + Guid.NewGuid().ToString("N"));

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

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }
}
