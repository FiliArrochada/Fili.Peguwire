using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;

namespace Fili.Peguwire.Companion;

/// <summary>
/// A brain that answers from a script (04: F2's acceptance through a scripted brain): each turn's answer is the
/// script's next line, in order, the last one repeated. It reads no tool and sends nothing anywhere. Only a debug
/// build offers it, given <c>--companion-script &lt;file&gt;</c>, for acceptance runs to tell its answers from BR5's.
/// </summary>
public sealed class ScriptedBrain(IReadOnlyList<string> answers) : IBrain
{
    public const string Kind = "scripted";

    int _next;

    public BrainCapabilities Capabilities { get; } = new()
    {
        Kind = Kind,
        Path = new BrainPath(Kind, "", LeavesDevice: false),
    };

    /// <summary>The script's non-empty lines, or null when the file cannot be read or holds none.</summary>
    public static ScriptedBrain? FromFile(string path)
    {
        try
        {
            var lines = File.ReadAllLines(path).Where(l => l.Trim().Length > 0).ToList();
            return lines.Count > 0 ? new ScriptedBrain(lines) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    public Task<BrainAnswer> TurnAsync(string words, ICompanionTools tools, CompanionTurn turn, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var index = Math.Min(Interlocked.Increment(ref _next) - 1, answers.Count - 1);
        return Task.FromResult(new BrainAnswer(BrainFailure.None, answers[index]));
    }
}
