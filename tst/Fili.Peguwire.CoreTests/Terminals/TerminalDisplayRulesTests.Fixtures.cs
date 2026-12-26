using Fili.Peguwire.Terminals;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

/// <summary>The terminal these tests and others build, kept apart so the GUI-side tests compile it too.</summary>
public partial class TerminalDisplayRulesTests
{
    internal static Terminal T(string address = "t7", string? status = null, long turn = 0, string? seen = null, bool reported = false,
        string state = TerminalStates.Live, bool pinned = false) => new()
    {
        Address = address,
        State = state,
        Status = status is null ? null : new TerminalStatus { State = status },
        Reported = reported || status is not null,
        Turn = turn,
        Labels = new Dictionary<string, string>
        {
            [TerminalDisplayRules.SeenLabel] = seen ?? "",
            [TerminalDisplayRules.PinnedLabel] = pinned ? "1" : "",
        }.Where(l => l.Value.Length > 0).ToDictionary(),
    };
}
