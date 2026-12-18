using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Brain.Agent;
using Fili.Peguwire.Companion.Brain.OpenAi;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Containment;
using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>Follow-up questions and the sidebar's names (D77): what a brain is given, and what the panel shows.</summary>
public sealed class FollowUpTests : IDisposable
{
    readonly ScratchDir _dir = new();
    readonly FakeData _data = new();
    readonly ProposalBook _book = new();
    readonly PathConsent _paths = new();
    readonly CompanionStore _store;
    readonly CompanionTurns _turns;

    public FollowUpTests()
    {
        _store = new CompanionStore(_dir.Path);
        _turns = new CompanionTurns(_store, new CompanionTools(_data, new CapturingLogger(), _book), _paths, new FakeCard(), _book, new Br5Brain(_data, () => 0))
        {
            Data = _data,
        };
        _paths.TurnOn(new BrainPath("agent.fake", "example.invalid", true), DataClasses.AppState | DataClasses.Notes);
    }

    public void Dispose() => _dir.Dispose();

    /// <summary>A brain that takes earlier turns, answering each turn with <paramref name="answer"/> and keeping what it was given.</summary>
    sealed class Remembering(Func<int, string> answer, bool takesEarlier = true) : IBrain
    {
        public List<string> Given { get; } = [];

        public BrainCapabilities Capabilities { get; } = new()
        {
            Kind = "agent.fake", Path = new BrainPath("agent.fake", "example.invalid", true), UsesTools = true, TakesEarlier = takesEarlier,
        };

        public Task<BrainAnswer> TurnAsync(string words, ICompanionTools tools, CompanionTurn turn, CancellationToken cancel)
        {
            Given.Add(words);
            return Task.FromResult(new BrainAnswer(BrainFailure.None, answer(Given.Count)));
        }
    }

    static TerminalSnapshot Terminal(int number, string? coreName, string? layoutName = null, string computer = "c1") => new()
    {
        Computer = computer, Address = $"t{number}", Number = number, CoreName = coreName, LayoutName = layoutName,
    };

    [Fact]
    public async Task A_follow_up_carries_the_question_and_answer_before_it_and_a_first_question_goes_as_typed()
    {
        var brain = new Remembering(n => n == 1 ? "Which terminal should it start beside?" : "Proposed.");

        var first = (await _turns.RunAsync(brain, "Start an agent to fix the build.", null))!;
        await _turns.RunAsync(brain, "Beside terminal 35.", first.Conversation);

        Assert.Equal("Start an agent to fix the build.", brain.Given[0]); // nothing earlier: exactly the words
        Assert.Contains("Person: Start an agent to fix the build.", brain.Given[1]);
        Assert.Contains("You: Which terminal should it start beside?", brain.Given[1]);
        Assert.EndsWith("[The person's new message:]\nBeside terminal 35.", brain.Given[1]);
        // The store keeps the person's words as typed, never what the brain was given.
        var asked = _store.FindConversation(first.Conversation!)!.Entries.Where(e => e.Kind == EntryKind.Asked).Select(e => e.Text);
        Assert.Equal(["Start an agent to fix the build.", "Beside terminal 35."], asked);
    }

    [Fact]
    public async Task A_brain_that_does_not_take_earlier_turns_gets_the_words_alone()
    {
        var brain = new Remembering(_ => "ok", takesEarlier: false);

        var first = (await _turns.RunAsync(brain, "one", null))!;
        await _turns.RunAsync(brain, "two", first.Conversation);

        Assert.Equal(["one", "two"], brain.Given);
    }

