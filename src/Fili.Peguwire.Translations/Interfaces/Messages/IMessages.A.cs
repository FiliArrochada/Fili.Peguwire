namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string Agents_NeedsYou { get; }
    string Agents_Working { get; }
    string Agents_Done { get; }
    string Agents_Idle { get; }
    string About_Text { get; }
    string About_Missing { get; }
    string Agent_Context { get; }
    string Agent_CompactedOnce { get; }
    string Agent_CompactedMany { get; }
    string Agent_Details { get; }
    string Agent_Agent { get; }
    string Agent_Session { get; }
    string Agent_Model { get; }
    string Agent_ContextLabel { get; }
    string Agent_ContextOf { get; }
    string Agent_ContextUsed { get; }
    string Agent_Tokens { get; }
    string Agent_TokensInOut { get; }
    string Agent_TokensCached { get; }
    string Agent_Cost { get; }
    string Agent_CostValue { get; }
    string Agent_Premium { get; }
    string Agent_Compactions { get; }
    string Agent_CompactionsLast { get; }
    string Agent_LimitWindow { get; }
    string Agent_LimitUsed { get; }
    string Agent_LimitResets { get; }
    string Agent_RateLimited { get; }
    string Agent_Since { get; }
    string Agent_Reported { get; }
    string Agent_WindowHours { get; }
    string Agent_WindowDays { get; }
    /// <summary>Time until a usage window resets, short: {0} days and {1} hours.</summary>
    string Agent_LeftDays { get; }
    /// <summary>{0} hours and {1} minutes.</summary>
    string Agent_LeftHours { get; }
    /// <summary>{0} minutes.</summary>
    string Agent_LeftMinutes { get; }
    string Agent_LeftUnderMinute { get; }
    /// <summary>A usage window's time left in Agent details, after its use and reset time; {0} as <see cref="Agent_LeftHours"/>.</summary>
    string Agent_LeftValue { get; }
    /// <summary>What every request to the model sends again, short, for the header: {0} the context's tokens (52k).</summary>
    string Agent_ReReads { get; }
    /// <summary>Agent details' row of what each request sends.</summary>
    string Agent_PerRequest { get; }
    /// <summary>Its value: {0} the context's tokens, short.</summary>
    string Agent_PerRequestValue { get; }
    /// <summary>What the latest turn cost: {0} a cost as <see cref="Agent_CostValue"/>.</summary>
    string Agent_LastTurn { get; }
    /// <summary>Agent details' row of the turns: their count, what each re-reads, what the last cost.</summary>
    string Agent_Turns { get; }
    /// <summary>The pane header's cue to start fresh (design 22 D21): {0} a fresh session's tokens here, short (52k).</summary>
    string Agent_FreshCue { get; }
    /// <summary>The same cue when no fresh session of this agent was measured here.</summary>
    string Agent_FreshCueUnmeasured { get; }
    /// <summary>The cue's tooltip: {0} what each turn re-reads now ("171k tokens" or "context 62%"), {1} a fresh session's tokens.</summary>
    string Agent_FreshTip { get; }
    string Agent_FreshPayback { get; }
    /// <summary>The cue's tooltip when no fresh session was measured: {0} as in <see cref="Agent_FreshTip"/>.</summary>
    string Agent_FreshTipUnmeasured { get; }
    /// <summary>The status bar's warning near a usage limit: {0} the agent, {1} the window (5h), {2} its share used.</summary>
    string Agent_UsageNear { get; }
    /// <summary>The same when the agent stopped on a limit with no reset reported: {0} the agent.</summary>
    string Agent_UsageLimited { get; }
    /// <summary>The same with its reset: {0} the agent, {1} the time.</summary>
    string Agent_UsageLimitedUntil { get; }
    /// <summary>The warning's tooltip and spoken name: {0} the agent, {1} every window with its use and reset.</summary>
    string Agent_UsageTip { get; }
    /// <summary>Added to it: {0} the sessions offering a fresh start, by title.</summary>
    string Agent_UsageFresh { get; }
    string Agent_Until { get; }
    string Agent_SinceUntil { get; }
    string Agent_RateLimitedUntil { get; }
    string Agent_LimitResetAt { get; }
    string Agent_LimitResetFresh { get; }
    string Agent_FullAt { get; }
    string Agent_FullTip { get; }
    string Agent_AlertLine { get; }
    string Agent_AndMore { get; }
    string Agent_ChannelName { get; }
    string Agent_BackgroundChannel { get; }
    string Agent_BackgroundText { get; }
}
