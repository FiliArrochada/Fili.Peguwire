using Fili.Peguwire.Companion.Bridge;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.Companion.Containment;

/// <summary>
/// The offered-tools check of one agent process (D14, D46): the tools the agent says it offers its model
/// must be exactly Peguwire's seven, under the names the allow-list gives them (<see cref="ToolCatalog.AllowList"/>):
/// no built-in, no other server's tool, none missing, none twice. Decided once, from the agent's init (Claude
/// Code's <c>system/init</c>); no list at all, or none in time, is a failed check. The bridge holds every tool
/// call until <see cref="Verdict"/> (<see cref="ToolBridgeSession"/>), and whoever runs the agent ends its
/// tree on a failure.
/// </summary>
public sealed class OfferedToolsCheck : IToolCheckGate
{
    readonly TaskCompletionSource<ToolCheck> _verdict = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<ToolCheck> Verdict => _verdict.Task;

    /// <summary>Checks the offered names (null when the agent gave no list) and settles the verdict; a later call changes nothing.</summary>
    public ToolCheck Offered(IReadOnlyList<string?>? names)
    {
        _verdict.TrySetResult(Judge(names));
        return _verdict.Task.Result;
    }

    /// <summary>No list came (the agent ended, or none in time): a failed check.</summary>
    public void Missing() => _verdict.TrySetResult(ToolCheck.Failed);

    /// <summary>Exactly the allow-list's names, each once, in any order.</summary>
    public static ToolCheck Judge(IReadOnlyList<string?>? names)
    {
        if (names is null || names.Count != ToolCatalog.AllowList.Length)
            return ToolCheck.Failed;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
            if (name is null || !ToolCatalog.AllowList.Contains(name) || !seen.Add(name))
                return ToolCheck.Failed;
        return ToolCheck.Passed;
    }
}
