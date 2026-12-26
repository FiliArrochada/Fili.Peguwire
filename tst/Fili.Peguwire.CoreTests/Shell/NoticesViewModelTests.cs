using Fili.Peguwire.Shell;
using Xunit;

namespace Fili.Peguwire.UnitTests;

public sealed class NoticesViewModelTests
{
    readonly InlineDispatcher _ui = new();

    [Fact]
    public void A_notice_that_replaces_another_is_not_cleared_by_the_first_ones_timer()
    {
        var notices = new NoticesViewModel(_ui);

        notices.Show("copied");
        notices.Show("the core refused", error: true);
        _ui.FireDue();

        Assert.True(notices.HasNotice);
        Assert.Equal("the core refused", notices.Notice);
        Assert.Equal(["the core refused", "copied"], notices.RecentNotices.Select(n => n.Text));
    }

    [Fact]
    public void A_notice_stays_as_long_as_its_caller_says_and_otherwise_six_seconds()
    {
        var notices = new NoticesViewModel(_ui);

        notices.Show("two removed", TimeSpan.FromSeconds(20));
        notices.Show("nothing needs you");

        Assert.Equal([TimeSpan.FromSeconds(20), NoticesViewModel.ShownFor], _ui.Due.Select(d => d.Delay));
        Assert.Equal(TimeSpan.FromSeconds(6), NoticesViewModel.ShownFor);
    }

    [Fact]
    public async Task A_notice_with_an_action_stays_longer_can_be_dismissed_and_runs_it_once_then_goes()
    {
        var notices = new NoticesViewModel(_ui);
        var runs = 0;

        notices.Show("api and api 2 share a tree", action: new NoticeAction("Show both", () => { runs++; return Task.CompletedTask; }));

        Assert.Equal((true, "Show both", true), (notices.HasNoticeAction, notices.NoticeActionLabel, notices.CanDismissNotice));
        Assert.Equal(NoticesViewModel.ActionShownFor, Assert.Single(_ui.Due).Delay);
        Assert.True(NoticesViewModel.ActionShownFor > NoticesViewModel.ShownFor);
        await notices.RunNoticeActionCommand.ExecuteAsync(null);
        Assert.Equal(1, runs);
        Assert.False(notices.HasNotice);

        // The next plain notice has none.
        notices.Show("copied");
        Assert.Equal((false, false), (notices.HasNoticeAction, notices.CanDismissNotice));
        await notices.RunNoticeActionCommand.ExecuteAsync(null);
        Assert.Equal(1, runs);
    }
}
