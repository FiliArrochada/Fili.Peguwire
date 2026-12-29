using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Briefings;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Localization;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>The briefing (FR-2, F1) and BR5's answers (FR-1, FR-3 as BR5; 16 § 3a).</summary>
public sealed class BriefingTests
{
    const long Since = 1_800_000_000_000, Now = Since + 3_600_000;

    static TerminalSnapshot T(int n, string? state = null, long? waiting = null, bool ended = false, string? session = null, string? name = null) => new()
    {
        Computer = "core-a",
        Address = $"t{n}",
        Number = n,
        LayoutName = name,
        State = state,
        WaitingSince = waiting,
        Ended = ended,
        EndReason = ended ? "exited" : null,
        ExitCode = ended ? 0 : null,
        Agent = session is null ? null : new AgentRecord { Agent = "claude", Session = session },
    };

    static HistoryEntry H(string session, long start, long end) => new() { Agent = "claude", Session = session, Start = start, End = end, Turns = 3 };

    [Fact]
    public void The_briefing_says_each_thing_once_in_its_section_and_order()
    {
        var terminals = new[]
        {
            T(1, "working", session: "s1"),
            T(2, "blocked", waiting: Since + 600_000, session: "s2"),
            T(3, "blocked", waiting: Since - 600_000), // waiting longer: first
            T(4, ended: true, session: "s4"),
            T(5) with { Agent = new AgentRecord { Agent = "codex", Limits = [new UsageLimit("5h", 300, 100, Now + 60_000), new UsageLimit("7d", 10080, 20, Since + 1)] } },
            T(6) with { Agent = new AgentRecord { Agent = "codex", Limits = [new UsageLimit("5h", 300, 100, Now + 60_000)] } }, // the same window again
        };
        var history = new[]
        {
            H("s1", 1, Since + 10), H("s1", 1, Since + 20), // the same session, kept once at its newest end
            H("s2", 1, Since + 30), // waiting: said there
            H("s4", 1, Since + 40), // ended: said there
            H("s5", 1, Since - 1), // before the person last looked
            H("s6", 5, Since + 50),
        };
        var advice = new[] { new AdviceSnapshot("stuck", "t1", Since + 5), new AdviceSnapshot("stuck", "t1", Since + 5), new AdviceSnapshot("fresh", "t2", Since + 1) };

        var b = BriefingBuilder.Build(terminals, history, advice, Since, Now);

        Assert.Equal(["t3", "t2"], b.Waiting.Select(t => t.Address));
        Assert.Equal(["t4"], b.Ended.Select(t => t.Address));
        Assert.Equal([("s6", 5L), ("s1", 1L)], b.Finished.Select(h => (h.Session!, h.Start))); // ids as the archive's, newest first
        Assert.Equal(Since + 20, b.Finished[1].End);
        Assert.Equal([("codex", "7d", true), ("codex", "5h", false)], b.Resets.Select(r => (r.Agent, r.Limit.Name, r.Passed)));
        Assert.Equal([("fresh", "t2"), ("stuck", "t1")], b.Advice.Select(a => (a.Kind, a.Terminal)));
        Assert.Equal(9, b.Count);
        Assert.True(BriefingBuilder.Build([], [], [], Since, Now).IsEmpty);
    }

    FakeData Data()
    {
        var data = new FakeData { Now = Now };
        data.Terminals.AddRange([T(2, "blocked", waiting: Now - 5 * 60_000, name: "build"), T(4, ended: true)]);
        data.History.Add(H("s9", 1, Since + 60_000));
        data.Advice.Add(new AdviceSnapshot("stuck", "t2", Since));
        return data;
    }

    [Fact]
    public async Task BR5_answers_every_question_from_code()
    {
        var br5 = new Br5Brain(Data(), () => Since);

        Assert.Equal(Fmt(Tr.Companion_Waits, "build", 5), await br5.AnswerAsync(Br5Question.NeedsMe, default));
        var finished = await br5.AnswerAsync(Br5Question.Finished, default);
        Assert.Contains(Fmt(Tr.Companion_Ended, Fmt(Tr.Companion_TerminalN, 4), Fili.Peguwire.Terminals.TerminalDisplayRules.EndedText("exited", 0)), finished, StringComparison.Ordinal);
        Assert.Contains("claude", finished, StringComparison.Ordinal);
        Assert.Equal(Fmt(Tr.Companion_AdviceFor, "build", Tr.Compare_AdviceStuck), await br5.AnswerAsync(Br5Question.Advice, default));
        Assert.Equal(Tr.Companion_NoUsage, await br5.AnswerAsync(Br5Question.Usage, default));
        Assert.Equal(4, (await br5.AnswerAsync(Br5Question.Briefing, default)).Split('\n').Length); // waiting, ended, finished, advice

        var quiet = new Br5Brain(new FakeData { Now = Now }, () => Since);
        Assert.Equal(Tr.Companion_NobodyWaits, await quiet.AnswerAsync(Br5Question.NeedsMe, default));
        Assert.Equal(Tr.Companion_BriefingEmpty, await quiet.AnswerAsync(Br5Question.Briefing, default));
    }