    [Fact]
    public void Only_the_last_exchanges_go_each_cut_to_its_cap_and_an_answer_that_read_notes_or_history_is_left_out()
    {
        var conversation = new Conversation { Id = "c", Brain = "agent.fake" };
        for (var i = 1; i <= 5; i++)
        {
            conversation.Entries.Add(new ConversationEntry { Kind = EntryKind.Asked, Text = $"q{i}" + new string('x', i == 5 ? 900 : 0) });
            if (i == 4)
                conversation.Entries.Add(new ConversationEntry { Kind = EntryKind.Tool, Tool = ToolCatalog.Of(ToolId.Notes).Name, Outcome = "ok" });
            conversation.Entries.Add(new ConversationEntry { Kind = EntryKind.Answered, Text = $"a{i}" + new string('y', 3000) });
        }
        // A question stopped, and BR5's answer beside a failure: neither is this brain's answer.
        conversation.Entries.Add(new ConversationEntry { Kind = EntryKind.Asked, Text = "stopped one" });
        conversation.Entries.Add(new ConversationEntry { Kind = EntryKind.Stopped });
        conversation.Entries.Add(new ConversationEntry { Kind = EntryKind.Asked, Text = "failed one" });
        conversation.Entries.Add(new ConversationEntry { Kind = EntryKind.Failed, Outcome = "brain-error" });
        conversation.Entries.Add(new ConversationEntry { Kind = EntryKind.Answered, Text = "from code", Outcome = BrainKinds.Br5 });

        var earlier = EarlierTurns.Of(conversation);

        Assert.Equal(["q3", "q4", "q5"], earlier.Select(e => e.Asked[..2]));
        Assert.Null(earlier[1].Answered); // its turn read the notes: shared for that turn only
        Assert.Equal(EarlierTurns.AnsweredCap, earlier[0].Answered!.Length);
        Assert.Equal(EarlierTurns.AskedCap, earlier[2].Asked.Length);
        Assert.Contains("(left out:", EarlierTurns.Compose(earlier, [], "next"));
    }

    [Fact]
    public async Task A_sidebar_name_in_the_words_is_told_as_the_terminal_a_brain_knows_and_one_not_typed_never_goes()
    {
        _data.Terminals.Add(Terminal(35, "build-watch"));
        _data.Terminals.Add(Terminal(36, "CANARY-name-set-by-an-agent"));
        var brain = new Remembering(_ => "ok");

        await _turns.RunAsync(brain, "Start an agent beside Build-Watch.", null);

        Assert.Contains("\"Build-Watch\" is terminal 35 (terminal id t35).", brain.Given[0]); // the person's own typing
        Assert.DoesNotContain("CANARY", brain.Given[0]); // FR-30: a core name the person did not type never goes
        Assert.DoesNotContain("build-watch", brain.Given[0]); // the sidebar's text itself never goes
    }

    [Fact]
    public void A_name_is_matched_only_as_a_whole_word_long_enough_and_not_when_the_brain_already_sees_it()
    {
        TerminalSnapshot[] terminals =
        [
            Terminal(1, "web"), Terminal(2, "ui"), Terminal(3, "ops", layoutName: "ops"),
            Terminal(4, "api"), Terminal(5, "api", computer: "c2"),
        ];

        Assert.Empty(SidebarNames.Named("the webhook, the cobweb and the ui", terminals)); // "web" inside words; "ui" too short
        Assert.Empty(SidebarNames.Named("what is ops doing?", terminals)); // the person's own layout name: the brain sees it
        Assert.Equal(["\"web\" is terminal 1 (terminal id t1, computer c1)."], SidebarNames.Named("is web done?", terminals));
        Assert.Equal(["\"api\" names several terminals: terminal 4 (terminal id t4, computer c1); terminal 5 (terminal id t5, computer c2)."],
            SidebarNames.Named("restart api", terminals));
    }

    [Fact]
    public void An_answer_shows_the_sidebar_name_beside_terminal_n_only_when_it_is_one_terminal_and_a_safe_name()
    {
        TerminalSnapshot[] terminals =
        [
            Terminal(35, "build-watch"), Terminal(7, "a"), Terminal(7, "b", computer: "c2"),
            Terminal(8, "bad‮name"), Terminal(9, null),
        ];

        Assert.Equal("build-watch (terminal 35) is done; Terminal 7 waits.", SidebarNames.Shown("terminal 35 is done; Terminal 7 waits.", terminals));
        Assert.Equal("terminal 8 and terminal 9 and terminal 350", SidebarNames.Shown("terminal 8 and terminal 9 and terminal 350", terminals));
        Assert.Equal("build-watch (terminal 35)", SidebarNames.Shown("build-watch (terminal 35)", terminals)); // said already
    }

    [Fact]
    public void The_model_and_agent_brains_take_earlier_turns()
    {
        using var keyed = ModelBrain.Make(BrainKinds.Keyed, "https://example.invalid/v1", "m", "k")!;
        var claude = new ClaudeCodeBrainAdapter(new ClaudeCodeBrain(new ClaudeCodeOptions { Agent = "claude", Helper = "peguwire", Folder = _dir.Path, RunFolder = _dir.Path },
            _dir.Path, new SelfTestBook(Path.Combine(_dir.Path, "book.json")), NullLogger.Instance));

        Assert.True(keyed.Capabilities.TakesEarlier);
        Assert.True(claude.Capabilities.TakesEarlier);
        Assert.False(new Br5Brain(_data, () => 0).Capabilities.TakesEarlier);
    }
}
