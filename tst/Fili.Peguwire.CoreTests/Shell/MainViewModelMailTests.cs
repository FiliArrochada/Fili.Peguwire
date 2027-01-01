using Fili.Peguwire.Common;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Updates;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fili.Peguwire.UnitTests;

public sealed partial class MainViewModelTests
{
    /// <summary>
    /// A command an agent handed the person (design 35 §4 item 4, D85) reaches the window's notices from the core document,
    /// and its copy button puts it on the clipboard word for word; nothing else is done with it.
    /// </summary>
    [Fact]
    public async Task A_handed_command_is_a_notice_whose_copy_puts_it_on_the_clipboard_as_it_is()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir.Path, "hand-settings.json"));
        var terminals = new TerminalListViewModel(ui);
        var supervisor = new ConnectionSupervisor(new HerdrOptions());
        var connection = new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), settings, ui);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), supervisor, connection, terminals,
            new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), new RecordingActions());
        var asksDocuments = new MemoryDocuments();
        AsksStore? store = null;
        var vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(),
            asksStores: _ => store = new AsksStore(asksDocuments, ui));
        var view = new RecordingShellView();
        vm.Attach(view);
        terminals.Sync(new Dictionary<string, Terminal> { ["t1"] = new() { Address = "t1", State = "live" } });

        const string command = "dotnet run \"H:/scratch/commit.cs\" -- --dry-run";
        asksDocuments.Write(AsksDocument.Empty.With("t1", new Ask { At = 5, By = "t1", Command = command }).ToJson());
        await store!.RefreshAsync();

        var notice = Assert.Single(vm.Asks);
        Assert.Equal(command, notice.Command);
        await notice.Copy.ExecuteAsync(null);
        Assert.Equal(["copy:" + command], view.Did.Where(d => d.StartsWith("copy:", StringComparison.Ordinal)).ToArray());
        // Copying keeps the notice: only Show or Dismiss clears it.
        Assert.Single(vm.Asks);

        // The companion is told what kind of ask waits there, never the command (D84).
        var snapshot = AppCompanionData.Snapshot(machine, terminals.Find("t1")!);
        Assert.Equal("command", snapshot.Asking);
        Assert.DoesNotContain("commit.cs", System.Text.Json.JsonSerializer.Serialize(snapshot), StringComparison.Ordinal);

        // Dismissed: nothing waits.
        await notice.Dismiss.ExecuteAsync(null);
        Assert.Null(AppCompanionData.Snapshot(machine, terminals.Find("t1")!).Asking);
    }

    /// <summary>
    /// The mail's count reaches the rows (design 35 §4 item 3, D84): the view model follows each computer's mail and
    /// sets each row's count when the mail or the terminals change.
    /// </summary>
    [Fact]
    public async Task Each_rows_waiting_mail_follows_the_computers_mail()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir.Path, "mail-settings.json"));
        var terminals = new TerminalListViewModel(ui);
        var supervisor = new ConnectionSupervisor(new HerdrOptions());
        var connection = new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), settings, ui);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), supervisor, connection, terminals,
            new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), new RecordingActions());
        var mailDocuments = new MemoryDocuments();
        MailStore? store = null;
        var vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(),
            mailStores: _ => store = new MailStore(mailDocuments, ui));
        vm.Attach(new RecordingShellView());

        terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = new() { Address = "t1", State = "live", Labels = new Dictionary<string, string> { [TerminalRoles.Label] = "lead" } },
            ["t2"] = new() { Address = "t2", State = "live" },
        });
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        MailDocument Mail(params string[] to) => to.Select((t, i) => new MailMessage { Id = $"m-{i}", To = t, At = now, Kind = "report", Text = "words" })
            .Aggregate(MailDocument.Empty, (d, m) => d.With(m, now));

        mailDocuments.Write(Mail("lead", "t1", "t2").ToJson());
        await store!.RefreshAsync();
        Assert.Equal(2, terminals.Find("t1")!.WaitingMail);
        Assert.Equal(1, terminals.Find("t2")!.WaitingMail);
        // The companion reads the same count (D84).
        Assert.Equal(2, AppCompanionData.Snapshot(machine, terminals.Find("t1")!).MailWaiting);

        // t1 read its inbox: the rows follow the mail.
        mailDocuments.Write(Mail("t2").ToJson());
        await store.RefreshAsync();
        Assert.Equal(0, terminals.Find("t1")!.WaitingMail);
        Assert.Equal(1, terminals.Find("t2")!.WaitingMail);
    }

    /// <summary>
    /// The board reaches the companion as counts on the lead's row (design 38 §3, D84): lanes, items still queued, checks
    /// due; no other row carries them, and they follow the board and who holds the role.
    /// </summary>
    [Fact]
    public async Task The_leads_row_carries_its_boards_counts_for_the_companion_and_follows_the_board()
    {
        var ui = new InlineDispatcher();
        var settings = new SettingsStore(Path.Combine(_dir.Path, "board-settings.json"));
        var terminals = new TerminalListViewModel(ui);
        var supervisor = new ConnectionSupervisor(new HerdrOptions());
        var connection = new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), settings, ui);
        var machine = new Machine(Machine.LocalKey, new ActiveConnection(null), supervisor, connection, terminals,
            new WorkspaceStore(new MemoryDocuments(), ui), new MachinesViewModel(new TestMachines(), ui, NullLogger.Instance), new RecordingActions());
        var boardDocuments = new MemoryDocuments();
        BoardStore? store = null;
        var vm = new MainViewModel(new MachineRegistry(machine), settings, ui, () => new SilentView(), NullLoggerFactory.Instance,
            new UpdatesViewModel(new NoUpdateClient("none"), settings, ui), new NoWindowLauncher(),
            boardStores: _ => store = new BoardStore(boardDocuments, ui));
        vm.Attach(new RecordingShellView());
        Dictionary<string, string> Lead() => new() { [TerminalRoles.Label] = BoardDocument.LeadRole };
        terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = new() { Address = "t1", State = "live", Labels = Lead() },
            ["t2"] = new() { Address = "t2", State = "live" },
        });
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        // Two lanes; three items, one given; one check due, one later.
        var board = BoardDocument.Empty.Lane("tests", "worker").Next!.Lane("docs", null).Next!
            .Queue("tests", "parser", null).Next!.Queue("tests", "cache", null).Next!.Queue("docs", "guide", null).Next!
            .Give("tests", "1", "t2", now).Next!
            .Check("now", now - 1).Next!.Check("later", now + 3_600_000).Next!;

        boardDocuments.Write(board.ToJson());
        await store!.RefreshAsync();

        Assert.Equal(new Fili.Peguwire.Companion.Tools.BoardCounts(2, 2, 1), AppCompanionData.Snapshot(machine, terminals.Find("t1")!).Board);
        Assert.Null(AppCompanionData.Snapshot(machine, terminals.Find("t2")!).Board);

        // The role moves to t2: the counts go with it.
        terminals.Sync(new Dictionary<string, Terminal>
        {
            ["t1"] = new() { Address = "t1", State = "live" },
            ["t2"] = new() { Address = "t2", State = "live", Labels = Lead() },
        });
        Assert.Null(terminals.Find("t1")!.Board);
        Assert.Equal(new Fili.Peguwire.Companion.Tools.BoardCounts(2, 2, 1), terminals.Find("t2")!.Board);

        // The lead cleared its board: nothing to count.
        boardDocuments.Write(BoardDocument.Empty.ToJson());
        await store.RefreshAsync();
        Assert.Equal(new Fili.Peguwire.Companion.Tools.BoardCounts(0, 0, 0), terminals.Find("t2")!.Board);
    }
}