    /// <summary>
    /// "Who needs me?" also names what agents ask of the person and how much mail waits for a terminal (design 35,
    /// D84): by terminal and kind, never the words.
    /// </summary>
    [Fact]
    public async Task BR5_says_who_asks_for_the_person_and_where_mail_waits_never_the_words()
    {
        var data = new FakeData { Now = Now };
        data.Terminals.Add(T(3, name: "helper") with { Asking = "command" });
        data.Terminals.Add(T(1, name: "lead") with { MailWaiting = 2 });
        data.Terminals.Add(T(2, name: "worker") with { Asking = "look", MailWaiting = 1 });
        data.Terminals.Add(T(5, name: "desk") with { Asking = "link" });
        data.Terminals.Add(T(6, name: "gone", ended: true) with { Asking = "look", MailWaiting = 4 });  // ended: nothing waits there
        data.Terminals.Add(T(7, name: "odd") with { Asking = "something else" });
        var answer = await new Br5Brain(data, () => Since).AnswerAsync(Br5Question.NeedsMe, default);
        Assert.Equal(
            [
                Fmt(Tr.Ask_Title, "worker"),
                Fmt(Tr.Ask_CommandTitle, "helper"),
                Fmt(Tr.Companion_AsksLink, "desk"),
                Fmt(Tr.Agent_AlertLine, "lead", Fmt(Tr.Mail_WaitingMany, 2)),
                Fmt(Tr.Agent_AlertLine, "worker", Tr.Mail_WaitingOne),
            ],
            answer.Split('\n'));
    }

    /// <summary>A question waiting (design 39 Â§3) is named as one, by terminal, never its words.</summary>
    [Fact]
    public async Task BR5_says_who_asks_the_person_a_question()
    {
        var data = new FakeData { Now = Now };
        data.Terminals.Add(T(4, name: "api") with { Asking = "question" });
        var answer = await new Br5Brain(data, () => Since).AnswerAsync(Br5Question.NeedsMe, default);
        Assert.Equal(Fmt(Tr.Ask_QuestionTitle, "api"), answer);
    }

    [Theory]
    [InlineData("who needs me right now?")]
    [InlineData("anything WAITING")]
    [InlineData("what finished")]
    [InlineData("is any agent stuck?")]
    [InlineData("when do the limits reset")]
    [InlineData("write me a poem")]
    public async Task Typed_words_are_never_matched_and_get_the_list_of_buttons(string words)
    {
        Assert.Null(Br5Brain.Of(words)); // buttons only (D67): no keyword guessing
        var answer = await new Br5Brain(Data(), () => Since).TurnAsync(words, null!, null!, default);
        Assert.True(answer.Answered);
        Assert.Equal(Br5Brain.Unknown(), answer.Text);
    }

    [Fact]
    public async Task Each_button_asks_its_own_question()
    {
        var br5 = new Br5Brain(Data(), () => Since);
        foreach (var question in Br5Brain.Questions)
        {
            Assert.Equal(question, Br5Brain.Of(Br5Brain.Label(question)));
            Assert.Equal(question, Br5Brain.Of("  " + Br5Brain.Label(question) + " ")); // a spoken label may come with spaces
            var answer = await br5.TurnAsync(Br5Brain.Label(question), null!, null!, default);
            Assert.Equal(await br5.AnswerAsync(question, default), answer.Text);
        }
    }
}

[Collection(nameof(LanguageSwitch))]
public sealed class Br5LanguageTests
{
    [Theory]
    [InlineData("eng", "Who needs me?", "What finished?", "Is an agent stuck?", "When do the limits reset?")]
    [InlineData("por", "Quem é que precisa de mim?", "O que terminou?", "Há algum agente preso?", "Quando é que os limites são repostos?")]
    [InlineData("spa", "¿Quién me necesita?", "¿Qué terminó?", "¿Hay algún agente atascado?", "¿Cuándo se reinician los límites?")]
    [InlineData("fra", "Qui a besoin de moi ?", "Qu’est-ce qui est terminé ?", "Un agent est-il coincé ?", "Quand les limites sont-elles réinitialisées ?")]
    public void BR5_takes_only_its_buttons_in_each_language(string language, string needs, string finished, string advice, string usage)
    {
        try
        {
            Localizer.Instance.SetLanguage(language);
            var labels = Br5Brain.Questions.Select(Br5Brain.Label).ToHashSet();
            foreach (var typed in (string[])[needs, finished, advice, usage, "xyzzy"])
            {
                Assert.Null(Br5Brain.Of(typed + " please")); // typed words in the language are not guessed at (D67)
                Assert.Null(Br5Brain.Of(typed.ToUpperInvariant() == typed ? typed + "?" : typed.ToUpperInvariant()));
                if (!labels.Contains(typed))
                    Assert.Null(Br5Brain.Of(typed));
            }
            Assert.StartsWith(Tr.Companion_Br5Intro, Br5Brain.Unknown());
            foreach (var question in Br5Brain.Questions)
                Assert.Equal(question, Br5Brain.Of(Br5Brain.Label(question))); // each button's words ask its own question
        }
        finally
        {
            Localizer.Instance.SetLanguage("eng");
        }
    }
}
