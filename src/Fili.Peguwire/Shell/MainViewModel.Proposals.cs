using Fili.Peguwire.Companion.Proposals;
using Fili.Peguwire.Connection;

namespace Fili.Peguwire.Shell;

public sealed partial class MainViewModel
{
    /// <summary>The companion's panel, when the head turned it on (<see cref="Companion.CompanionOptions"/>); null: no companion at all.</summary>
    public Companion.CompanionViewModel? Companion
    {
        get => _companion;
        set
        {
            if (value is not null)
                value.SettingsAsked = () => ShowSettings(atCompanion: true);
            SetProperty(ref _companion, value);
        }
    }

    Companion.CompanionViewModel? _companion;

    /// <summary>The companion's proposals in this window's dialogs (<see cref="ProposalDesk"/>).</summary>
    internal ProposalDesk Proposals { get; }

    /// <summary>
    /// Takes the companion's proposals (set by the app once): each one added opens today's dialog for it, a
    /// start in New terminal, an answer beside its pane. Nothing runs until that dialog's button.
    /// </summary>
    public void UseProposals(ProposalBook book, ConsentGate gate) => Proposals.Use(book, gate);

    /// <summary>Focuses the pane showing <paramref name="address"/> of <paramref name="machine"/>; false when no pane shows it.</summary>
    bool FocusShown(Machine machine, string address)
    {
        if (Slots.FirstOrDefault(s => s.Item is { } i && i.Address == address && OwnerOf(i) == machine) is not { Pane: not null } slot)
            return false;
        FocusPane(slot.Index);
        return true;
    }
}
