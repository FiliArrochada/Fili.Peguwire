using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The person's questions in the app (design 39 §3, D117): a notice with a button per option and maybe a box for their
/// own words; the answer is the one message the app writes, then the ask is cleared, and nothing is cleared unanswered.
/// </summary>
[Collection("LanguageSwitch")]
public sealed class AskQuestionTests : IAsyncDisposable
{
    const long Now = 1_800_000_000_000;
    const string Question = "Which cache should the parser use?";

    readonly TempFolder _dir = new("peguwire-questions-");
    readonly InlineDispatcher _ui = new();
    readonly SettingsStore _settings;
    readonly List<Machine> _made = [];
    readonly List<string> _opened = [];
    readonly List<string> _errors = [];
    readonly MemoryDocuments _asksDocuments = new(), _mailDocuments = new();

    public AskQuestionTests() => _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));

    public async ValueTask DisposeAsync()
    {
        foreach (var machine in _made)
            await machine.Supervisor.DisposeAsync();
        _dir.Dispose();
    }

    Machine Make(params string[] terminals)
    {
        var supervisor = new ConnectionSupervisor(new HerdrOptions());
        var active = new ActiveConnection(null);
        var machine = new Machine(Machine.LocalKey, active, supervisor, new ConnectionViewModel(supervisor, Options.Create(new HerdrOptions()), _settings, _ui, active),
            new TerminalListViewModel(_ui), new WorkspaceStore(new MemoryDocuments(), _ui),
            new MachinesViewModel(new TestMachines(), _ui, NullLogger.Instance), new RecordingActions());
        machine.Terminals.Sync(terminals.ToDictionary(t => t, t => new Terminal { Address = t, State = "live" }));
        _made.Add(machine);
        return machine;
    }

    static Ask Asked(bool own = false, long at = 5) =>
        new() { At = at, By = "t1", Question = Question, Options = ["Memory", "Disk"], Own = own ? true : null };

    async Task<AskList> Shown(Ask ask, bool withMail = true)
    {
        _asksDocuments.Write(AsksDocument.Empty.With("t1", ask).ToJson());
        var asks = new AsksStore(_asksDocuments, _ui);
        var list = new AskList(item => { _opened.Add(item.Address); return Task.CompletedTask; }, _errors.Add, now: () => Now);
        list.Follow(Make("t1"), asks, withMail ? new MailStore(_mailDocuments, _ui) : null);
        await asks.RefreshAsync();
        return list;
    }

    MailDocument Mail => MailDocument.Parse(_mailDocuments.Value);
    AsksDocument Asks => AsksDocument.Parse(_asksDocuments.Value);

    [Fact]
    public async Task A_question_shows_its_words_and_a_button_per_option_and_spoken_says_what_an_answer_is()
    {
        var notice = Assert.Single((await Shown(Asked())).Items);

        Assert.True(notice.HasQuestion);
        Assert.Equal(Question, notice.Question);
        Assert.Equal(["Memory", "Disk"], notice.Options.Select(o => o.Label));
        Assert.False(notice.Own);
        Assert.Equal(Fmt(Tr.Ask_QuestionTitle, notice.Terminal), notice.Title);
        Assert.Equal(string.Join(": ", notice.Title, Question, Tr.Ask_AnswerNote), notice.Spoken);
    }

    [Fact]
    public async Task Choosing_an_option_sends_it_from_the_person_naming_the_question_then_clears_the_ask()
    {
        var notice = Assert.Single((await Shown(Asked())).Items);

        await notice.Options[1].Choose.ExecuteAsync(null);

        var answer = Assert.Single(Mail.Messages);
        Assert.Equal(("t1", MailDocument.Person, MailDocument.Answer, "Disk", Question, Now), (answer.To, answer.From, answer.Kind, answer.Text, answer.Re, answer.At));
        Assert.StartsWith("m-", answer.Id);
        Assert.Empty(Asks.Asks);
        Assert.Empty(_errors);
        Assert.Empty(_opened);    // answering shows nothing
    }

    [Fact]
    public async Task Own_words_are_sent_trimmed_only_once_there_are_some()
    {
        var notice = Assert.Single((await Shown(Asked(own: true))).Items);
        Assert.True(notice.Own);
        Assert.False(notice.SendOwn.CanExecute(null));

        notice.OwnWords = "   ";
        Assert.False(notice.SendOwn.CanExecute(null));
        notice.OwnWords = new string('x', MailDocument.MaxText + 1);
        Assert.False(notice.SendOwn.CanExecute(null));
        notice.OwnWords = "  Neither: use the database ";
        Assert.True(notice.SendOwn.CanExecute(null));

        await notice.SendOwn.ExecuteAsync(null);

        Assert.Equal("Neither: use the database", Assert.Single(Mail.Messages).Text);
        Assert.Empty(Asks.Asks);
    }

    [Fact]
    public async Task Without_own_no_words_can_be_sent()
    {
        var notice = Assert.Single((await Shown(Asked())).Items);
        notice.OwnWords = "my words";

        Assert.False(notice.SendOwn.CanExecute(null));
    }

    [Fact]
    public async Task An_answer_not_sent_says_so_and_keeps_the_question()
    {
        var notice = Assert.Single((await Shown(Asked())).Items);
        _mailDocuments.Away = true;

        await notice.Options[0].Choose.ExecuteAsync(null);

        Assert.Equal([Tr.Ask_AnswerNotSent], _errors);
        Assert.True(Asks.Asks.ContainsKey("t1"));
    }

    [Fact]
    public async Task Mail_a_newer_build_wrote_is_never_written_and_the_question_stays()
    {
        _mailDocuments.Write("""{"v":2,"messages":[]}""");
        var notice = Assert.Single((await Shown(Asked())).Items);

        await notice.Options[0].Choose.ExecuteAsync(null);

        Assert.Equal(0, _mailDocuments.Attempts);
        Assert.Equal([Tr.Ask_AnswerNotSent], _errors);
        Assert.True(Asks.Asks.ContainsKey("t1"));
    }

    [Fact]
    public async Task A_clash_with_other_mail_is_read_and_the_answer_added_to_it()
    {
        var notice = Assert.Single((await Shown(Asked())).Items);
        _mailDocuments.WritesFirst(_ => MailDocument.Empty.With(new MailMessage { Id = "m-other", To = "t2", At = Now, Text = "a report" }, Now).ToJson());

        await notice.Options[0].Choose.ExecuteAsync(null);

        Assert.Equal(["m-other", "Memory"], Mail.Messages.Select(m => m.Kind == MailDocument.Answer ? m.Text : m.Id));
    }

    [Fact]
    public async Task Show_opens_the_terminal_and_keeps_the_question_and_dismiss_clears_it_unanswered()
    {
        var list = await Shown(Asked());
        var notice = Assert.Single(list.Items);

        await notice.Show.ExecuteAsync(null);
        Assert.Equal(["t1"], _opened);
        Assert.True(Asks.Asks.ContainsKey("t1"));

        await notice.Dismiss.ExecuteAsync(null);
        Assert.Empty(Asks.Asks);
        Assert.Empty(Mail.Messages);
    }

    [Fact]
    public async Task Where_the_mail_cannot_be_written_a_question_is_an_ask_to_look()
    {
        var notice = Assert.Single((await Shown(Asked(), withMail: false)).Items);

        Assert.False(notice.HasQuestion);
        Assert.Empty(notice.Options);
        Assert.Equal(Fmt(Tr.Ask_Title, notice.Terminal), notice.Title);
        await notice.Show.ExecuteAsync(null);
        Assert.Empty(Asks.Asks);   // shown as any ask: shown and cleared
    }

    [Fact]
    public async Task A_notice_answers_only_a_question_says_when_words_can_be_sent_and_sends_them_trimmed()
    {
        var sent = new List<string>();
        Task Answer(string text) { sent.Add(text); return Task.CompletedTask; }

        var look = new AskNotice("k1", "helper", new Ask { At = 1, Note = "look here" }, () => Task.CompletedTask, () => Task.CompletedTask, answer: Answer);
        Assert.False(look.HasQuestion);
        Assert.Empty(look.Options);

        var notice = new AskNotice("k2", "helper", Asked(own: true), () => Task.CompletedTask, () => Task.CompletedTask, answer: Answer);
        var raised = 0;
        notice.SendOwn.CanExecuteChanged += (_, _) => raised++;
        notice.OwnWords = "  Neither ";
        Assert.Equal(1, raised);                       // or the send button stays greyed out

        await notice.SendOwn.ExecuteAsync(null);
        Assert.Equal(["Neither"], sent);
    }

    [Fact]
    public async Task A_question_that_does_not_read_is_never_shown_as_one()
    {
        var bad = Asked() with { Options = ["Only one"] };
        _asksDocuments.Write("""{"v":1,"asks":{"t1":{"at":5,"by":"t1","question":"Which?","options":["Only one"]}}}""");
        var asks = new AsksStore(_asksDocuments, _ui);
        var list = new AskList(_ => Task.CompletedTask, _errors.Add);
        list.Follow(Make("t1"), asks, new MailStore(_mailDocuments, _ui));
        await asks.RefreshAsync();

        Assert.Equal("look", bad.Wants);
        Assert.False(Assert.Single(list.Items).HasQuestion);
    }
}
