using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Sessions;

/// <summary>A heading: its words, what the number is (its tooltip), and whether it holds numbers.</summary>
public sealed record CompareHeader(string Text, string? Note, bool Numeric);

/// <summary>
/// A cell as shown: its words (empty when <see cref="Kind"/> is not reported: the view draws an X), what it
/// means in full (its tooltip and accessible name), and the key a column sorts by.
/// </summary>
public sealed record CompareCell(string Text, StatKind Kind, string Tip, double? SortKey = null)
{
    /// <summary>For an agent's name: its identity colour (<see cref="CompareViewModel.AgentAccent"/>), drawn as a dot beside it.</summary>
    public int? Accent { get; init; }
}

/// <summary>A row as shown; <see cref="Source"/> is the measured row, for renaming a project.</summary>
public sealed record CompareRow(IReadOnlyList<CompareCell> Cells, StatRow Source);

/// <summary>A table as shown: the headings and the rows, in the order chosen.</summary>
public sealed record CompareTable(IReadOnlyList<CompareHeader> Headers, IReadOnlyList<CompareRow> Rows);

/// <summary>A computer to compare: its core id, null for every one.</summary>
public sealed record ComputerChoice(string? CoreId, string Name)
{
    public override string ToString() => Name;
}

/// <summary>A period to compare: its days, null for all time.</summary>
public sealed record PeriodChoice(int? Days)
{
    public string Name => Days is { } d ? Fmt(Tr.Compare_Days, d) : Tr.Compare_AllTime;

    public override string ToString() => Name;
}

/// <summary>
/// The *Agents* window (design 25, D12, D25): the archived sessions compared by fresh start, agent, model and
/// project, as they were when it was opened. Measured numbers side by side, each with the sessions it
/// comes from; never a saving, a cause or a ranking: rows are in name order until the person sorts a column.
/// </summary>
public sealed partial class CompareViewModel : ObservableObject
{
    /// <summary>The tabs, in order.</summary>
    public enum Tabs { Fresh, Agents, Models, Projects, Advice }

    readonly IReadOnlyList<ArchivedEntry> _entries;
    readonly IReadOnlyList<(string CoreId, AdviceEntry Entry)> _advice;
    readonly DateTimeOffset _now;
    readonly Dictionary<string, string> _names;
    readonly Action<string, string?>? _saveName;
    readonly Dictionary<string, int> _numbers;

    /// <param name="entries">Every archived session (<see cref="HistoryArchive.ReadAll"/>).</param>
    /// <param name="computers">The computers known, by core id, named as the window names them.</param>
    /// <param name="names">Project names kept on this device, by <see cref="ProjectNames.Key"/>.</param>
    /// <param name="saveName">Keeps a project's name (null or blank takes it away).</param>
    /// <param name="advice">The advice this device logged (<see cref="AdviceLog.ReadAll"/>, design 28).</param>
    public CompareViewModel(IReadOnlyList<ArchivedEntry> entries, IEnumerable<(string CoreId, string Name)> computers,
        IReadOnlyDictionary<string, string> names, Action<string, string?>? saveName, DateTimeOffset now,
        IReadOnlyList<(string CoreId, AdviceEntry Entry)>? advice = null)
    {
        _entries = entries;
        _advice = advice ?? [];
        _now = now;
        _names = new(names, StringComparer.Ordinal);
        _saveName = saveName;
        // An unnamed project is numbered by when its first session began: the numbers stay as new ones come.
        _numbers = entries.Where(e => e.Entry.Project is { Length: > 0 })
            .GroupBy(e => ProjectNames.Key(e.CoreId, e.Entry.Project!))
            .OrderBy(g => g.Min(e => e.Entry.Start)).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select((g, i) => (g.Key, i + 1)).ToDictionary(p => p.Key, p => p.Item2);
        Computers = [new(null, Tr.Compare_AllComputers), .. computers.DistinctBy(c => c.CoreId).Select(c => new ComputerChoice(c.CoreId, c.Name))];
        _computer = Computers[0];
        _period = Periods[1];
        Rebuild();
    }

    public IReadOnlyList<ComputerChoice> Computers { get; }

    public IReadOnlyList<PeriodChoice> Periods { get; } = [new(7), new(30), new(90), new(null)];

