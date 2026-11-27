using System.ComponentModel;
using System.Runtime.InteropServices;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A busy clipboard (Remote Desktop's clipboard sync holding it) is tried again and then reported,
/// never thrown: from a click handler it closed the app.
/// </summary>
public class ClipboardAttemptsTests
{
    public ClipboardAttemptsTests() => ClipboardAttempts.Pause = TimeSpan.Zero;

    [Fact]
    public async Task A_clipboard_busy_for_a_moment_is_tried_again()
    {
        var calls = 0;
        var done = await ClipboardAttempts.TryAsync(() =>
        {
            if (++calls == 1)
                throw new TimeoutException("Timeout opening clipboard.");
            return Task.CompletedTask;
        });
        Assert.True(done);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task A_clipboard_that_stays_busy_is_reported_not_thrown()
    {
        var calls = 0;
        var done = await ClipboardAttempts.TryAsync(() =>
        {
            calls++;
            throw new COMException("CLIPBRD_E_CANT_OPEN", unchecked((int)0x800401D0));
        });
        Assert.False(done);
        Assert.Equal(ClipboardAttempts.Attempts, calls);
    }

    [Fact]
    public async Task A_win32_failure_counts_as_busy()
    {
        var done = await ClipboardAttempts.TryAsync(() => throw new Win32Exception(5));
        Assert.False(done);
    }

    [Fact]
    public async Task Any_other_failure_is_not_hidden()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => ClipboardAttempts.TryAsync(() => throw new InvalidOperationException()));
    }

    [Fact]
    public async Task A_result_comes_back_or_the_busy_value()
    {
        Assert.True(await ClipboardAttempts.TryAsync(() => Task.FromResult(true), busy: false));
        Assert.Null(await ClipboardAttempts.TryAsync<bool?>(() => throw new TimeoutException(), busy: null));
    }
}
