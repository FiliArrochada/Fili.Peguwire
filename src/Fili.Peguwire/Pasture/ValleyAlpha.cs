using Fili.Peguwire.Connection;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Pasture;

/// <summary>The desktop demo is running: the Pasture's reader also shows its sample session.</summary>
public sealed record ValleyAlpha(bool Demo);

internal sealed class ValleyFarm(Machine machine)
{
    public Machine Machine { get; } = machine;
    public bool IsLive { get; private set; }
    public DateTimeOffset? LastSeen { get; private set; }
    public IReadOnlyList<PaddockViewModel> Fields { get; private set; } = [];
    public IReadOnlyList<ValleyFieldReport> Reports { get; private set; } = [];

    /// <summary>The work on its field (design 40): the board's queue, while the farm is live and has a flock; else none.</summary>
    public IReadOnlyList<WorkLane> Work { get; private set; } = [];

    public void Observe(bool live, DateTimeOffset now, IEnumerable<PaddockViewModel> fields, Workspaces.BoardDocument? board = null)
    {
        IsLive = live;
        if (!live)
        {
            Work = [];
            return;
        }
        LastSeen = now;
        Fields = fields.ToList();
        Reports = Fields.Select(p => new ValleyFieldReport(p, p.Name,
            p.Sheep.Select(s => new ValleySheepReport(s.DisplayName, s.Item.StateText, s.Item.RateLimitedText,
                ValleySessionKey.Of(Machine, s.Item), s.Spot)).ToList())).ToList();
        var items = Machine.Terminals.Items.ToList();
        Work = board is null ? [] : PastureWork.Shown(board, Fields.Any(p => p.HasSheep), who => PastureWork.NameIn(items, who));
    }

    public static bool HasLiveSnapshot(Machine machine) =>
        machine.Connection.IsConnected && machine.Supervisor.Current is { IsConnected: true } &&
        machine.Terminals.HasSnapshot(machine.Supervisor.Mirror);
}

internal sealed record ValleyFieldReport(PaddockViewModel Field, string Name, IReadOnlyList<ValleySheepReport> Sheep);
internal sealed record ValleySheepReport(string Name, string State, string Limit, ValleySessionKey Key, int Spot);

internal sealed class ValleyState(Func<Machine, bool> live, bool demo = false)
{
    readonly Dictionary<Machine, ValleyFarm> _farms = [];

    public IReadOnlyList<ValleyFarm> Farms { get; private set; } = [];
    public IReadOnlyList<TerminalItemViewModel> Waiting { get; private set; } = [];
    public event Action? Changed;
    public bool Demo { get; } = demo;
    public ValleyResearch Research { get; } = new();

    public bool CanOpen(Machine owner) => _farms.ContainsKey(owner) && live(owner);

    /// <param name="boards">Each computer's board as last read, for the work on its field (design 40); null: none.</param>
    public void Sync(IEnumerable<Machine> machines, IEnumerable<TerminalItemViewModel> items,
        IEnumerable<PaddockViewModel> fields, DateTimeOffset now, Func<Machine, Workspaces.BoardDocument?>? boards = null)
    {
        var current = machines.ToList();
        foreach (var removed in _farms.Keys.Except(current).ToArray())
            _farms.Remove(removed);
        foreach (var machine in current)
        {
            if (!_farms.TryGetValue(machine, out var farm))
                _farms[machine] = farm = new(machine);
            farm.Observe(live(machine), now, fields.Where(p => p.Owner == machine), boards?.Invoke(machine));
        }
        Farms = [.. current.Select(m => _farms[m])];
        Waiting = [.. NeedsYouOrder.LongestWaitFirst(items.Where(i =>
            i.Owner is { } owner && _farms.TryGetValue(owner, out var farm) && farm.IsLive &&
            (PastureViewModel.IsSheep(i) || i.Agent is not null) && i.Agent?.IsRateLimited(now) != true))];
        Research.Sync(Farms, items.ToArray(), now);
        Changed?.Invoke();
    }
}
