namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    /// <summary>The *Get started* card's heading, and its palette entry (design 19 §4 A).</summary>
    string GetStarted_Title { get; }
    /// <summary>Step 1, ticked by a terminal running.</summary>
    string GetStarted_Terminal { get; }
    /// <summary>Step 2, ticked on a later start with that terminal still running.</summary>
    string GetStarted_Reopen { get; }
    /// <summary>Step 3, ticked by an agent's first reported state.</summary>
    string GetStarted_Agent { get; }
    /// <summary>Step 4 (a computer only), ticked once a device is paired.</summary>
    string GetStarted_Phone { get; }
    /// <summary>Step 3's button for someone without an agent: shows how each state looks.</summary>
    string GetStarted_ShowMe { get; }
    /// <summary>Hides the card on this device; the palette brings it back.</summary>
    string GetStarted_Hide { get; }
    /// <summary>A step's accessible name once done ({0}: the step).</summary>
    string GetStarted_StepDone { get; }
    /// <summary>The heading of the states shown by *Show me*.</summary>
    string GetStarted_StatesTitle { get; }
    string GetStarted_WorkingMeans { get; }
    string GetStarted_NeedsYouMeans { get; }
    string GetStarted_DoneMeans { get; }
    string GetStarted_IdleMeans { get; }
}
