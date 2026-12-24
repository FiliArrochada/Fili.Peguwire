using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Brains;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>BR6's model on its own, without the panel: its download, cancel and removal, and what it tells the panel.</summary>
public sealed class LocalModelViewModelTests
{
    /// <summary>A download that runs until it is cancelled, or ends as <see cref="Finish"/> says.</summary>
    sealed class WaitingLocal : ILocalBrainSetup
    {
        readonly TaskCompletionSource<LocalDownload> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public LocalModelInfo Model { get; } = new("Tiny 1B", 1_234_000_000, "Apache-2.0", "its publisher");
        public LocalUnavailable Why => LocalUnavailable.None;
        public bool Downloaded { get; private set; }
        public int Removed { get; private set; }
        public IBrain? Brain => null;

        public void Finish(LocalDownload outcome) => _done.TrySetResult(outcome);

        public async Task<LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel)
        {
            using var _ = cancel.Register(() => _done.TrySetResult(LocalDownload.Cancelled));
            var outcome = await _done.Task;
            Downloaded = outcome == LocalDownload.Done;
            return outcome;
        }

        public void Remove()
        {
            Removed++;
            Downloaded = false;
        }
    }

    [Fact]
    public async Task A_download_can_be_cancelled_and_says_so_and_only_one_runs_at_a_time()
    {
        var local = new WaitingLocal();
        var (messages, changes) = (new List<string>(), 0);
        var model = new LocalModelViewModel(local, () => false, messages.Add, () => changes++);

        var download = model.DownloadAsync();
        Assert.True(model.Downloading);
        Assert.False(model.CanDownload);
        await model.DownloadAsync(); // a second press while it runs starts nothing
        Assert.Empty(messages);

        model.Cancel();
        await download;
        Assert.Equal(new[] { Tr.Companion_LocalCancelled }, messages);
        Assert.False(model.Downloading);
        Assert.False(model.Downloaded);
        Assert.True(model.CanDownload);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task The_model_is_not_removed_while_a_turn_runs_and_is_once_it_ends()
    {
        var local = new WaitingLocal();
        var (busy, messages, changes) = (true, new List<string>(), 0);
        var model = new LocalModelViewModel(local, () => busy, messages.Add, () => changes++);
        var download = model.DownloadAsync();
        local.Finish(LocalDownload.Done);
        await download;
        Assert.True(model.Downloaded);
        Assert.Equal(1, changes); // the panel offers its brains again once the model is here

        model.Remove();
        Assert.Equal(0, local.Removed);
        Assert.True(model.Downloaded);
        Assert.Equal(Tr.Companion_Busy, messages[^1]);

        busy = false;
        model.Remove();
        Assert.Equal(1, local.Removed);
        Assert.False(model.Downloaded);
        Assert.Equal(Tr.Companion_LocalRemoved, messages[^1]);
        Assert.Equal(2, changes);
    }
}