    [ObservableProperty] private ComputerChoice _computer;

    [ObservableProperty] private PeriodChoice _period;

    /// <summary>The tab shown (<see cref="Tabs"/>).</summary>
    [ObservableProperty] private int _tab;

    /// <summary>What the tab shows.</summary>
    [ObservableProperty] private CompareTable _table = new([], []);

    /// <summary>A line above the table: how many fresh starts there are, or that there is nothing yet; empty for none.</summary>
    [ObservableProperty] private string _notice = "";

    /// <summary>The column the rows are sorted by, and which way; null: name order.</summary>
    public (int Column, bool Descending)? Sorted { get; private set; }

    partial void OnComputerChanged(ComputerChoice value) => Rebuild();

    partial void OnPeriodChanged(PeriodChoice value) => Rebuild();

    partial void OnTabChanged(int value)
    {
        Sorted = null;
        Rebuild();
    }

    /// <summary>Sorts by <paramref name="column"/>: ascending first, then descending, then back to name order.</summary>
    public void SortBy(int column)
    {
        Sorted = Sorted switch
        {
            { Column: var c, Descending: false } when c == column => (column, true),
            { Column: var c, Descending: true } when c == column => null,
            _ => (column, false),
        };
        Rebuild();
    }

    /// <summary>Names a project row's project on this device; blank gives it back its folder name or number.</summary>
    public void Rename(StatRow row, string? name)
    {
        if (row.Project is not { } p)
            return;
        var key = ProjectNames.Key(p.CoreId, p.ProjectId);
        if (name?.Trim() is { Length: > 0 } n)
            _names[key] = n;
        else
            _names.Remove(key);
        _saveName?.Invoke(key, name?.Trim() is { Length: > 0 } kept ? kept : null);
        Rebuild();
    }

    /// <summary>A project's name: as kept on this device, else its number (design 25 Q1).</summary>
    public string ProjectName(string coreId, string projectId)
    {
        var key = ProjectNames.Key(coreId, projectId);
        return _names.GetValueOrDefault(key) ?? Fmt(Tr.Compare_ProjectNumber, _numbers.GetValueOrDefault(key));
    }

    void Rebuild()
    {
        var period = Period.Days is { } d ? TimeSpan.FromDays(d) : (TimeSpan?)null;
        var core = Computer.CoreId;
        if ((Tabs)Tab == Tabs.Advice)
        {
            RebuildAdvice(period, core);
            return;
        }
        var (headers, rows, measures) = (Tabs)Tab switch
        {
            Tabs.Fresh => (Head(Tr.Compare_ColAgent, Tr.Compare_ColPairs), AgentStats.FreshStarts(_entries, _now, period, core), AgentStats.FreshMeasures),
            Tabs.Models => (Head(Tr.Compare_ColAgent, Tr.Compare_ColModel, Tr.Compare_ColSessions),
                AgentStats.ByModel(_entries, _now, Tr.Compare_Mixed, period, core), AgentStats.SessionMeasures),
            Tabs.Projects => (Head(Tr.Compare_ColProject, Tr.Compare_ColAgent, Tr.Compare_ColSessions),
                AgentStats.ByProject(_entries, _now, ProjectName, period, core), AgentStats.SessionMeasures),
            _ => (Head(Tr.Compare_ColAgent, Tr.Compare_ColSessions), AgentStats.ByAgent(_entries, _now, period, core), AgentStats.SessionMeasures),
        };
        headers.AddRange(measures.Select(m => new CompareHeader(Heading(m), Note(m), true)));
        var shown = rows.Select(r => new CompareRow([.. Labels(r), Count(r.Sessions), .. r.Cells.Select((c, i) => Cell(c, measures[i]))], r)).ToList();
        shown = SortRows(shown, headers);
        Table = new(headers, shown);
        Notice = (Tabs)Tab == Tabs.Fresh
            ? Fmt(Tr.Compare_FreshCount, rows.Sum(r => r.Sessions), AgentStats.MinSessions)
            : rows.Count == 0 ? Tr.Compare_Empty : "";

        List<CompareHeader> Head(params string[] words) => [.. words.Select((w, i) => new CompareHeader(w, null, i == words.Length - 1))];

        IEnumerable<CompareCell> Labels(StatRow r) => (Tabs)Tab switch
        {
            Tabs.Models => [AgentWord(r.Agent), Word(r.Name)],
            Tabs.Projects => [Word(r.Name), AgentWord(r.Agent)],
            _ => [AgentWord(r.Agent)],
        };
    }

