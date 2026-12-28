using System.Text.Json;
using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>The layout verbs' core over a real connection: a clash is a "no", a refusal is the core's reason, never a throw.</summary>
public sealed class HerdrLayoutCoreTests
{
    static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public async Task A_write_with_a_stale_version_is_a_clash_not_an_error_here_and_on_a_linked_computer()
    {
        await using var scripted = new ScriptedCore();
        scripted.Put("peguwire.mail", """{"v":1}""");
        await using var connection = await scripted.ConnectAsync();
        var core = new HerdrLayoutCore(connection);
        var cancel = TestContext.Current.CancellationToken;

        var (value, version) = await core.GetAsync("peguwire.mail", cancel);
        Assert.Equal((1, 1UL), (value.GetProperty("v").GetInt32(), version));

        Assert.False(await core.TrySetAsync("peguwire.mail", Json("""{"v":2}"""), 0, cancel));
        Assert.True(await core.TrySetAsync("peguwire.mail", Json("""{"v":2}"""), 1, cancel));
        Assert.False(await core.TrySetOnAsync("peguwire.mail", Json("""{"v":3}"""), 1, "desk", cancel));
        Assert.True(await core.TrySetOnAsync("peguwire.mail", Json("""{"v":3}"""), 2, "desk", cancel));

        var (there, thereVersion) = await core.GetOnAsync("peguwire.mail", "desk", cancel);
        Assert.Equal((3, 3UL), (there.GetProperty("v").GetInt32(), thereVersion));
    }

    [Fact]
    public async Task A_wait_wakes_on_its_own_documents_and_terminal_only_and_ends_with_the_connection()
    {
        var scripted = new ScriptedCore();
        await using var connection = await scripted.ConnectAsync();
        var cancel = TestContext.Current.CancellationToken;
        await using var changes = await new HerdrLayoutCore(connection).WatchAsync([MailDocument.Name], "t1", cancel);

        await scripted.SendEventAsync("title", """{"title":"x"}""", terminal: "t2");
        await scripted.SendEventAsync("doc", """{"name":"peguwire","version":4}""");
        var next = changes.NextAsync(cancel);
        await Task.Delay(100, cancel);
        Assert.False(next.IsCompleted, "woke for another terminal or another document");

        await scripted.SendEventAsync("doc", $$"""{"name":"{{MailDocument.Name}}","version":2}""");
        Assert.True(await next.WaitAsync(TimeSpan.FromSeconds(5), cancel));
        await scripted.SendEventAsync("finished", """{"reason":"exited","exit_code":0}""", terminal: "t1");
        Assert.True(await changes.NextAsync(cancel).WaitAsync(TimeSpan.FromSeconds(5), cancel));

        await scripted.DisposeAsync();
        Assert.False(await changes.NextAsync(cancel).WaitAsync(TimeSpan.FromSeconds(5), cancel));
    }

    [Fact]
    public async Task A_start_or_a_removal_the_core_refuses_gives_its_reason()
    {
        await using var scripted = new ScriptedCore();
        await using var connection = await scripted.ConnectAsync();
        var core = new HerdrLayoutCore(connection);
        var cancel = TestContext.Current.CancellationToken;
        var options = new TerminalRunOptions { Argv = ["sh"] };

        scripted.Answers["terminal.run"] = _ => new(ScriptedCore.TerminalJson("t7"));
        scripted.Answers["terminal.rm"] = _ => new("""{"removed":"t4"}""");
        Assert.Equal(("t7", (string?)null), await core.RunAsync(options, cancel));
        Assert.Null(await core.RemoveAsync("t4", cancel));

        scripted.Answers["terminal.run"] = _ => ScriptedCore.Scripted.Fails("spawn_failed");
        scripted.Answers["terminal.rm"] = _ => ScriptedCore.Scripted.Fails("not_finished");
        var (address, error) = await core.RunAsync(options, cancel);
        Assert.Null(address);
        Assert.Contains("spawn_failed", error);
        Assert.Contains("not_finished", await core.RemoveAsync("t4", cancel));
    }
}
