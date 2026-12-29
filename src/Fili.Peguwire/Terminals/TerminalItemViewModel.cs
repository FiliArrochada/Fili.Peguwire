using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Terminals;

/// <summary>One row of the terminal list.</summary>
public sealed partial class TerminalItemViewModel : ObservableObject
{
    readonly TimeProvider _clock;
    string? _statusWord;
    long? _statusMs;
    bool _updated;
    string? _agentLabel;

    public TerminalItemViewModel(Terminal terminal, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        Address = terminal.Address;
        Terminal = terminal;
        Update(terminal);
    }

    /// <summary>
    /// Since when the program has said its current word: the core's <c>status_ms</c> when it gives a
    /// new one (lists, reconnects), else the moment a changed word arrived (the live status event
    /// carries no time). Null when it never said, or the time is not known.
    /// </summary>
    public DateTimeOffset? StateSince { get; private set; }

    /// <summary>How long the state has lasted, as Herdr says it: "&lt;1m", "5m", "2h", "3d"; empty when unknown.</summary>
    [ObservableProperty] private string _age = "";

    /// <summary>
    /// Re-says <see cref="Age"/> for now (a timer calls this; ages change while nothing else does). An
    /// agent stopped on a usage limit shows when it can go on instead ("until 15:00", docs/design/22
    /// §J), until that time passes.
    /// </summary>
    public void RefreshAge()
    {
        var now = _clock.GetUtcNow();
        var until = Agent is { } a && a.IsRateLimited(now) ? a.RateLimitedUntil : null;
        Age = until is { } u ? Fmt(Tr.Agent_Until, AgentTexts.When(u, _clock))
            : StateSince is { } since && HasState && !IsEnded ? TerminalDisplayRules.AgeText(now - since) : "";
        var limited = until is { } l ? Fmt(Tr.Agent_RateLimitedUntil, AgentTexts.When(l, _clock)) : "";
        if (limited == RateLimitedText)
            return;
        RateLimitedText = limited;
        Compose();
    }

    /// <summary>"rate limited until 15:00" while the agent waits for a usage limit to reset; empty otherwise.</summary>
    public string RateLimitedText { get; private set; } = "";

    /// <summary>The clock its times are said in (the details dialog's too).</summary>
    public TimeProvider Clock => _clock;

    /// <summary><c>t7</c>, or <c>machine/t7</c>.</summary>
    public string Address { get; }

    /// <summary>The computer it is on (docs/design/16): its actions go to that core; its badge says which.</summary>
    public Connection.Machine? Owner { get; init; }

    /// <summary>Its computer's badge; null on a one-computer run. Views bind this, not <c>Owner.Badge</c>, whose null Owner is logged.</summary>
    public Connection.MachineBadge? Badge => Owner?.Badge;

    /// <summary>The facts this row shows.</summary>
    public Terminal Terminal { get; private set; }

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _detail = "";

    /// <summary>The focused pane shows it (UI-016): its row in the Agents list is marked.</summary>
    [ObservableProperty] private bool _isInFocusedPane;

    /// <summary>
    /// The first terminal in no workspace, listed after the workspaces: the sidebar draws a line above
    /// it, between the workspaces and the loose terminals (<see cref="Workspaces.WorkspaceTreeViewModel"/>).
    /// </summary>
    [ObservableProperty] private bool _startsLoose;
    [ObservableProperty] private TerminalDisplayState _state;
    [ObservableProperty] private string _stateText = "";
    [ObservableProperty] private bool _hasState;
    [ObservableProperty] private bool _isUnread;
    [ObservableProperty] private bool _isPinned;
    [ObservableProperty] private bool _isEnded;
    [ObservableProperty] private bool _isKept;

    /// <summary>The role the person gave it (label <c>peguwire.role</c>, design 35), or null.</summary>
    [ObservableProperty] private string? _role;

    /// <summary>
    /// What a screen reader says for the row: everything the row shows in colour or position too
    /// (state, unread, pinned), in words.
    /// </summary>
    [ObservableProperty] private string _accessibleName = "";

    /// <summary>
    /// What the agent's own hooks reported (label <c>peguwire.agent</c>, docs/design/22): context,
    /// tokens, compactions, usage limits. Null when it reported nothing or the terminal has ended.
    /// </summary>
    [ObservableProperty] private AgentReport? _agent;
    [ObservableProperty] private bool _hasAgent;