    /// <summary>
    /// The *Advice* tab (design 28 §4): each advice, acted on and not, with the times shown and the numbers after;
    /// above it, that the two are not comparable groups, and how many *may be stuck* turns ended soon on their own.
    /// </summary>
    void RebuildAdvice(TimeSpan? period, string? core)
    {
        var rows = AdviceStats.Rows(_advice, _entries, _now, period, core);
        List<CompareHeader> headers = [new(Tr.Compare_ColAdvice, null, false), new(Tr.Compare_ColActed, null, false), new(Tr.Compare_ColShown, Tr.Compare_NShown, true),
            .. AdviceStats.Measures.Select(m => new CompareHeader(Heading(m), Note(m), true))];
        var shown = rows.Select(r => new CompareRow(
            [Word(AdviceWord(r.Advice)), Word(r.Acted ? Tr.Compare_Acted : Tr.Compare_NotActed), Count(r.Shown),
                .. r.Cells.Select((c, i) => Cell(c, AdviceStats.Measures[i], shown: true))],
            new StatRow(r.Advice, "", r.Shown, r.Cells))).ToList();
        Table = new(headers, SortRows(shown, headers));
        var (quick, notActed) = AdviceStats.StuckEndedSoon(_advice, _now, period, core);
        Notice = rows.Count == 0 ? Tr.Compare_AdviceEmpty
            : notActed > 0 ? string.Join(" ", Tr.Compare_AdviceNote, Fmt(Tr.Compare_StuckSoon, quick, notActed, (int)AdviceStats.Quick.TotalMinutes))
            : Tr.Compare_AdviceNote;
    }

    static string AdviceWord(string advice) => advice switch
    {
        AdviceKinds.Fresh => Tr.Compare_AdviceFresh,
        AdviceKinds.Stuck => Tr.Compare_AdviceStuck,
        AdviceKinds.SharedTree => Tr.Compare_AdviceSharedTree,
        _ => advice,
    };

    /// <summary>The rows in the order chosen (<see cref="Sorted"/>): words by their text; numbers by value, a cell with none always last.</summary>
    List<CompareRow> SortRows(List<CompareRow> shown, IReadOnlyList<CompareHeader> headers)
    {
        if (Sorted is not { } s || s.Column >= headers.Count)
            return shown;
        var key = (CompareRow r) => r.Cells[s.Column];
        return headers[s.Column].Numeric
                ? [.. shown.Where(r => key(r).SortKey is not null).OrderBy(r => key(r).SortKey!.Value * (s.Descending ? -1 : 1)),
                    .. shown.Where(r => key(r).SortKey is null)]
                : s.Descending
                    ? [.. shown.OrderByDescending(r => key(r).Text, StringComparer.CurrentCultureIgnoreCase)]
                    : [.. shown.OrderBy(r => key(r).Text, StringComparer.CurrentCultureIgnoreCase)];
    }

    static CompareCell Word(string text) => new(text, StatKind.Value, text);

    static CompareCell AgentWord(string agent) => Word(agent) with { Accent = AgentAccent(agent) };

    /// <summary>
    /// An agent's identity colour (<see cref="Shell.IdentityPalette"/>), the same in every tab and every
    /// window, so an agent is followed by eye across rows. Identity only, never a judgement (D25): the
    /// palette holds no status colour, and no value is ever coloured. Each agent Peguwire knows has its own;
    /// another takes one from its name, the same every time. The three most used take the hues furthest
    /// apart in both themes (mauve, teal, olive); the palette's brown and blue grey, near each other on
    /// the dark theme, go to the two seen least.
    /// </summary>
    public static int AgentAccent(string agent) => agent switch
    {
        "claude" => 5,
        "codex" => 0,
        "gemini" => 4,
        "copilot" => 1,
        "opencode" => 3,
        _ => agent.Aggregate(5, (sum, c) => (sum * 31 + c) % 6),
    };

    static CompareCell Count(int n)
    {
        var text = n.ToString(CultureInfo.GetCultureInfo(Tr.CultureName));
        return new(text, StatKind.Value, text, n);
    }

