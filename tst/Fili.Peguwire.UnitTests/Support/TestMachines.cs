using Fili.Peguwire.Connection;
using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The computers a core can reach (<see cref="IMachineSource"/>), as a test sets them: by default it lists
/// none and every dial fails, as a machine with no route does. Dials are recorded.
/// </summary>
sealed class TestMachines : IMachineSource
{
    /// <summary>What a listing gives; null: the core cannot list.</summary>
    public IReadOnlyList<MachineView>? Machines { get; set; }

    /// <summary>Every machine dialled, in order.</summary>
    public List<string> Dialled { get; } = [];

    /// <summary>A dial connects, and gives the machine connected (unless <see cref="DialResult"/> says otherwise).</summary>
    public bool Connects { get; set; }

    /// <summary>What a dial gives; null: as <see cref="Connects"/> says.</summary>
    public MachineView? DialResult { get; set; }

    public Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default) => Task.FromResult(Machines);

    public Task<MachineView> ConnectAsync(string machine, CancellationToken cancellationToken = default)
    {
        Dialled.Add(machine);
        return DialResult is { } result ? Task.FromResult(result)
            : Connects ? Task.FromResult(new MachineView { Name = machine, State = MachineStates.Connected })
            : Task.FromException<MachineView>(new HerdrConnectionException("ssh: no route to host"));
    }
}
