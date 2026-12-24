using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The status bar's counts of every terminal the window shows, in numbers beside its pictures and in words
/// (tooltips, accessible names); <see cref="NeedsYouCount"/> and <see cref="DoneCount"/> are also the app
/// icon's badge. Live terminals only.
/// </summary>
public sealed partial class StatusBarViewModel : ObservableObject
{
    /// <summary>The status bar's counts: "4 terminals · 1 working" (live terminals only).</summary>
    [ObservableProperty] private string _summary = "";

    /// <summary>"1 needs you" when any terminal does; empty otherwise.</summary>
    [ObservableProperty] private string _needsYouText = "";
    [ObservableProperty] private bool _hasNeedsYou;

    /// <summary>The status bar's numbers beside its pictures: live terminals, working ones, ones that need you.
    /// <see cref="Summary"/> and <see cref="NeedsYouText"/> say the same in words (tooltips, accessible names).</summary>
    [ObservableProperty] private int _liveCount;
    [ObservableProperty] private int _workingCount;
    [ObservableProperty] private int _needsYouCount;

    /// <summary>Live terminals whose turn ended unseen: with <see cref="NeedsYouCount"/>, the app icon's badge.</summary>
    [ObservableProperty] private int _doneCount;

    /// <summary>Counts <paramref name="all"/>, the terminals of every computer the window shows.</summary>
    public void Sync(IReadOnlyList<TerminalItemViewModel> all)
    {
        (Summary, NeedsYouText) = StatusSummary(all);
        (LiveCount, WorkingCount, NeedsYouCount) = StatusCounts(all);
        DoneCount = all.Count(i => !i.IsEnded && i.State == TerminalDisplayState.Done);
        HasNeedsYou = NeedsYouText.Length > 0;
    }

    internal static (int Live, int Working, int NeedsYou) StatusCounts(IEnumerable<TerminalItemViewModel> items)
    {
        var live = items.Where(i => !i.IsEnded).ToList();
        return (live.Count, live.Count(i => i.State == TerminalDisplayState.Working), live.Count(i => i.State == TerminalDisplayState.NeedsYou));
    }

    /// <summary>The status bar's counts for <paramref name="items"/>: live terminals and working ones, then who needs you.</summary>
    internal static (string Summary, string NeedsYou) StatusSummary(IEnumerable<TerminalItemViewModel> items)
    {
        var live = items.Where(i => !i.IsEnded).ToList();
        var working = live.Count(i => i.State == TerminalDisplayState.Working);
        var needYou = live.Count(i => i.State == TerminalDisplayState.NeedsYou);
        var summary = Count(live.Count, Tr.Summary_TerminalsOne, Tr.Summary_TerminalsMany) + (working > 0 ? " · " + Fmt(Tr.Summary_Working, working) : "");
        return (summary, needYou > 0 ? Count(needYou, Tr.Summary_NeedYouOne, Tr.Summary_NeedYouMany) : "");
    }
}
