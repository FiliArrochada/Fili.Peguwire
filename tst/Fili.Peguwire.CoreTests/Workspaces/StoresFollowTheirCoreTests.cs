using System.Globalization;
using Fili.Peguwire.Pasture;
using Fili.Peguwire.Templates;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.UnitTests.Workspaces;

/// <summary>
/// The stores the reporter's documents feed, over a real connection to a scripted core: each reads its document when
/// the core connects, again only when the core says that document changed, and forgets it when the core goes.
/// </summary>
public sealed class StoresFollowTheirCoreTests
{
    /// <summary>
    /// <paramref name="make"/> builds the store over a supervisor and gives back what it holds, as one word. A store
    /// made before the core connects and one made after both follow it.
    /// </summary>
    static async Task FollowsItsCore(string name, string[] versions, string[] words, Func<ConnectionSupervisor, Func<string>> make, bool forgets = true)
    {
        await using var core = new ScriptedCore();
        core.Put(name, versions[0]);
        var supervisor = new ConnectionSupervisor(new HerdrOptions { Carrier = core.Transport, FirstAttempts = 1 });
        await using (supervisor)
        {
            var early = make(supervisor);
            supervisor.Start();
            await Eventually.WaitAsync(() => early() == words[0]);
            await Eventually.WaitAsync(() => supervisor.Mirror is not null);
            var late = make(supervisor);
            await Eventually.WaitAsync(() => late() == words[0]);

            await core.PutAndAnnounceAsync(name, versions[1]);
            await Eventually.WaitAsync(() => early() == words[1] && late() == words[1]);

            // Changes to other documents and to terminals are not this store's: only its own document's change is read.
            int Gets()
            {
                lock (core.Calls)
                    return core.Calls.Count(c => c == "doc.get");
            }
            var gets = Gets();
            await core.SendEventAsync("doc", """{"name":"peguwire.other","version":9}""");
            await core.SendEventAsync("title", """{"title":"x"}""", terminal: "t1");
            await Task.Delay(200, TestContext.Current.CancellationToken);
            Assert.Equal(gets, Gets()); // nothing read for them

            await core.PutAndAnnounceAsync(name, versions[2]);
            await Eventually.WaitAsync(() => early() == words[2] && late() == words[2]);
            Assert.Equal(gets + 2, Gets()); // one read each, for its own document's change

            await core.DisposeAsync(); // the core goes: what it held goes with it, or stays shown until it is back
            if (forgets)
                await Eventually.WaitAsync(() => early() == "" && late() == "");
            else
            {
                await Task.Delay(200, TestContext.Current.CancellationToken);
                Assert.Equal((words[2], words[2]), (early(), late()));
            }
        }
    }

    [Fact]
    public Task The_board_follows_its_core() => FollowsItsCore(BoardDocument.Name,
        [Board("adding tests"), Board("fixing the build"), Board("done")], ["adding tests", "fixing the build", "done"],
        supervisor =>
        {
            var store = new BoardStore(supervisor, new InlineDispatcher());
            return () => store.Document.Tasks.TryGetValue("t2", out var task) ? task.Text : "";
        });

    [Fact]
    public Task The_mail_follows_its_core() => FollowsItsCore(MailDocument.Name,
        [Mail("one"), Mail("two"), Mail("three")], ["one", "two", "three"],
        supervisor =>
        {
            var store = new MailStore(supervisor, new InlineDispatcher());
            return () => store.Document.Messages.Count == 0 ? "" : store.Document.Messages[0].Text;
        });

    [Fact]
    public Task The_asks_follow_their_core() => FollowsItsCore(AsksDocument.Name,
        [Asks("one"), Asks("two"), Asks("three")], ["one", "two", "three"],
        supervisor =>
        {
            var store = new AsksStore(supervisor, new InlineDispatcher());
            return () => store.Document.Asks.TryGetValue("t2", out var ask) ? ask.Note ?? "" : "";
        });

