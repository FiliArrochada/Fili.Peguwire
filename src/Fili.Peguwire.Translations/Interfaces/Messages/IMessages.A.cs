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
    string Agent_Limits { get; }
    string Agent_QuotaItem { get; }
    /// <summary>A usage window's share beside its bar ({0}, 0–100).</summary>
    string Agent_QuotaShare { get; }
    /// <summary>Time until a usage window resets, short: {0} days and {1} hours.</summary>
    string Agent_LeftDays { get; }
    /// <summary>{0} hours and {1} minutes.</summary>
    string Agent_LeftHours { get; }
    /// <summary>{0} minutes.</summary>
    string Agent_LeftMinutes { get; }
    string Agent_LeftUnderMinute { get; }
    /// <summary>A usage window's time left in Agent details, after its use and reset time; {0} as <see cref="Agent_LeftHours"/>.</summary>
    string Agent_LeftValue { get; }
    string Agent_Until { get; }
    string Agent_SinceUntil { get; }
    string Agent_RateLimitedUntil { get; }
    string Agent_LimitResetAt { get; }
    string Agent_AlertLine { get; }
    string Agent_AndMore { get; }
    string Agent_ChannelName { get; }
    string Agent_BackgroundChannel { get; }
    string Agent_BackgroundText { get; }
}
