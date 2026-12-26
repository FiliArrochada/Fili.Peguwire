using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

public sealed partial class MainViewModelTests
{
    static Dictionary<string, Terminal> EndedOnes(params string[] addresses) =>
        addresses.ToDictionary(a => a, a => T(a, state: TerminalStates.Finished));

    [Fact]
    public async Task Terminals_removed_but_not_by_peguwire_are_said_and_its_own_removals_are_not()
    {
        _terminals.Sync(EndedOnes("t1", "t2", "t3", "t8", "t9"));

        // Peguwire removes two itself, together: nothing to say.
        await _vm.RemoveConfirmedAsync(Row("t8"));
        await _vm.RemoveConfirmedAsync(Row("t9"));
        _terminals.Sync(EndedOnes("t1", "t2", "t3"));
        Assert.False(_vm.Notices.HasNotice);

        // The core then drops two other ended ones on its own: said, with their addresses and no others.
        _terminals.Sync(EndedOnes("t3"));
        Assert.True(_vm.Notices.HasNotice);
        Assert.StartsWith("2 terminals on This computer were removed, and not by Peguwire: t1, t2.", _vm.Notices.Notice);
    }
}
