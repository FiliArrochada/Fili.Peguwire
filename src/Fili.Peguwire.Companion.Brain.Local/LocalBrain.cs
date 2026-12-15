using Fili.Peguwire.Companion.Brain.OpenAi;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Consent;
using Fili.Peguwire.Companion.Tools;
using Fili.Peguwire.Companion.Turns;

namespace Fili.Peguwire.Companion.Brain.Local;

/// <summary>
/// BR6 (ADR-0032): a model on this device. The engine is started on the first turn and reached through its socket;
/// the turn is <see cref="ModelBrain"/>'s, over tools that add clock fields (<see cref="CheckedTools"/>); the answer
/// is shown only if <see cref="FactCheck"/> traces every time, number and name in it to this turn's results or the
/// person's words (D55, D56), else the turn is <see cref="BrainFailure.Unchecked"/> and BR5 answers beside it. Its
/// data never leaves the device, so it needs no path consent and works with *local only* on.
/// </summary>
public sealed class LocalBrain(ILocalEngine engine, string model, ICompanionData data, TimeZoneInfo? zone = null) : IBrain, IDisposable
{
    /// <summary>The name the engine is asked for: it serves the one model it loaded.</summary>
    const string ModelName = "local";

    public BrainCapabilities Capabilities { get; } = new()
    {
        Kind = BrainKinds.Local,
        Path = new BrainPath(BrainKinds.Local, "this device", LeavesDevice: false),
        UsesTools = true,
        Streams = false,
        Cost = BrainCost.None,
        Contained = false,
    };

    readonly Lock _lock = new();
    ModelBrain? _brain;
    string? _socket;

    public async Task<BrainAnswer> TurnAsync(string words, ICompanionTools tools, CompanionTurn turn, CancellationToken cancel)
    {
        if (await engine.EnsureAsync(model, cancel).ConfigureAwait(false) is not { } socket)
            return new BrainAnswer(BrainFailure.Missing);
        var brain = BrainFor(socket);
        var now = data.Now;
        var zoneUsed = zone ?? TimeZoneInfo.Local;
        var checkedTools = new CheckedTools(tools, now, zoneUsed);
        var answer = await brain.TurnAsync(words, checkedTools, turn, cancel).ConfigureAwait(false);
        if (!answer.Answered || answer.Text is not { } text)
            return answer;
        var verdict = FactCheck.Check(text, words, checkedTools.Results, await VocabularyAsync(cancel).ConfigureAwait(false), now, zoneUsed);
        return verdict.Passed ? answer : new BrainAnswer(BrainFailure.Unchecked, Usage: answer.Usage);
    }

    /// <summary>Every name a person could see here: each terminal's shown name, its agent and its computer.</summary>
    async Task<IReadOnlyList<string>> VocabularyAsync(CancellationToken cancel)
    {
        var names = new List<string>(["claude", "codex", "gemini", "copilot", "opencode", "cursor", "hermes", "cline"]);
        foreach (var t in await data.TerminalsAsync(cancel).ConfigureAwait(false))
        {
            names.Add(SafeText.NameOf(t));
            names.Add(t.Computer);
            if (t.Agent?.Agent is { } agent)
                names.Add(agent);
        }
        return names;
    }

    ModelBrain BrainFor(string socket)
    {
        lock (_lock)
        {
            if (_brain is null || _socket != socket)
            {
                _brain?.Dispose();
                _brain = new ModelBrain(new ModelEndpoint(ModelTransport.SocketAddress, ModelName), ModelTransport.OverSocket(socket), Capabilities);
                _socket = socket;
            }
            return _brain;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _brain?.Dispose();
            _brain = null;
        }
    }
}