    /// <summary>The agent reported how full its context is: the row draws a thin bar of <see cref="ContextPercent"/>.</summary>
    [ObservableProperty] private bool _hasContext;
    [ObservableProperty] private double _contextPercent;

    /// <summary>The context bar's colour, as the owner's status line colours context (<see cref="AgentTexts.Band"/>): yellow from 50%, red from 80%.</summary>
    [ObservableProperty] private bool _contextMid;
    [ObservableProperty] private bool _contextHigh;

    /// <summary>"context 42% · compacted 2 times" beside the pane header's state word.</summary>
    [ObservableProperty] private string _agentSummary = "";

    /// <summary>
    /// "↻ ≈ 52k": the pane header's offer to start this agent fresh (design 22 D21,
    /// <see cref="AgentTexts.FreshCue"/>), only while <see cref="StartFresh.Offered"/>; empty otherwise.
    /// </summary>
    [ObservableProperty] private string _freshCue = "";
    [ObservableProperty] private string _freshTip = "";
    [ObservableProperty] private bool _hasFreshCue;

    /// <summary>
    /// When the offer first appeared for this terminal in this run (null: not yet), for the line that runs round
    /// it then (<see cref="Icons.TraceOutline"/>). Set once: the offer coming back after a turn does not set it again.
    /// </summary>
    [ObservableProperty] private DateTimeOffset? _freshCueSince;

    long? _freshSize;

    /// <summary>The saving the cue offers in words, for the *Start fresh* confirmation (<see cref="AgentTexts.FreshSaving"/>); empty when there is none to name.</summary>
    public string FreshSaving => Agent is { } a && StartFresh.Offered(this) ? AgentTexts.FreshSaving(a, _freshSize) : "";

    /// <summary>A fresh session's tokens for this agent on its computer (<see cref="Sessions.FreshSizes"/>); null when none was measured.</summary>
    public void SetFreshSize(long? tokens)
    {
        if (tokens == _freshSize)
            return;
        _freshSize = tokens;
        SayFresh();
    }

    void SayFresh()
    {
        var (cue, tip) = Agent is { } a && StartFresh.Offered(this) ? AgentTexts.FreshCue(a, _freshSize) : ("", "");
        (FreshCue, FreshTip, HasFreshCue) = (cue, tip, cue.Length > 0);
        if (HasFreshCue && FreshCueSince is null)
            FreshCueSince = DateTimeOffset.UtcNow;
    }

    /// <summary>The row's tooltip: <see cref="Detail"/>, then the model, context, tokens and compactions when reported.</summary>
    [ObservableProperty] private string _rowTip = "";

    /// <summary>
    /// "started by build-1 · started tests, lint": which terminal started it and which it started
    /// (<see cref="TerminalLineage"/>), by their titles; empty when neither is listed.
    /// </summary>
    public string LineageText { get; private set; } = "";

    /// <summary>The listed terminals it started (Herdr Core's <c>parent</c>), by number; the Pasture draws the live ones as its lambs.</summary>
    public IReadOnlyList<TerminalItemViewModel> Started { get; internal set; } = [];

    /// <summary>
    /// Says which terminal started this one (<paramref name="parent"/>, null: none listed) and which
    /// it started; the list calls it after every sync, as a title may have changed on either side.
    /// </summary>
    public void SetLineage(string? parent, IReadOnlyList<string> children)
    {
        var text = string.Join(" · ", new[]
        {
            parent is not null ? Fmt(Tr.Terminal_StartedBy, parent) : "",
            children.Count > 0 ? Fmt(Tr.Terminal_Started, string.Join(", ", children)) : "",
        }.Where(s => s.Length > 0));
        if (text == LineageText)
            return;
        LineageText = text;
        Compose();
    }

    /// <summary>
    /// Its agent shares its working tree with another live one on this computer (design 26): the row and the
    /// pane header show a mark, its words in <see cref="SharedTreeText"/>.
    /// </summary>
    [ObservableProperty] private bool _sharesTree;

    /// <summary>It and one it shares the tree with are working at once: the mark takes the warning colour.</summary>
    [ObservableProperty] private bool _sharesTreeWorking;

    /// <summary>"Shares its working tree with api 2 (codex): …"; empty when it shares none.</summary>
    [ObservableProperty] private string _sharedTreeText = "";

