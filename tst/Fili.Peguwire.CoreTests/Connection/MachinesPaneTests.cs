using Fili.Peguwire.Connection;
using HerdrNet.Model;
using Microsoft.Extensions.Logging.Abstractions;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>The sidebar's Machines pane on its own, as <c>MainViewModel</c> composes it (D99, design/patterns.md P1).</summary>
[Collection("LanguageSwitch")]
public class MachinesPaneTests
{
    static MachineView Machine(string name, string state, string id) => new() { Name = name, Target = $"me@{name}", Id = id, State = state };

    static (MachinesViewModel Machines, MachinesPaneViewModel Pane) Pane()
    {
        var machines = new MachinesViewModel(new TestMachines { Machines = [] }, new InlineDispatcher(), NullLogger.Instance);
        machines.Apply([Machine("box-m", MachineStates.Unreachable, "core-b"), Machine("other", MachineStates.Unreachable, "core-c")]);
        return (machines, new MachinesPaneViewModel(machines));
    }

    [Fact]
    public void A_core_machine_that_is_also_an_away_computer_is_left_to_that_computer()
    {
        var (_, pane) = Pane();

        pane.SyncAway([], ["core-b"]);
        Assert.Equal(["other"], pane.PaneMachines.Select(m => m.Name));
        Assert.Equal(Fmt(Tr.Machines_HeaderDown, 1), pane.MachinesPaneHeader);
        Assert.True(pane.ShowsMachinesPane);

        pane.SyncAway([], []); // that computer connected again: its core's machine is listed again
        Assert.Equal(["box-m", "other"], pane.PaneMachines.Select(m => m.Name));
        Assert.Equal(Fmt(Tr.Machines_HeaderDown, 2), pane.MachinesPaneHeader);
        Assert.False(pane.HasAwayComputers);
    }

    [Fact]
    public void The_lines_not_connected_start_hidden_behind_the_toggle_and_a_connected_one_always_shows()
    {
        var (machines, pane) = Pane();
        pane.SyncAway([], []);

        Assert.False(pane.ShowsDown);                                       // hidden at every start (C14)
        Assert.Empty(pane.ShownMachines);
        Assert.Equal(["box-m", "other"], pane.PaneMachines.Select(m => m.Name)); // still listed, still counted
        Assert.Equal(Fmt(Tr.Machines_HeaderDown, 2), pane.MachinesPaneHeader);
        Assert.True(pane.HasDown);
        Assert.Equal(Tr.Machines_ShowDown, pane.DownToggleName);

        var told = new List<string?>();
        pane.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        pane.ToggleDownCommand.Execute(null);
        Assert.Equal(["box-m", "other"], pane.ShownMachines.Select(m => m.Name));
        Assert.Equal(Tr.Machines_HideDown, pane.DownToggleName);
        Assert.Contains(nameof(MachinesPaneViewModel.DownToggleName), told);

        pane.ToggleDownCommand.Execute(null);
        Assert.Empty(pane.ShownMachines);

        machines.Apply([Machine("box-m", MachineStates.Connected, "core-b"), Machine("other", MachineStates.Unreachable, "core-c")]);
        pane.SyncAway([], []);
        Assert.Equal(["box-m"], pane.ShownMachines.Select(m => m.Name));    // connected: shown while the rest hide
        Assert.True(pane.HasDown);

        machines.Apply([Machine("box-m", MachineStates.Connected, "core-b"), Machine("other", MachineStates.Connected, "core-c")]);
        pane.SyncAway([], []);
        Assert.False(pane.HasDown);                                         // nothing to show: no (i) button
        Assert.Equal(["box-m", "other"], pane.ShownMachines.Select(m => m.Name));
    }

    [Fact]
    public void The_heading_is_told_again_when_the_cores_machines_change()
    {
        var (machines, pane) = Pane();
        pane.SyncAway([], []);
        var told = new List<string?>();
        pane.PropertyChanged += (_, e) => told.Add(e.PropertyName);

        machines.Apply([Machine("box-m", MachineStates.Connected, "core-b"), Machine("other", MachineStates.Unreachable, "core-c")]);

        Assert.Contains(nameof(MachinesPaneViewModel.MachinesPaneHeader), told);
        Assert.Contains(nameof(MachinesPaneViewModel.ShowsMachinesPane), told);
        Assert.Equal(Fmt(Tr.Machines_HeaderDown, 1), pane.MachinesPaneHeader);
    }
}
