using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Tools;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Companion;

/// <summary>How a tool call ended, as the log records it.</summary>
public enum ToolOutcome
{
    Answered,
    Declined,
    Invalid,
    Refused,
    Failed,
}

/// <summary>
/// The only place the companion's core logs (NFR-11). Every parameter is a number or an enum: tool ids,
/// outcomes, counts and durations, never a string a brain, an agent or the person could have written, and
/// never an exception's message. A static check (LogCallScan) fails the build's tests when any other
/// type here calls a logger, or when a method here takes anything else.
/// </summary>
public static partial class CompanionLog
{
    [LoggerMessage(EventId = 2901, Level = LogLevel.Information, Message = "Companion tool {Tool}: {Outcome}, {Items} items, {Bytes} bytes, {Ms} ms")]
    public static partial void ToolCalled(ILogger log, ToolId tool, ToolOutcome outcome, int items, int bytes, long ms);

    [LoggerMessage(EventId = 2902, Level = LogLevel.Information, Message = "Companion bridge held a call {Ms} ms for the tool check: {Verdict}")]
    public static partial void CallHeld(ILogger log, long ms, ToolCheck verdict);

    [LoggerMessage(EventId = 2903, Level = LogLevel.Information, Message = "Companion bridge ended: {End}, {Calls} calls, {Ms} ms")]
    public static partial void BridgeEnded(ILogger log, BridgeEnd end, int calls, long ms);

    [LoggerMessage(EventId = 2904, Level = LogLevel.Warning, Message = "Companion bridge refused a request: {Reason}")]
    public static partial void Refused(ILogger log, BridgeRefusal reason);
}
