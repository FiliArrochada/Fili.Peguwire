namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string Agents_NeedsYou { get; }
    string Agents_Working { get; }
    string Agents_Done { get; }
    string Agents_Idle { get; }
    string About_Text { get; }
    string About_Missing { get; }
    string Ask_Title { get; }
    string Ask_Show { get; }
    string Ask_Dismiss { get; }
    string Ask_LinkTitle { get; }
    string Ask_UnlinkTitle { get; }
    string Ask_Review { get; }
    string Ask_LinkReview { get; }
    string Ask_LinkNotJoined { get; }
    string Ask_LinkElsewhere { get; }
    string Ask_CommandTitle { get; }
    string Ask_QuestionTitle { get; }
    string Ask_AnswerNote { get; }
    string Ask_OwnWords { get; }
    string Ask_SendOwn { get; }
    string Ask_AnswerNotSent { get; }
    string Ask_CommandNever { get; }
    string Ask_Copy { get; }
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
    string Agent_ChannelName { get; }
    string Agent_BackgroundChannel { get; }
    string Agent_BackgroundText { get; }
    /// <summary>The background notice once a computer's line is lost and waits for the person (22d #23).</summary>
    string Agent_BackgroundLost { get; }
    /// <summary>Added to the context row when the last request and its response came to more than 200k tokens.</summary>
    string Agent_Over200k { get; }
    /// <summary>Agent details' row of the last request's tokens, split.</summary>
    string Agent_LastRequest { get; }
    /// <summary>Its fresh input: {0} tokens, short.</summary>
    string Agent_RequestNew { get; }
    /// <summary>Its tokens written to the prompt cache: {0} tokens, short.</summary>
    string Agent_RequestCacheWrite { get; }
    /// <summary>The response's tokens: {0}, short.</summary>
    string Agent_RequestOut { get; }
    /// <summary>Agent details' row of the prompt cache's state.</summary>
    string Agent_PromptCache { get; }
    /// <summary>The cache still holds the conversation: {0} the time it goes cold.</summary>
    string Agent_CacheWarmUntil { get; }
    /// <summary>The cache no longer holds it: {0} the time it went cold.</summary>
    string Agent_CacheColdSince { get; }
    /// <summary>Warm, with no time said.</summary>
    string Agent_CacheWarm { get; }
    /// <summary>Cold, with no time said.</summary>
    string Agent_CacheCold { get; }
    /// <summary>The cache's lifetime: {0} as Agent_WindowHours or Agent_LeftMinutes.</summary>
    string Agent_CacheTtl { get; }
    /// <summary>While warm: {0} tokens the next request writes again if it comes after the cache went cold.</summary>
    string Agent_CacheRecacheIfCold { get; }
    /// <summary>While cold: {0} tokens the next request writes again.</summary>
    string Agent_CacheRecacheNext { get; }
    /// <summary>Agent details' row of how the cache fared this session.</summary>
    string Agent_CacheSession { get; }
    /// <summary>The share of the session's input read from the cache: {0} a percentage.</summary>
    string Agent_CacheHits { get; }
    /// <summary>Tokens written to the cache this session: {0}, short.</summary>
    string Agent_CacheWritten { get; }
    /// <summary>One request that wrote again what the cache held.</summary>
    string Agent_CacheMissOnce { get; }
    string Agent_CacheMissMany { get; }
    /// <summary>The main conversation's requests this session.</summary>
    string Agent_CacheRequestOnce { get; }
    string Agent_CacheRequestMany { get; }
    /// <summary>Added to the fresh cue's tooltip and the Start fresh confirmation while the prompt cache is cold: {0} tokens going on writes again.</summary>
    string Agent_FreshCold { get; }
    /// <summary>The same when the size to write again is not said.</summary>
    string Agent_FreshColdUnsized { get; }
}
