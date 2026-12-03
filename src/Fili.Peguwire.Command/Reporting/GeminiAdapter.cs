namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// Gemini CLI reports no state of its own, so its hooks report it: <c>BeforeAgent</c> working,
/// <c>AfterAgent</c> done, a <c>ToolPermission</c> notification blocked, <c>SessionStart</c> idle.
/// <c>AfterModel</c> gives the prompt's tokens and the model. Compactions are not counted:
/// <c>PreCompress</c> (trigger auto) fires at the start of every turn, compressed or not (0.71.1, seen
/// on the test machine), so it says nothing.
/// </summary>
internal sealed class GeminiAdapter : IAgentAdapter
{
    public string Agent => "gemini";

    public IReadOnlySet<string> TurnEnds { get; } = new HashSet<string>(["AfterAgent"], StringComparer.Ordinal);

    public string? Session(ReportInput input) => Json.Str(input.Json, "session_id");

    public bool StartsTurn(ReportInput input) => input.Event == "BeforeAgent";

    /// <summary>
    /// <c>AfterTool</c> fires after every call; its <c>tool_response</c> holds an optional <c>error</c>
    /// (<c>{message, type}</c>, seen with 0.71.1 for a missing file), which alone says it failed. A shell
    /// command's non-zero exit sets none (its code is only in the output text, never read), so such a
    /// failure is not counted. A command's <c>description</c> is the model's own wording, new each call.
    /// </summary>
    public string? FailedCall(ReportInput input) =>
        input.Event == "AfterTool" && Json.At(input.Json, "tool_response.error") is { } error
            && !(error.ValueKind == System.Text.Json.JsonValueKind.String && error.GetString()!.Length == 0)
            && error.ValueKind != System.Text.Json.JsonValueKind.False
            ? Json.Call(input.Json, "tool_name", "tool_input", "description")
            : null;

    public AdapterResult Read(ReportInput input, AgentRecord previous, IAgentFiles files)
    {
        var j = input.Json;
        var r = previous with { Session = Session(input) ?? previous.Session };

        switch (input.Event)
        {
            case "SessionStart":
                return new AdapterResult(r with { RateLimitedAt = null }, "idle");
            case "BeforeAgent":
                return new AdapterResult(r, "working");
            case "AfterAgent":
                return new AdapterResult(r, "done");
            case "Notification" when Json.Str(j, "notification_type") == "ToolPermission":
                return new AdapterResult(r, "blocked", "permission");
            case "AfterModel":
                var used = Json.Long(j, "llm_response.usageMetadata.promptTokenCount");
                r = r with { Model = Json.Str(j, "llm_request.model") ?? r.Model };
                if (used is not null)
                    r = r with { Ctx = new ContextUse(used, r.Ctx?.Size, Json.Percent(used, r.Ctx?.Size)) };
                return new AdapterResult(r);
            default:
                return new AdapterResult(r);
        }
    }
}
