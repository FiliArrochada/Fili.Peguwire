using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// After a restart of a computer, the offer to start again every terminal it ended (design 36 §5, D91): one
/// notice when two or more ended that way, then one confirmation listing each and why any cannot resume. The
/// person's press runs *Start again* for each, removal included, as from a terminal's own menu. Offered once
/// per computer while the window runs: dismissed, it stays dismissed; each terminal's own *Start again* stays.
/// </summary>
public sealed partial class RebootedOffer(Func<Machine, Task> review, Func<Machine, bool> here) : ObservableObject
{
    /// <summary>Why a core says a terminal ended when a restart ended it (Herdr Core's <c>reason</c>).</summary>
    public static readonly string[] Reasons = ["stopped_by_restart", "host_shutdown"];

    /// <summary>How many must have ended that way before it is offered: one is its own row's *Start again*.</summary>
    public const int AtLeast = 2;

    readonly HashSet<Machine> _offered = [];

    /// <summary>The computer the notice is about.</summary>
    [ObservableProperty] private Machine? _machine;

    [ObservableProperty] private string _text = "";

    [ObservableProperty] private bool _isOpen;

    /// <summary><paramref name="machine"/>'s terminals a restart ended, still listed.</summary>
    public static IReadOnlyList<TerminalItemViewModel> Ended(Machine machine) =>
        machine.Terminals.Items.Where(t => t.IsEnded && Reasons.Contains(t.Terminal.Reason)).ToList();

    /// <summary>A computer's terminals were listed again: offers once, when enough ended in a restart. UI thread.</summary>
    public void Seen(Machine machine)
    {
        if (IsOpen || _offered.Contains(machine))
            return;
        var count = Ended(machine).Count;
        if (count < AtLeast)
            return;
        _offered.Add(machine);
        var text = here(machine) ? Fmt(Tr.Rebooted_Notice, count) : Fmt(Tr.Rebooted_NoticeOn, count, machine.Name);
        (Machine, Text, IsOpen) = (machine, text, true);
    }

    [RelayCommand]
    private async Task Review()
    {
        IsOpen = false;
        if (Machine is { } machine)
            await review(machine);
    }

    [RelayCommand]
    private void Dismiss() => IsOpen = false;
}
