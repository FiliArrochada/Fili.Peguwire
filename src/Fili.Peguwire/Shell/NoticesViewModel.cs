using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;

namespace Fili.Peguwire.Shell;

/// <summary>
/// A short message about the last action (UX-008): an error (from the core, mostly) stays until
/// dismissed; anything else clears itself. Each is kept in <see cref="RecentNotices"/>.
/// </summary>
public sealed partial class NoticesViewModel(IUiDispatcher ui) : ObservableObject
{
    IDisposable? _timer;

    /// <summary>How many notices <see cref="RecentNotices"/> keeps.</summary>
    public const int RecentNoticeCount = 10;

    /// <summary>How long a notice that is not an error stays, unless the caller says.</summary>
    public static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(6);

    [ObservableProperty] private string _notice = "";
    [ObservableProperty] private bool _hasNotice;

    /// <summary>The notice shown is an error: it waits for <see cref="DismissNoticeCommand"/>.</summary>
    [ObservableProperty] private bool _noticeIsError;

    /// <summary>The last notices, newest first, to read again after they went (palette, status bar).</summary>
    public ObservableCollection<NoticeEntry> RecentNotices { get; } = [];

    /// <summary>There is something to read again: the status bar offers it.</summary>
    [ObservableProperty] private bool _hasRecentNotices;

    [RelayCommand]
    private void DismissNotice()
    {
        _timer?.Dispose();
        _timer = null;
        HasNotice = false;
    }

    /// <summary>Shows <paramref name="text"/> in place of the notice before it, and keeps it.</summary>
    public void Show(string text, TimeSpan? showFor = null, bool error = false)
    {
        _timer?.Dispose();
        _timer = null;
        (Notice, NoticeIsError, HasNotice) = (text, error, true);
        RecentNotices.Insert(0, new NoticeEntry(text, DateTimeOffset.Now, error));
        while (RecentNotices.Count > RecentNoticeCount)
            RecentNotices.RemoveAt(RecentNotices.Count - 1);
        HasRecentNotices = true;
        if (!error)
            _timer = ui.PostAfter(showFor ?? ShownFor, () => HasNotice = false);
    }
}
