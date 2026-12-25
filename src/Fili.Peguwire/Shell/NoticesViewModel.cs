using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;

namespace Fili.Peguwire.Shell;

/// <summary>
/// A short message about the last action (UX-008): an error (from the core, mostly) stays until
/// dismissed; anything else clears itself. Each is kept in <see cref="RecentNotices"/>. A notice may offer
/// one action (<see cref="NoticeAction"/>: *Show both*, *Show*), which stays longer and can be dismissed.
/// </summary>
public sealed partial class NoticesViewModel(IUiDispatcher ui) : ObservableObject
{
    IDisposable? _timer;

    /// <summary>How many notices <see cref="RecentNotices"/> keeps.</summary>
    public const int RecentNoticeCount = 10;

    /// <summary>How long a notice that is not an error stays, unless the caller says.</summary>
    public static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(6);

    /// <summary>How long a notice with an action stays, so there is time to reach its button.</summary>
    public static readonly TimeSpan ActionShownFor = TimeSpan.FromSeconds(20);

    NoticeAction? _action;

    [ObservableProperty] private string _notice = "";
    [ObservableProperty] private bool _hasNotice;

    /// <summary>The notice shown is an error: it waits for <see cref="DismissNoticeCommand"/>.</summary>
    [ObservableProperty] private bool _noticeIsError;

    /// <summary>The notice shown offers an action: its button, and a dismiss button beside it.</summary>
    [ObservableProperty] private bool _hasNoticeAction;

    /// <summary>The action's words (its button's label and name).</summary>
    [ObservableProperty] private string _noticeActionLabel = "";

    /// <summary>The notice can be dismissed by hand: an error, or one with an action.</summary>
    [ObservableProperty] private bool _canDismissNotice;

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

    /// <summary>Runs the notice's action once, and the notice goes.</summary>
    [RelayCommand]
    private Task RunNoticeActionAsync()
    {
        var action = _action;
        DismissNotice();
        return action?.Run() ?? Task.CompletedTask;
    }

    /// <summary>Shows <paramref name="text"/> in place of the notice before it, and keeps it; <paramref name="action"/> is its one button.</summary>
    public void Show(string text, TimeSpan? showFor = null, bool error = false, NoticeAction? action = null)
    {
        _timer?.Dispose();
        _timer = null;
        _action = action;
        (NoticeActionLabel, HasNoticeAction, CanDismissNotice) = (action?.Label ?? "", action is not null, error || action is not null);
        (Notice, NoticeIsError, HasNotice) = (text, error, true);
        RecentNotices.Insert(0, new NoticeEntry(text, DateTimeOffset.Now, error));
        while (RecentNotices.Count > RecentNoticeCount)
            RecentNotices.RemoveAt(RecentNotices.Count - 1);
        HasRecentNotices = true;
        if (!error)
            _timer = ui.PostAfter(showFor ?? (action is null ? ShownFor : ActionShownFor), () => HasNotice = false);
    }
}

/// <summary>A notice's one action: its words and what it does (it only opens or shows, never changes a terminal).</summary>
public sealed record NoticeAction(string Label, Func<Task> Run);
