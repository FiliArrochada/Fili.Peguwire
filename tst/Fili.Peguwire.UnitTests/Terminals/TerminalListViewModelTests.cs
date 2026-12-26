using Fili.Peguwire.Common;
using Fili.Peguwire.Terminals;
using HerdrNet.Model;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

// The rest of this class is in Fili.Peguwire.CoreTests; these tests need the GUI (its badge art), which the core tests do not reference.
public class TerminalListViewModelTests
{
    [Fact]
    public void The_app_badge_says_who_needs_you_and_who_is_done()
    {
        Assert.Equal("2 need action, 1 done", Fili.Peguwire.Shell.AppBadgeArt.Description(2, 1));
        Assert.Equal("3 done", Fili.Peguwire.Shell.AppBadgeArt.Description(0, 3));
        Assert.Equal("", Fili.Peguwire.Shell.AppBadgeArt.Description(0, 0));
        Assert.Equal("7", Fili.Peguwire.Shell.AppBadgeArt.Label(7));
        Assert.Equal("9+", Fili.Peguwire.Shell.AppBadgeArt.Label(10));
    }
}
