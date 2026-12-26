using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

// The other classes of this file are in Fili.Peguwire.CoreTests; this one needs the GUI (its converters), which the core tests do not reference.
public class PaneNoteTests
{
    static bool Shows(params object?[] values) =>
        ShellConverters.PaneNoteVisible.Convert(values, typeof(bool), null, System.Globalization.CultureInfo.InvariantCulture) is true;

    [Fact]
    public void The_waiting_note_gives_way_to_the_away_card()
    {
        Assert.True(Shows(true, false, false, false));   // waiting, this computer
        Assert.False(Shows(true, true, true, false));    // at the foot under the banner
        Assert.False(Shows(true, false, false, true));   // the pane's computer is away: its card says so
    }
}
