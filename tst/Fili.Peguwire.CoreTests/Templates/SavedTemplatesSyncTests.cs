using System.Text.Json;
using Fili.Peguwire.Templates;
using Fili.Peguwire.Workspaces;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Saved templates on every computer (design 33 §4.5): one store per core, and the sync that shows them merged and
/// brings each copy to the merge, so a template saved on one computer reaches the others as they connect.
/// </summary>
public sealed class SavedTemplatesSyncTests
{
    sealed class Clock(long ms) : TimeProvider
    {
        public long Ms { get; set; } = ms;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeMilliseconds(Ms);
    }

    readonly InlineDispatcher _ui = new();
    readonly Clock _clock = new(1_000);

    /// <summary>The templates a core holds.</summary>
    static SavedTemplatesDocument Saved(MemoryDocuments core) => SavedTemplatesDocument.Parse(core.Value);

    static SavedTemplate Reviewer(string id = "r") => new() { Id = id, Name = "Reviewer", Agent = "claude", Options = "--model opus", Instructions = "Read only." };

    [Fact(Timeout = 10_000)]
    public async Task A_template_saved_reaches_every_connected_computer()
    {
        MemoryDocuments a = new(), b = new();
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sa.RefreshAsync();
        await sb.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);

        Assert.True(await sync.SaveAsync(Reviewer()));
        await sync.KeepInStepAsync();