    /// <summary>Says whom its agent shares its working tree with (<see cref="SharedTrees"/>); null: nobody.</summary>
    public void SetSharedTree(SharedTrees.Share? share)
    {
        var text = share is null ? ""
            : Fmt(share.BothWorking ? Tr.Terminal_SharesTreeWorking : Tr.Terminal_SharesTree,
                string.Join(", ", share.Others.Where(o => !share.BothWorking || o.Working).Select(o => $"{o.Title} ({o.Agent})")));
        (SharesTree, SharesTreeWorking) = (share is not null, share?.BothWorking == true);
        if (text == SharedTreeText)
            return;
        SharedTreeText = text;
        Compose();
    }

    /// <summary>
    /// Its agent may be stuck (design 27): working, and the same call failed <see cref="AgentReport.StuckAfter"/>
    /// times or more this turn. The row and the pane header show a mark, its words in <see cref="StuckText"/>.
    /// </summary>
    [ObservableProperty] private bool _mayBeStuck;

    /// <summary>"May be stuck: the same call failed 4 times this turn."; empty when not.</summary>
    [ObservableProperty] private string _stuckText = "";

    /// <summary>
    /// How many messages other agents left this terminal that it has not read (core document <c>peguwire.mail</c>,
    /// by its address or the role it holds; design 35 §4 item 3). A count only: the words stay out of the app (D84).
    /// </summary>
    [ObservableProperty] private int _waitingMail;

    /// <summary>"2 messages waiting"; empty when none.</summary>
    [ObservableProperty] private string _waitingMailText = "";

    /// <summary>Whether the row shows its mail mark.</summary>
    [ObservableProperty] private bool _hasWaitingMail;

    /// <summary>Sets <see cref="WaitingMail"/> from the computer's mail.</summary>
    public void SetWaitingMail(int count)
    {
        if (count == WaitingMail)
            return;
        WaitingMail = count;
        HasWaitingMail = count > 0;
        WaitingMailText = count > 0 ? Count(count, Tr.Mail_WaitingOne, Tr.Mail_WaitingMany) : "";
        Compose();
    }

    /// <summary>
    /// What this terminal's agent asks of the person (core document <c>peguwire.asks</c>; <see cref="Workspaces.Ask.Wants"/>):
    /// look, link, command or question; null when nothing. The notice shows it; this is for the companion's count (D84).
    /// </summary>
    public string? AskWaiting { get; private set; }

    /// <summary>Sets <see cref="AskWaiting"/> from the computer's asks.</summary>
    public void SetAskWaiting(string? wants) => AskWaiting = wants;

    /// <summary>
    /// On the row of the terminal holding role <c>lead</c> only: what the computer's board holds, as counts, for the
    /// companion (design 38 §3, D84); null on every other row. Never shown, never a word of the board.
    /// </summary>
    public Companion.Tools.BoardCounts? Board { get; private set; }

    /// <summary>Sets <see cref="Board"/> from the computer's board.</summary>
    public void SetBoard(Companion.Tools.BoardCounts? counts) => Board = counts;

    /// <summary>The name given in Peguwire (layout document <c>names</c>); null when none.</summary>
    public string? DisplayName { get; private set; }

    /// <summary>The order the list sorts by: pinned, then live, then by number.</summary>
    internal (int, int, long, string) SortKey => (IsPinned ? 0 : 1, IsEnded ? 1 : 0, TerminalDisplayRules.Number(Address), Address);

    /// <summary>Shows <paramref name="name"/> instead of the core's name (null or empty: the core's again).</summary>
    public void SetDisplayName(string? name)
    {
        name = name is { Length: > 0 } ? name : null;
        if (name == DisplayName)
            return;
        DisplayName = name;
        Update(Terminal);
    }

