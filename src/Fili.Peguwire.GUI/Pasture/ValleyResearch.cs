using Fili.Peguwire.Connection;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

internal enum ValleyActivity { Unknown, Working, Question, Permission, Idle, Error, Blocked, Done, Ended }

internal readonly record struct ValleySessionKey(Machine Machine, string? Core, string Address, long Created, string? AgentSession)
{
    public static ValleySessionKey Of(Machine owner, TerminalItemViewModel item) =>
        new(owner, owner.KnownCoreId, item.Address, item.Terminal.CreatedMs, item.Agent?.Session);
}

internal sealed record ValleySession(ValleySessionKey Key, string Name, string? WorkspaceId, string Workspace,
    string? Agent, string? Folder, string? Preview, ValleyActivity Activity, bool OnMap, bool Live, DateTimeOffset Seen,
    TerminalItemViewModel? Target, TerminalDisplayState State)
{
    public string Location => $"{Key.Machine.Name} / {Workspace}";
    public string Caption => $"{Location} · {Name} · {Key.Address}";
    public bool NeedsAttention => Live && Activity is ValleyActivity.Question or ValleyActivity.Permission
        or ValleyActivity.Error or ValleyActivity.Blocked;

    public bool Matches(string query) => query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .All(word => new[] { Name, Key.Machine.Name, Workspace, Key.Address, Agent, Key.AgentSession, Folder }
            .Any(field => field?.Contains(word, StringComparison.OrdinalIgnoreCase) == true));

    public static ValleyActivity ActivityOf(TerminalItemViewModel item) =>
        item.IsEnded ? ValleyActivity.Ended : (item.Terminal.Status?.State, item.Terminal.Status?.Kind) switch
        {
            ("error", _) => ValleyActivity.Error,
            ("blocked", "question") => ValleyActivity.Question,
            ("blocked", "permission") => ValleyActivity.Permission,
            ("blocked", _) => ValleyActivity.Blocked,
            _ => item.State switch
            {
                TerminalDisplayState.Working => ValleyActivity.Working,
                TerminalDisplayState.Idle => ValleyActivity.Idle,
                TerminalDisplayState.Done => ValleyActivity.Done,
                _ => ValleyActivity.Unknown,
            },
        };

    public static ValleySession Observe(Machine owner, TerminalItemViewModel item, DateTimeOffset now)
    {
        var document = owner.Store.Document;
        var workspace = WorkspaceTreeViewModel.MembershipOf(item, document);
        return new(ValleySessionKey.Of(owner, item), item.DisplayName ?? item.Title, workspace,
            workspace is not null ? document.Find(workspace)?.Name ?? Tr.Workspaces_None : Tr.Workspaces_None,
            item.Agent?.Agent ?? item.Terminal.Status?.App, item.Terminal.Cwd, item.Terminal.Status?.Message,
            ActivityOf(item), !item.IsEnded && (PastureViewModel.IsSheep(item) || item.Agent is not null),
            true, now, item.Terminal.IsLive ? item : null, item.State);
    }
}

internal sealed class ValleyResearch
{
    readonly Dictionary<Machine, IReadOnlyList<ValleySession>> _last = [];
    Dictionary<ValleySessionKey, ValleySession> _byKey = [];
    public IReadOnlyList<ValleySession> Sessions { get; private set; } = [];
    public ValleySession? Find(ValleySessionKey key) => _byKey.GetValueOrDefault(key);

    public void Sync(IReadOnlyList<ValleyFarm> farms, IReadOnlyList<TerminalItemViewModel> items, DateTimeOffset now)
    {
        foreach (var removed in _last.Keys.Except(farms.Select(f => f.Machine)).ToArray())
            _last.Remove(removed);
        var byOwner = items.Where(i => i.Owner is not null).ToLookup(i => i.Owner!);
        foreach (var farm in farms.Where(f => f.IsLive))
            _last[farm.Machine] = [.. byOwner[farm.Machine].Select(i => ValleySession.Observe(farm.Machine, i, now))];
        Sessions = [.. farms.SelectMany(f => (_last.GetValueOrDefault(f.Machine) ?? []).Select(s =>
            f.IsLive ? s : s with { Live = false, Target = null }))];
        _byKey = Sessions.ToDictionary(s => s.Key);
    }
}