    [Fact]
    public Task The_leases_follow_their_core() => FollowsItsCore(LeasesDocument.Name,
        [Lease("t1"), Lease("t2"), Lease("t3")], ["t1", "t2", "t3"],
        supervisor =>
        {
            var store = new LeasesStore(supervisor, new InlineDispatcher());
            return () => store.Document.Leases.TryGetValue("stryker", out var lease) ? lease.Holder ?? "" : "";
        });

    [Fact]
    public Task Saved_templates_follow_their_core() => FollowsItsCore(SavedTemplatesDocument.Name,
        [Template("one"), Template("two"), Template("three")], ["one", "two", "three"],
        supervisor =>
        {
            var store = new SavedTemplatesStore(supervisor, new InlineDispatcher());
            return () => store.IsLoaded && store.Document.Shown.Count > 0 ? store.Document.Shown[0].Name : "";
        });

    // The layout and the flock stay shown while their core is away: a reconnect reads them again.
    [Fact]
    public Task The_layout_follows_its_core() => FollowsItsCore(WorkspaceDocument.Name,
        ["{}", "{}", "{}"], ["1", "2", "3"],
        supervisor =>
        {
            var store = new WorkspaceStore(supervisor, new InlineDispatcher(), NullLogger<WorkspaceStore>.Instance);
            return () => store.IsLoaded ? store.Version.ToString(CultureInfo.InvariantCulture) : "";
        }, forgets: false);

    [Fact]
    public Task The_flock_follows_its_core() => FollowsItsCore(FlockDocument.Name,
        ["{}", "{}", "{}"], ["1", "2", "3"],
        supervisor =>
        {
            var store = new FlockStore(supervisor, new RecordingActions(), new InlineDispatcher(), NullLogger<FlockStore>.Instance);
            return () => store.IsLoaded ? store.Version.ToString(CultureInfo.InvariantCulture) : "";
        }, forgets: false);

    [Fact]
    public async Task A_layout_write_that_meets_another_viewers_on_the_core_is_applied_again_over_theirs()
    {
        await using var core = new ScriptedCore();
        core.Put(WorkspaceDocument.Name, "{}");
        var supervisor = new ConnectionSupervisor(new HerdrOptions { Carrier = core.Transport, FirstAttempts = 1 });
        await using (supervisor)
        {
            var store = new WorkspaceStore(supervisor, new InlineDispatcher(), NullLogger<WorkspaceStore>.Instance);
            supervisor.Start();
            await Eventually.WaitAsync(() => store.IsLoaded);
            // Another viewer wrote after this one read, and the core has not said so yet: the write is a conflict.
            core.Put(WorkspaceDocument.Name, WorkspaceDocument.Empty.AddWorkspace("o", "Other", "t").ToJson().GetRawText());

            Assert.True(await store.UpdateAsync(d => d.AddWorkspace("w", "W", "t")));

            Assert.Equal(["Other", "W"], store.Document.Workspaces.Select(w => w.Name).Order());
        }
    }

    static string Template(string name) =>
        SavedTemplatesDocument.Empty.Save(new SavedTemplate { Id = "x1", Name = name, Agent = "claude" }, Now).ToJson().GetRawText();

    const long Now = 1_800_000_000_000;

    static string Board(string task) => BoardDocument.Empty.WithTask("t2", task, 1).ToJson().GetRawText();

    static string Mail(string text) =>
        MailDocument.Parse(default).With(new MailMessage { Id = "m-" + text, To = "t1", At = Now, Kind = "report", Text = text }, Now).ToJson().GetRawText();

    static string Lease(string who) =>
        LeasesDocument.Empty.Take("stryker", who, 3_600_000, 0, null, new HashSet<string> { who }, Now, queue: false).Next!.ToJson().GetRawText();

    static string Asks(string note) => AsksDocument.Empty.With("t2", new Ask { At = Now, Note = note }).ToJson().GetRawText();
}