        Assert.Equal("Reviewer", Assert.Single(Saved(a).Shown).Name);
        Assert.Equal("Reviewer", Assert.Single(Saved(b).Shown).Name);
        // One record, the same on both: dated once, not once per copy.
        Assert.Equal((1_000L, 1_000L), (Saved(a).Templates["r"].Updated, Saved(b).Templates["r"].Updated));
        Assert.Equal(["Reviewer"], sync.Shown.Select(t => t.Name));
    }

    [Fact(Timeout = 10_000)]
    public async Task A_computer_that_connects_later_gets_what_it_lacks_and_gives_what_it_has()
    {
        MemoryDocuments a = new(), b = new();
        b.Write("""{"v":1,"templates":{"t":{"name":"Tester","agent":"codex","updated":5}}}""");
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sa.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);
        await sync.SaveAsync(Reviewer());

        await sb.RefreshAsync(); // b connects: the sync brings each copy to the merge
        await sync.KeepInStepAsync();

        Assert.Equal(["Reviewer", "Tester"], Saved(a).Shown.Select(t => t.Name));
        Assert.Equal(["Reviewer", "Tester"], Saved(b).Shown.Select(t => t.Name));
        Assert.Equal(["Reviewer", "Tester"], sync.Shown.Select(t => t.Name));
    }

    [Fact(Timeout = 10_000)]
    public async Task Copies_that_agree_are_not_written_again()
    {
        MemoryDocuments a = new(), b = new();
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
        MemoryDocuments a = new(), b = new();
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
        Assert.Empty(Saved(b).Shown);
        Assert.True(Saved(b).Templates["r"].Deleted);
    }

    [Fact(Timeout = 10_000)]
    public async Task A_computer_that_went_away_no_longer_counts_until_it_is_read_again()
    {
        MemoryDocuments a = new(), b = new();
        b.Write("""{"v":1,"templates":{"t":{"name":"Tester","agent":"codex","updated":5}}}""");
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
        Assert.Equal(["Reviewer"], Saved(a).Shown.Select(t => t.Name)); // nothing of b's copy is taken from memory
    }

    [Fact(Timeout = 10_000)]
    public async Task Nothing_is_saved_where_no_computer_is_connected()
    {
        var a = new MemoryDocuments { Away = true };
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
        MemoryDocuments a = new(), b = new();
        b.Write(json);
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sa.RefreshAsync();
        await sb.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);

        Assert.True(sb.IsReadOnly);
        Assert.True(await sync.SaveAsync(Reviewer()));
        await sync.KeepInStepAsync();

        Assert.Equal(0, b.Writes);
        Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(json).RootElement, b.Value));
        Assert.Single(Saved(a).Shown);
    }

    [Fact(Timeout = 10_000)]
    public async Task A_write_that_meets_another_viewers_is_applied_again_over_theirs()
    {
        var a = new MemoryDocuments();
        var sa = new SavedTemplatesStore(a, _ui);
        await sa.RefreshAsync();
        // Another viewer saved a template after this one read.
        a.Write("""{"v":1,"templates":{"t":{"name":"Tester","agent":"codex","updated":5}}}""");

        Assert.True(await sa.UpdateAsync(d => d.Save(Reviewer(), 1_000)));

        Assert.Equal(["Reviewer", "Tester"], Saved(a).Shown.Select(t => t.Name));
    }

    [Fact(Timeout = 10_000)]
    public async Task What_the_store_logs_names_the_saved_templates_and_goes_to_the_logger_it_was_given()
    {
        var log = new RecordingLogger();
        var a = new MemoryDocuments { Away = true };
        var sa = new SavedTemplatesStore(a, _ui, log);

        await sa.RefreshAsync();
        a.Away = false;
        a.Write("""["not","templates"]""");
        await sa.RefreshAsync();

        Assert.Contains(log.Lines, l => l.Text == "Saved templates not read: not connected");
        Assert.Contains(log.Lines, l => l.Level == LogLevel.Warning && l.Text.Contains("not in a shape this build reads"));
    }

    [Fact(Timeout = 10_000)]
    public async Task A_store_tells_its_listeners_until_they_leave_and_its_core_going_away_is_told_on_the_ui_thread()
    {
        var posted = new List<Action>();
        void RunPosted() { foreach (var p in posted.ToList()) p(); posted.Clear(); }
        var sa = new SavedTemplatesStore(new MemoryDocuments(), new QueuedDispatcher(posted));
        var told = 0;
        void Listen() => told++;
        sa.Changed += Listen;
        await sa.RefreshAsync();
        RunPosted();
        var before = told;
        Assert.True(before > 0);

        sa.Lost();
        Assert.Equal(before, told); // not at once: the caller is not on the UI thread
        RunPosted();
        Assert.Equal(before + 1, told);

        sa.Changed -= Listen;
        sa.Lost();
        RunPosted();
        Assert.Equal(before + 1, told);
    }

    [Fact(Timeout = 10_000)]
    public async Task The_first_call_brings_copies_that_differ_to_their_merge()
    {
        MemoryDocuments a = new(), b = new();
        a.Write("""{"v":1,"templates":{"t":{"name":"Tester","agent":"codex","updated":5}}}""");
        b.Write("""{"v":1,"templates":{"r":{"name":"Reviewer","agent":"claude","updated":6}}}""");
        SavedTemplatesStore sa = new(a, _ui), sb = new(b, _ui);
        await sa.RefreshAsync();
        await sb.RefreshAsync();
        var sync = new SavedTemplatesSync(() => [sa, sb], _clock);

        await sync.KeepInStepAsync();

        Assert.Equal(["Reviewer", "Tester"], Saved(a).Shown.Select(t => t.Name));
        Assert.Equal(["Reviewer", "Tester"], Saved(b).Shown.Select(t => t.Name));
    }

    [Fact(Timeout = 10_000)]
    public async Task The_sync_tells_once_for_each_change_of_a_copy_from_the_start_however_often_it_is_asked_to_watch()
    {
        var a = new MemoryDocuments();
        var sa = new SavedTemplatesStore(a, _ui);
        var sync = new SavedTemplatesSync(() => [sa], _clock);
        var told = 0;
        sync.Changed += () => told++;

        await sa.RefreshAsync();
        Assert.Equal(1, told);

        sync.Watch();
        sync.Watch();
        a.Write("""{"v":1,"templates":{"t":{"name":"Tester","agent":"codex","updated":5}}}""");
        await sa.RefreshAsync();
        Assert.Equal(2, told);
    }
}
