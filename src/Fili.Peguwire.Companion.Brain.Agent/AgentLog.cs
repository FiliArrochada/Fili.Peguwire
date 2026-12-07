using Fili.Peguwire.Companion.Containment;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>
/// The only place <c>.Brain.Agent</c> logs (NFR-11), as <see cref="CompanionLog"/> is for the core: every
/// parameter a number or an enum, never a path, a version, a name or anything an agent or the person wrote.
/// </summary>
public static partial class AgentLog
{
    [LoggerMessage(EventId = 2911, Level = LogLevel.Information, Message = "Companion agent turn ended: {End} (folder {Folder}), init {InitMs} ms, {Reads} reads answered, {StderrLines} error lines, {Ms} ms")]
    public static partial void TurnEnded(ILogger log, AgentRunEnd end, FolderRefusal folder, long initMs, int reads, int stderrLines, long ms);

    [LoggerMessage(EventId = 2912, Level = LogLevel.Information, Message = "Companion self-test: {State}")]
    public static partial void SelfTested(ILogger log, SelfTestState state);

    [LoggerMessage(EventId = 2913, Level = LogLevel.Information, Message = "Companion sweep at start: {Configs} configurations, {Processes} processes ended")]
    public static partial void Swept(ILogger log, int configs, int processes);

    [LoggerMessage(EventId = 2914, Level = LogLevel.Warning, Message = "Companion refused the person's words: self-test {State}")]
    public static partial void WordsRefused(ILogger log, SelfTestState state);
}