    /// <summary>Refreshes the row from <paramref name="terminal"/>.</summary>
    public void Update(Terminal terminal)
    {
        Terminal = terminal;
        // One spelling per program: "pwsh" whether it comes from the running process ("pwsh.exe") or the command line.
        var program = terminal.Foreground?.Name is { Length: > 0 } fg
            ? (fg.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? fg[..^4] : fg)
            : ProgramName(terminal.Argv);
        Title = DisplayName ?? (terminal.Name is { Length: > 0 } name ? name
            : terminal.Title is { Length: > 0 } title ? title
            : program);
        IsKept = terminal.Keep;
        Role = TerminalRoles.Of(terminal.Labels);
        // What the program said about itself (OSC 7501) names it better than the process does:
        // "claude · rate limit" over "pwsh.exe". Only reported words, never screen text (ADR-0007).
        var app = terminal.Status?.App is { Length: > 0 } reportedApp ? reportedApp : program;
        var message = terminal.Status?.Message is { Length: > 0 } msg ? $" · {msg}" : "";
        Detail = $"{terminal.Address} · {app}{message}{(Role is { } role ? $" · {Fmt(Tr.Role_Row, role)}" : "")}{(IsKept ? $" · {Tr.Terminal_Kept}" : "")}";
        State = TerminalDisplayRules.State(terminal);
        StateText = State switch
        {
            TerminalDisplayState.NeedsYou => terminal.Status?.Kind is { Length: > 0 } kind ? Fmt(Tr.Terminal_NeedsYouKind, kind) : Tr.Terminal_NeedsYou,
            // The percentage only as the program reported it (OSC 7501 progress, 0–100).
            TerminalDisplayState.Working => terminal.Status?.Progress is { } p and >= 0 and <= 100 ? Fmt(Tr.Terminal_WorkingProgress, p) : Tr.Terminal_Working,
            TerminalDisplayState.Done => Tr.Terminal_Done,
            TerminalDisplayState.Idle => Tr.Terminal_Idle,
            TerminalDisplayState.Ended => TerminalDisplayRules.EndedText(terminal.Reason, terminal.ExitCode),
            _ => "",
        };
        HasState = StateText.Length > 0;
        IsUnread = TerminalDisplayRules.IsUnread(terminal);
        IsPinned = TerminalDisplayRules.IsPinned(terminal);
        IsEnded = State == TerminalDisplayState.Ended;
        var word = terminal.Status?.State is { Length: > 0 } w ? w : null;
        if (terminal.StatusMs is { } ms && ms != _statusMs)
            StateSince = DateTimeOffset.FromUnixTimeMilliseconds(ms);
        else if (word != _statusWord)
            // Seen changing, so it changed now; on the first sight with no time, unknown (never a guess).
            StateSince = word is not null && _updated ? _clock.GetUtcNow() : null;
        (_statusWord, _statusMs, _updated) = (word, terminal.StatusMs, true);
        // Read again only when the label changed (a status line reports often); an ended terminal's
        // label outlives its program, so it is not read.
        var label = IsEnded ? null : terminal.Labels.GetValueOrDefault(AgentReport.Label);
        if (label != _agentLabel)
        {
            _agentLabel = label;
            Agent = AgentReport.Parse(label);
        }
        HasAgent = Agent is not null;
        HasContext = Agent?.ContextPercent is not null;
        ContextPercent = Agent?.ContextPercent ?? 0;
        var contextBand = AgentTexts.Band(ContextPercent);
        (ContextMid, ContextHigh) = (contextBand == QuotaBand.Mid, contextBand == QuotaBand.High);
        AgentSummary = Agent is { } a ? AgentTexts.Summary(a) : "";
        MayBeStuck = Agent?.MayBeStuck(State == TerminalDisplayState.Working) == true;
        StuckText = MayBeStuck ? Fmt(Tr.Terminal_MayBeStuck, Agent!.SameFails) : "";
        SayFresh();
        RefreshAge();
        Compose();
    }

    /// <summary>
    /// The row's tooltip and spoken name from what it shows now. The shared tree's words are the folder
    /// mark's own tooltip, not the row's; its spoken name keeps them, as the mark is not read on its own.
    /// </summary>
    void Compose()
    {
        var tip = string.Join("\n", new[] { StuckText, WaitingMailText, LineageText, RateLimitedText, Agent is { } r ? AgentTexts.Tip(r) : "" }.Where(s => s.Length > 0));
        RowTip = tip.Length > 0 ? $"{Detail}\n{tip}" : Detail;
        // The state right after the name: it is what the row is for, and after the address and the
        // program's message a screen reader's listener had often moved on. The context bar is said in
        // words after it, as the row shows it.
        AccessibleName = string.Join(", ", new[]
        {
            Title, StateText, StuckText, WaitingMailText, SharedTreeText, RateLimitedText, Agent is { } spoken ? AgentTexts.Context(spoken) : "", Agent is { } c ? AgentTexts.Compactions(c) : "",
            Detail.Replace(" · ", ", "), LineageText.Replace(" · ", ", "), IsUnread ? Tr.Terminal_Unread : "", IsPinned ? Tr.Main_Pinned : "",
        }.Where(s => s.Length > 0));
    }

    static string ProgramName(IReadOnlyList<string> argv)
    {
        if (argv.Count == 0)
            return "shell";
        var first = argv[0];
        var name = Path.GetFileNameWithoutExtension(first.Replace('\\', '/').Split('/')[^1]);
        return name.Length > 0 ? name : first;
    }
}
