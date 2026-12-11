using Fili.Peguwire.Connection;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Pasture;

/// <summary>Opt-in desktop playtest; no setting is written by turning it on.</summary>
public sealed record ValleyAlpha(bool Demo, bool Research = false, bool Cutaway = false);

internal sealed class ValleyFarm(Machine machine)
{
    public Machine Machine { get; } = machine;
    public bool IsLive { get; private set; }
    public DateTimeOffset? LastSeen { get; private set; }
    public IReadOnlyList<PaddockViewModel> Fields { get; private set; } = [];
    public IReadOnlyList<ValleyFieldReport> Reports { get; private set; } = [];

    public void Observe(bool live, DateTimeOffset now, IEnumerable<PaddockViewModel> fields)
    {
        IsLive = live;
        if (!live)
            return;
        LastSeen = now;
        Fields = [.. fields];
        Reports = [.. Fields.Select(p => new ValleyFieldReport(p, p.Name,
            [.. p.Sheep.Select(s => new ValleySheepReport(s.DisplayName, s.Item.StateText, s.Item.RateLimitedText,
                ValleySessionKey.Of(Machine, s.Item), s.Spot))]))];
    }

    public static bool HasLiveSnapshot(Machine machine) =>
        machine.Connection.IsConnected && machine.Supervisor.Current is { IsConnected: true } &&
        machine.Terminals.HasSnapshot(machine.Supervisor.Mirror);
}

internal sealed record ValleyFieldReport(PaddockViewModel Field, string Name, IReadOnlyList<ValleySheepReport> Sheep);
internal sealed record ValleySheepReport(string Name, string State, string Limit, ValleySessionKey Key, int Spot);

internal sealed class ValleyState(Func<Machine, bool> live, bool demo = false, bool research = false, bool cutaway = false)
{
    readonly Dictionary<Machine, ValleyFarm> _farms = [];

    public IReadOnlyList<ValleyFarm> Farms { get; private set; } = [];
    public IReadOnlyList<TerminalItemViewModel> Waiting { get; private set; } = [];
    public event Action? Changed;
    public bool Demo { get; } = demo;
    public bool Cutaway { get; } = cutaway;
    public ValleyResearch? Research { get; } = research || cutaway ? new() : null;

    public bool CanOpen(Machine owner) => _farms.ContainsKey(owner) && live(owner);

    public void Sync(IEnumerable<Machine> machines, IEnumerable<TerminalItemViewModel> items,
        IEnumerable<PaddockViewModel> fields, DateTimeOffset now)
    {
        var current = machines.ToList();
        foreach (var removed in _farms.Keys.Except(current).ToArray())
            _farms.Remove(removed);
        foreach (var machine in current)
        {
            if (!_farms.TryGetValue(machine, out var farm))
                _farms[machine] = farm = new(machine);
            farm.Observe(live(machine), now, fields.Where(p => p.Owner == machine));
        }
        Farms = [.. current.Select(m => _farms[m])];
        Waiting = [.. NeedsYouOrder.LongestWaitFirst(items.Where(i =>
            i.Owner is { } owner && _farms.TryGetValue(owner, out var farm) && farm.IsLive &&
            (PastureViewModel.IsSheep(i) || i.Agent is not null) && i.Agent?.IsRateLimited(now) != true))];
        Research?.Sync(Farms, items.ToArray(), now);
        Changed?.Invoke();
    }
}
