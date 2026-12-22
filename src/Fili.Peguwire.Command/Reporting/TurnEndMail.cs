using System.Text.Json;
using Fili.Peguwire.Command.Layout;
using HerdrNet;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// Hands a terminal its waiting mail at the end of an agent's turn (design 35 §4 item 3; D83, D94): Claude Code's
/// <c>Stop</c> and Copilot's <c>agentStop</c>, the two agents the spike proved take a <c>block</c> answer as a message
/// and treat it as data. The one hook call that prints anything, and only then: the messages are taken out of the
/// mail first, so a second turn end (<c>stop_hook_active</c>) finds none and the agent is never held in a loop.
/// </summary>
internal static class TurnEndMail
{
    /// <summary>The agents and events that deliver: each proved by the spike (D94); any other agent gets nothing.</summary>
    internal static bool Delivers(string agent, string @event) => (agent, @event) is ("claude", "Stop") or ("copilot", "agentStop");

    /// <summary>
    /// The hook's answer for <paramref name="input"/>: <c>{"decision": "block", "reason": …}</c> with what
    /// <paramref name="take"/> handed over, or null (print nothing): another agent or event, a turn already held
    /// once (<c>stop_hook_active</c>), or no mail.
    /// </summary>
    internal static string? Answer(string agent, ReportInput input, Func<string?> take)
    {
        if (!Delivers(agent, input.Event) || Json.Bool(input.Json, "stop_hook_active") is true)
            return null;
        return take() is { } text
            ? $"{{\"decision\": \"block\", \"reason\": {JsonSerializer.Serialize(text, MailVerbJson.Default.String)}}}"
            : null;
    }

    /// <summary>This terminal's messages, from the core it runs in; null outside a Herdr Core terminal or on any failure.</summary>
    internal static string? Take(CancellationToken cancel)
    {
        var terminal = Environment.GetEnvironmentVariable("HC_TERMINAL_ID");
        if (string.IsNullOrEmpty(terminal))
            return null;
        try
        {
            return TakeAsync(Environment.GetEnvironmentVariable("HC_SESSION"), terminal, cancel).GetAwaiter().GetResult();
        }
        catch (Exception)
        {
            return null; // never the agent's problem
        }
    }

    static async Task<string?> TakeAsync(string? session, string terminal, CancellationToken cancel)
    {
        await using var core = await HerdrConnection.ConnectAsync(string.IsNullOrEmpty(session) ? null : session, cancellationToken: cancel).ConfigureAwait(false);
        return await new LayoutVerbs(new HerdrLayoutCore(core), TextWriter.Null, TextWriter.Null, terminal, false,
            () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).TakeForTurnEndAsync(cancel).ConfigureAwait(false);
    }
}
