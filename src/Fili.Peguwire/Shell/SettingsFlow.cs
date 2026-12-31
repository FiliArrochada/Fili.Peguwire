using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Settings;

namespace Fili.Peguwire.Shell;

/// <summary>
/// What Settings saves and what the window reads from this device's files: the settings window's fields kept,
/// joined computers it removed or renamed let go, the *Agents* window's archives and project names, and the
/// diagnostics. Taking saved settings into use (shortcuts, computers, the font) is the window's
/// (<see cref="MainViewModel.ApplySettings"/>). UI thread.
/// </summary>
/// <param name="computers">Every computer in the window, as it is now.</param>
/// <param name="joins">This device's joined computers, where it joins any.</param>
/// <param name="links">The links made for joined computers, once the head sets them.</param>
public sealed class SettingsFlow(SettingsStore settings, Func<IReadOnlyList<Machine>> computers, Pairing.IComputerJoining? joins,
    Func<Pairing.ComputerLinks?> links)
{
    /// <summary>
    /// Keeps what the settings window saved, against the connections it opened with (<paramref name="opened"/>):
    /// only the window's fields, since the last view may have moved on while it was open. True when the
    /// terminals' font changed (the shown panes attach again at their new size).
    /// </summary>
    public bool Save(IReadOnlyList<ConnectionProfile> opened, AppSettings saved, RunLog? log)
    {
        var before = settings.Current;
        // A joined computer removed in Settings takes its key with it: one the window listed and no longer does
        // (one joined while it was open was never listed, so is not removed).
        foreach (var gone in opened.Where(c => c.Paired is not null && saved.Connections.All(s => s.Paired?.Id != c.Paired.Id)
                     && before.Connections.Any(n => n.Paired?.Id == c.Paired.Id)))
            joins?.Forget(gone.Paired!.Id);
        // One renamed: its link names it by the old name, which a computer joined later could take; it goes, and
        // Link is offered again under the new name.
        foreach (var renamed in before.Connections.Where(c => c.Paired is not null
                     && saved.Connections.Any(s => s.Paired?.Id == c.Paired.Id && !string.Equals(s.Name, c.Name, StringComparison.Ordinal))))
            _ = links()?.ForgetLinkAsync(renamed.Name);
        // Only the window's fields: the last view may have moved on while it was open.
        settings.Update(s => s with
        {
            Language = saved.Language, Theme = saved.Theme, Motion = saved.Motion,
            SoftwareRendering = saved.SoftwareRendering, NoGpuFound = saved.NoGpuFound, FontFace = saved.FontFace, FontSize = saved.FontSize, HcPath = saved.HcPath, CheckForUpdates = saved.CheckForUpdates,
            Chords = saved.Chords, Connections = SavedConnections(opened, saved.Connections, s.Connections),
            Sidebar = saved.Sidebar, LocalBadge = saved.LocalBadge, LocalAccent = saved.LocalAccent, LocalName = saved.LocalName,
            PastureAtStart = saved.PastureAtStart, PastureSeasons = saved.PastureSeasons,
            PastureShirt = saved.PastureShirt, PastureQuiet = saved.PastureQuiet, PastureBleat = saved.PastureBleat,
            Notifications = saved.Notifications, KeepRunning = saved.KeepRunning, DetailedLog = saved.DetailedLog,
        });
        // The log follows at once (RunLog): no restart for a detailed log.
        if (log is not null)
            log.Detailed = saved.DetailedLog == true;
        return (before.FontFace, before.FontSize) != (saved.FontFace, saved.FontSize);
    }

    /// <summary>
    /// The connections Settings saves: the window's list, less any joined computer forgotten while it was open
    /// (that computer unpaired this one: its key is gone), plus any joined while it was open, which the window
    /// never listed. Joined computers are told apart by pairing id.
    /// </summary>
    internal static List<ConnectionProfile> SavedConnections(IReadOnlyList<ConnectionProfile> opened, IReadOnlyList<ConnectionProfile> saved,
        IReadOnlyList<ConnectionProfile> now)
    {
        bool Has(IReadOnlyList<ConnectionProfile> list, string id) => list.Any(c => c.Paired?.Id == id);
        // The link mark is the store's, not the window's (a link made or taken back meanwhile stays so), and a
        // rename in the window drops it: hc's link names the computer.
        // So is being disconnected by the person (D124), which the window never shows: kept for the same connection,
        // a joined computer by its pairing id, another by its name or its command, either of which the window may change.
        ConnectionProfile Marked(ConnectionProfile c)
        {
            var current = c.Paired is { } p ? now.FirstOrDefault(n => n.Paired?.Id == p.Id)
                : now.FirstOrDefault(n => n.Paired is null && n.Name == c.Name) ?? now.FirstOrDefault(n => n.Paired is null && n.Command == c.Command);
            return current is null ? c : c with
            {
                Linked = c.Paired is null ? c.Linked : current.Linked == true && current.Name == c.Name ? true : null,
                Off = current.Off,
            };
        }
        return saved.Where(c => c.Paired is null || Has(now, c.Paired.Id)).Select(Marked)
            .Concat(now.Where(c => c.Paired is { } p && !Has(opened, p.Id) && !Has(saved, p.Id)))
            .ToList();
    }

    /// <summary>
    /// The *Agents* window on the sessions this device archived, as they are now. Folders worked in on this
    /// computer name their projects first (design 25 Q1).
    /// </summary>
    public Sessions.CompareViewModel Compare()
    {
        LearnProjectNames();
        var known = computers().Where(m => m.KnownCoreId is { Length: > 0 }).Select(m => (CoreId: m.KnownCoreId!, m.Name)).ToList();
        var entries = Sessions.HistoryArchive.ReadAll(settings.Folder, known.Select(c => c.CoreId));
        var advice = Sessions.AdviceLog.ReadAll(settings.Folder, known.Select(c => c.CoreId));
        return new Sessions.CompareViewModel(entries, known, settings.Current.ProjectNames, SaveProjectName, DateTimeOffset.Now, advice);
    }

    /// <summary>Keeps a project's name on this device; null takes it away.</summary>
    internal void SaveProjectName(string key, string? name) => settings.Update(s =>
    {
        var names = new Dictionary<string, string>(s.ProjectNames);
        if (name is null)
            names.Remove(key);
        else
            names[key] = name;
        return s with { ProjectNames = names };
    });

    /// <summary>
    /// Names the projects of the folders this computer's terminals work in, with the reporter's salt beside
    /// it (design 25 Q1): only this computer's, only the folder's last name, never over a name already kept.
    /// Kept, so a folder named once stays named after its terminals are gone.
    /// </summary>
    void LearnProjectNames()
    {
        var local = computers().FirstOrDefault(m => m.Key == Machine.LocalKey && !m.Active.IsRemote);
        if (local?.KnownCoreId is not { Length: > 0 } core)
            return;
        var windows = OperatingSystem.IsWindows();
        if (Fili.Peguwire.Agents.ProjectId.ReadSalt(Sessions.ProjectNames.LocalSaltFile(windows, Environment.GetEnvironmentVariable)) is not { } salt)
            return;
        var folders = local.Terminals.Items.Select(i => i.Terminal.Cwd)
            .Concat(local.Store.Document.Programs?.Values.Select(p => p.Cwd) ?? []);
        var learnt = Sessions.ProjectNames.Learn(core, salt, folders, windows, settings.Current.ProjectNames);
        if (learnt.Count > 0)
            settings.Update(s => s with { ProjectNames = new(s.ProjectNames.Concat(learnt.Where(l => !s.ProjectNames.ContainsKey(l.Key)))) });
    }

    /// <summary>What *Copy diagnostics* copies (docs/design/26): version, system, each computer and how it is reached, the log's end.</summary>
    public string Diagnostics(RunLog? log) => Common.Diagnostics.Build(
        computers().Select(m => new DiagnosticsComputer(m.Name, m.Connection.IsConnected,
            Common.Diagnostics.Way(m.Active.Profile?.Paired, m.Active.Profile is not null))),
        log, DateTimeOffset.Now);
}
