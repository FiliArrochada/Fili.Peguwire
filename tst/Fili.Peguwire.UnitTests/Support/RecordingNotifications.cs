using Fili.Peguwire.Common;

namespace Fili.Peguwire.UnitTests;

/// <summary>A system's notifications (<see cref="ISystemNotifications"/>), recording what they were asked to do.</summary>
sealed class RecordingNotifications(bool onByDefault = true, bool canKeepRunning = true, bool blocked = false) : ISystemNotifications
{
    public bool OnByDefault => onByDefault;
    public bool CanKeepRunning => canKeepRunning;
    public bool Blocked => blocked;

    /// <summary>What was shown, in order.</summary>
    public List<(string Key, string Title, string Body)> Shown { get; } = [];

    /// <summary>The keys taken back, in order.</summary>
    public List<string> Withdrawn { get; } = [];

    /// <summary>Every <see cref="KeepRunningLost"/>, in order; lock it to read while the notice runs.</summary>
    public List<bool> Lost { get; } = [];

    /// <summary>The last <see cref="KeepRunningLost"/>; null before any.</summary>
    public bool? LastLost { get { lock (Lost) return Lost.Count == 0 ? null : Lost[^1]; } }

    /// <summary>How many times the system's notification settings were opened.</summary>
    public int Opened { get; private set; }

    public void Show(string key, string title, string body, string? open) => Shown.Add((key, title, body));
    public void Withdraw(string key) => Withdrawn.Add(key);
    public void KeepRunning(bool on) { }
    public void KeepRunningLost(bool lost) { lock (Lost) Lost.Add(lost); }
    public void OpenSystemSettings() => Opened++;
}
