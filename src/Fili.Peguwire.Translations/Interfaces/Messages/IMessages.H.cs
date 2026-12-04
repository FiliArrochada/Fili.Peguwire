namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    /// <summary>The row menu's entry for Start fresh with handoff (docs/design/22 D19).</summary>
    string Handoff_Menu { get; }
    /// <summary>The confirmation's title; {0} the terminal.</summary>
    string Handoff_Title { get; }
    /// <summary>What will happen; {0} the terminal, {1} the handoff file.</summary>
    string Handoff_Body { get; }
    /// <summary>Above the body when the saving is known; {0} what each request sends now, {1} what a fresh session began at (both "51.5k").</summary>
    string Handoff_Saving { get; }
    string Handoff_Confirm { get; }
    /// <summary>While the agent writes; {0} the terminal.</summary>
    string Handoff_Asking { get; }
    /// <summary>Typed into the agent, as the person would; {0} the file. It must ask for that file alone.</summary>
    string Handoff_Request { get; }
    /// <summary>Typed into the fresh agent; {0} the file.</summary>
    string Handoff_Read { get; }
    string Handoff_TypesFirst { get; }
    string Handoff_TypesCommand { get; }
    string Handoff_RunsCommand { get; }
    string Handoff_TypesRead { get; }
    /// <summary>{0} the terminal.</summary>
    string Handoff_StillWorking { get; }
    /// <summary>{0} the terminal, {1} the file.</summary>
    string Handoff_NotWritten { get; }
    /// <summary>{0} the file.</summary>
    string Handoff_CannotCheck { get; }
    /// <summary>{0} the new terminal.</summary>
    string Handoff_Started { get; }
    /// <summary>{0} the new terminal, {1} the file.</summary>
    string Handoff_ReadByHand { get; }
    /// <summary>{0} the terminal.</summary>
    string Handoff_NotKnown { get; }
    /// <summary>After a handoff: {0} the fresh terminal, {1} the old one, which was ended.</summary>
    string Handoff_Replaced { get; }
    /// <summary>The same when the old one could not be ended.</summary>
    string Handoff_NotEnded { get; }
}
