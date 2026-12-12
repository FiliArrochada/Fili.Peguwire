using System.Text.Json;
using Fili.Peguwire.Templates;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Saved templates on every computer (design 33 §4.5): one store per core, and the sync that shows them merged and
/// brings each copy to the merge, so a template saved on one computer reaches the others as they connect.
/// </summary>
public sealed class SavedTemplatesSyncTests
{
    /// <summary>A core's documents: one value and its version; <see cref="Writes"/> counts what was stored.</summary>
    sealed class Core : IWorkspaceDocuments
    {
        public JsonElement Value { get; set; } = JsonDocument.Parse("null").RootElement;
        public ulong Version { get; set; }
        public int Writes { get; private set; }
        public bool Away { get; set; }

        public Task<(JsonElement Value, ulong Version)> GetAsync(CancellationToken cancellationToken) =>
            Away ? throw new InvalidOperationException("not connected") : Task.FromResult((Value, Version));

        public Task<ulong?> TrySetAsync(JsonElement value, ulong version, CancellationToken cancellationToken)
        {
            if (Away)
                throw new InvalidOperationException("not connected");
            if (version != Version)
                return Task.FromResult<ulong?>(null);
            (Value, Version, Writes) = (value, Version + 1, Writes + 1);
            return Task.FromResult<ulong?>(Version);
        }

        /// <summary>Another viewer, or another build, wrote it.</summary>
        public void Written(string json) => (Value, Version) = (JsonDocument.Parse(json).RootElement.Clone(), Version + 1);

        public SavedTemplatesDocument Document => SavedTemplatesDocument.Parse(Value);
    }

    sealed class Clock(long ms) : TimeProvider
    {
        public long Ms { get; set; } = ms;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeMilliseconds(Ms);
    }

    readonly InlineDispatcher _ui = new();
    readonly Clock _clock = new(1_000);

    static SavedTemplate Reviewer(string id = "r") => new() { Id = id, Name = "Reviewer", Agent = "claude", Options = "--model opus", Instructions = "Read only." };

    [Fact(Timeout = 10_000)]
    public async Task A_template_saved_reaches_every_connected_computer()
    {
        Core a = new(), b = new();
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sa.RefreshAsync();
        await sb.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);

        Assert.True(await sync.SaveAsync(Reviewer()));
        await sync.KeepInStepAsync();

        Assert.Equal("Reviewer", Assert.Single(a.Document.Shown).Name);
        Assert.Equal("Reviewer", Assert.Single(b.Document.Shown).Name);
        // One record, the same on both: dated once, not once per copy.
        Assert.Equal((1_000L, 1_000L), (a.Document.Templates["r"].Updated, b.Document.Templates["r"].Updated));
        Assert.Equal(["Reviewer"], sync.Shown.Select(t => t.Name));
    }

    [Fact(Timeout = 10_000)]
    public async Task A_computer_that_connects_later_gets_what_it_lacks_and_gives_what_it_has()
    {
        Core a = new(), b = new();
        b.Written("""{"v":1,"templates":{"t":{"name":"Tester","agent":"codex","updated":5}}}""");
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sa.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);
        await sync.SaveAsync(Reviewer());

        await sb.RefreshAsync(); // b connects: the sync brings each copy to the merge
        await sync.KeepInStepAsync();

        Assert.Equal(["Reviewer", "Tester"], a.Document.Shown.Select(t => t.Name));
        Assert.Equal(["Reviewer", "Tester"], b.Document.Shown.Select(t => t.Name));
        Assert.Equal(["Reviewer", "Tester"], sync.Shown.Select(t => t.Name));
    }

    [Fact(Timeout = 10_000)]
    public async Task Copies_that_agree_are_not_written_again()
    {
        Core a = new(), b = new();
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sa.RefreshAsync();
        await sb.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);
        await sync.SaveAsync(Reviewer());
        var writes = (a.Writes, b.Writes);

        await sync.KeepInStepAsync();
        await sync.KeepInStepAsync();

        Assert.Equal(writes, (a.Writes, b.Writes));
    }

    [Fact(Timeout = 10_000)]
    public async Task A_deletion_reaches_a_computer_that_was_away_and_its_old_copy_does_not_bring_it_back()
    {
        Core a = new(), b = new();
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sa.RefreshAsync();
        await sb.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);
        await sync.SaveAsync(Reviewer());
        sb.Lost(); // b goes away holding the template
        _clock.Ms = 2_000;

        Assert.True(await sync.DeleteAsync("r"));
        Assert.Empty(sync.Shown);

        await sb.RefreshAsync(); // b is back with its old copy
        await sync.KeepInStepAsync();

        Assert.Empty(sync.Shown);
        Assert.Empty(b.Document.Shown);
        Assert.True(b.Document.Templates["r"].Deleted);
    }

    [Fact(Timeout = 10_000)]
    public async Task A_computer_that_went_away_no_longer_counts_until_it_is_read_again()
    {
        Core a = new(), b = new();
        b.Written("""{"v":1,"templates":{"t":{"name":"Tester","agent":"codex","updated":5}}}""");
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sb.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);
        Assert.Single(sync.Shown);

        sb.Lost();
        b.Away = true;

        Assert.False(sb.IsLoaded);
        Assert.Empty(sync.Shown);
        await sa.RefreshAsync();
        Assert.True(await sync.SaveAsync(Reviewer()));
        Assert.Equal(["Reviewer"], a.Document.Shown.Select(t => t.Name)); // nothing of b's copy is taken from memory
    }

    [Fact(Timeout = 10_000)]
    public async Task Nothing_is_saved_where_no_computer_is_connected()
    {
        var a = new Core { Away = true };
        var sa = new SavedTemplatesStore(a, _ui);
        await sa.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa], _clock);

        Assert.False(await sync.SaveAsync(Reviewer()));
    }

    [Theory(Timeout = 10_000)]
    [InlineData("""{"v":2,"templates":{"x":{"name":"X","agent":"claude","updated":1}}}""")]
    [InlineData("""{"v":1,"templates":[{"name":"X"}]}""")]
    [InlineData("""["not","templates"]""")]
    public async Task A_copy_this_build_cannot_read_or_a_newer_one_wrote_is_never_written(string json)
    {
        Core a = new(), b = new();
        b.Written(json);
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sa.RefreshAsync();
        await sb.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);

        Assert.True(sb.IsReadOnly);
        Assert.True(await sync.SaveAsync(Reviewer()));
        await sync.KeepInStepAsync();

        Assert.Equal(0, b.Writes);
        Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(json).RootElement, b.Value));
        Assert.Single(a.Document.Shown);
    }

    [Fact(Timeout = 10_000)]
    public async Task A_write_that_meets_another_viewers_is_applied_again_over_theirs()
    {
        var a = new Core();
        var sa = new SavedTemplatesStore(a, _ui);
        await sa.RefreshAsync();
        // Another viewer saved a template after this one read.
        a.Written("""{"v":1,"templates":{"t":{"name":"Tester","agent":"codex","updated":5}}}""");

        Assert.True(await sa.UpdateAsync(d => d.Save(Reviewer(), 1_000)));

        Assert.Equal(["Reviewer", "Tester"], a.Document.Shown.Select(t => t.Name));
    }
}
