namespace Fili.Peguwire.Translations.Languages;

public partial class English
{
    public string Bridge_Usage => "Usage: Fili.Peguwire.Desktop bridge <computer>. Carries Herdr Core's connection to a computer paired here, for hc machine add --via.";
    public string Bridge_NoComputer => "No computer called {0} is paired here. Paired: {1}.";
    public string Bridge_NoneJoined => "none";
    public string Bridge_OnlyConnect => "Through Peguwire, {0} runs only Herdr Core's connection: hc can read, send and run there, but not copy hc over or run other commands (hc machine update, for one).";
    public string Bridge_NotLinked => "This computer's terminals may not reach {0}: allow it in Peguwire first, under that computer in Pair.";
    public string Bridge_NoStore => "This computer has no safe place for pairing keys, so no computer is paired here.";
    public string Board_Open => "Board";
    public string Board_Title => "Board: {0}";
    public string Board_Agents => "Agents";
    public string Board_AgentsNote => "Each line is the agent's own words.";
    public string Board_NoTask => "No task line";
    public string Board_ShowAgent => "Show {0}";
    public string Board_Lanes => "Lanes";
    public string Board_NoLanes => "No lanes";
    public string Board_NoOne => "No one";
    public string Board_RoleHeldBy => "{0}, held by {1}";
    public string Board_RoleUnheld => "{0}, held by no one";
    public string Board_HolderEnded => "{0}, ended";
    public string Board_Queued => "Queued";
    public string Board_QueuedFor => "Queued for {0}";
    public string Board_GivenTo => "Given to {0}";
    public string Board_Checks => "Next checks";
    public string Board_NoChecks => "No checks";
    public string Board_DueNow => "Due now";
    public string Board_DueAt => "Due {0}";
    public string Board_Waits => "Waits on you";
    public string Board_NoWaits => "Nothing waits on you";
    public string Board_Grants => "Grants, as the lead wrote them";
    public string Board_GrantsNote => "Written by an agent. Not proof you said it: check in that terminal.";
    public string Board_NoGrants => "No grants";
    public string Board_GrantUntil => "Until {0}";
    public string Board_GrantEnded => "Ended {0}";
    public string Board_Written => "Lanes and checks written {0} by {1}";
    public string Board_Leases => "Leases";
    public string Board_LeasesNote => "Agents take turns at these by themselves; Peguwire stops nothing for a lease.";
    public string Board_NoLeases => "No leases";
    public string Board_LeaseFree => "Free";
    public string Board_LeaseHeld => "{0}, until {1}";
    public string Board_LeaseHeldEnded => "{0} ended, held until {1}: what it started may still be running";
    public string Board_LeaseWaiting => "Waiting: {0}";
}
