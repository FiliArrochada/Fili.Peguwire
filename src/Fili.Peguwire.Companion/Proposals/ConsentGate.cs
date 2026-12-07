namespace Fili.Peguwire.Companion.Proposals;

/// <summary>How the person said yes.</summary>
public enum ConfirmedBy
{
    /// <summary>The dialog's button, carrying the plan's id and hash.</summary>
    Button,

    /// <summary>A word typed in the conversation.</summary>
    Typed,

    /// <summary>A word spoken, recognised on the device or by a cloud service.</summary>
    Spoken,
}

/// <summary>What a confirmation came to.</summary>
public enum Confirmation
{
    Confirmed,

    /// <summary>A word in conversation does not confirm in the MVP (D36): the dialog's button is asked for, and the plan stays.</summary>
    ButtonNeeded,

    Unknown,
    Expired,
    Changed,
}

/// <summary>
/// The one place a plan becomes the person's (D7, ADR-0030). In the MVP only the dialog's button confirms
/// (D36, FR-9): a typed or spoken yes, whatever it answers, is refused and the button asked for, and the plan
/// stays pending for it. D33's word path (a short answer to a plain question, read back first) comes after
/// the MVP and is not here. Nothing a brain says reaches this class: it takes the person's input only.
/// </summary>
public sealed class ConsentGate(ProposalBook book)
{
    public (Confirmation, ProposalPlan?) Confirm(string id, string hash, ConfirmedBy by)
    {
        if (by != ConfirmedBy.Button)
            return (Confirmation.ButtonNeeded, null);
        return book.Take(id, hash) switch
        {
            (Taken.Taken, { } plan) => (Confirmation.Confirmed, plan),
            (Taken.Expired, _) => (Confirmation.Expired, null),
            (Taken.Changed, _) => (Confirmation.Changed, null),
            _ => (Confirmation.Unknown, null),
        };
    }
}