    /// <summary>A measured cell: its median, or "too few (n)", or nothing reported (D25, design 25 Q2/Q4).</summary>
    /// <param name="shown">The values are of times advice was shown (the *Advice* tab), not of sessions: the tip says so.</param>
    internal static CompareCell Cell(Stat s, Measure m, bool shown = false) => s.Kind switch
    {
        StatKind.Value => new(Value(m, s.Median), StatKind.Value,
            Fmt(shown ? Tr.Compare_CellTipShown : Tr.Compare_CellTip, Value(m, s.Median), Value(m, s.Low), Value(m, s.High), s.Sessions), s.Median),
        StatKind.TooFew => new(Fmt(Tr.Compare_TooFew, s.Sessions), StatKind.TooFew,
            Fmt(shown ? Tr.Compare_TooFewTipShown : Tr.Compare_TooFewTip, s.Sessions, AgentStats.MinSessions)),
        _ => new("", StatKind.NotReported, Tr.Compare_NotReported),
    };

    /// <summary>A measure's value in its own unit: tokens short (84k), a time (45s, 3m), a rate, US dollars.</summary>
    internal static string Value(Measure m, double v) => m switch
    {
        Measure.CtxPerRequest or Measure.Before or Measure.After or Measure.FirstRequest => AgentTexts.Tokens((long)Math.Round(v)),
        Measure.ActivePerTurn or Measure.Showed => Time(TimeSpan.FromMilliseconds(v)),
        Measure.CostPerTurn or Measure.CostAfter => Fmt(Tr.Compare_CostPerTurn, v),
        Measure.PremiumPerTurn => Fmt("{0:0.##}", v),
        _ => Fmt("{0:0.#}", v),
    };

    static string Time(TimeSpan t) => t switch
    {
        { TotalHours: >= 1 } => Fmt(Tr.Agent_LeftHours, (int)t.TotalHours, t.Minutes),
        { TotalMinutes: >= 1 } => Fmt(Tr.Agent_LeftMinutes, (int)t.TotalMinutes),
        _ => Fmt(Tr.Compare_Seconds, (int)Math.Round(t.TotalSeconds)),
    };

    static string Heading(Measure m) => m switch
    {
        Measure.Turns => Tr.Compare_MTurns,
        Measure.ActivePerTurn => Tr.Compare_MActive,
        Measure.CtxPerRequest => Tr.Compare_MCtx,
        Measure.CompactionsPer100 => Tr.Compare_MCompactions,
        Measure.LimitsPer100 => Tr.Compare_MLimits,
        Measure.CostPerTurn => Tr.Compare_MCost,
        Measure.PremiumPerTurn => Tr.Compare_MPremium,
        Measure.Before => Tr.Compare_MBefore,
        Measure.After => Tr.Compare_MAfter,
        Measure.FreshTurns => Tr.Compare_MFreshTurns,
        Measure.Showed => Tr.Compare_MShowed,
        Measure.TurnsAfter => Tr.Compare_MTurnsAfter,
        Measure.CostAfter => Tr.Compare_MCostAfter,
        Measure.CompactionsAfter => Tr.Compare_MCompactionsAfter,
        _ => Tr.Compare_MFirstRequest,
    };

    static string Note(Measure m) => m switch
    {
        Measure.Turns => Tr.Compare_NTurns,
        Measure.ActivePerTurn => Tr.Compare_NActive,
        Measure.CtxPerRequest => Tr.Compare_NCtx,
        Measure.CompactionsPer100 => Tr.Compare_NCompactions,
        Measure.LimitsPer100 => Tr.Compare_NLimits,
        Measure.CostPerTurn => Tr.Compare_NCost,
        Measure.PremiumPerTurn => Tr.Compare_NPremium,
        Measure.Before => Tr.Compare_NBefore,
        Measure.After => Tr.Compare_NAfter,
        Measure.FreshTurns => Tr.Compare_NFreshTurns,
        Measure.Showed => Tr.Compare_NShowed,
        Measure.TurnsAfter => Tr.Compare_NTurnsAfter,
        Measure.CostAfter => Tr.Compare_NCostAfter,
        Measure.CompactionsAfter => Tr.Compare_NCompactionsAfter,
        _ => Tr.Compare_NFirstRequest,
    };
}
