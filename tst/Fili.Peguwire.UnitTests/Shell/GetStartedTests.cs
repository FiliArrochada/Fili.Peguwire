using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>The *Get started* card (design 19 §4 A): steps ticked by doing them, kept per device, across runs.</summary>
public sealed class GetStartedTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-start-").FullName;

    string File => Path.Combine(_dir, "settings.json");

    /// <summary>A run of the app: the settings read again from the file, as a new start would.</summary>
    GetStartedViewModel Run(bool computer = true) =>
        new(new SettingsStore(File), () => Task.CompletedTask, () => { }, computer ? () => { } : null);

    static string[] Done(GetStartedViewModel card) => card.Steps.Where(s => s.Done).Select(s => s.Word).ToArray();

    [Fact]
    public void Each_step_is_ticked_by_doing_it_and_the_card_goes_once_all_are()
    {
        var first = Run();
        Assert.True(first.Shows);
        Assert.Equal([GetStartedViewModel.Terminal, GetStartedViewModel.Reopen, GetStartedViewModel.Agent, GetStartedViewModel.Phone],
            first.Steps.Select(s => s.Word));

        first.Seen([]);
        Assert.Empty(Done(first));
        Assert.True(first.Steps[0].HasAction);
        first.Seen([("a", true, false)]);
        Assert.Equal([GetStartedViewModel.Terminal], Done(first));
        Assert.False(first.Steps[0].HasAction); // done: its button goes
        first.Seen([("a", true, false)]); // still the same run: closing and opening again is what step 2 asks
        Assert.Equal([GetStartedViewModel.Terminal], Done(first));

        var second = Run();
        second.Seen([("a", true, false)]);
        Assert.Equal([GetStartedViewModel.Terminal, GetStartedViewModel.Reopen], Done(second));

        second.Seen([("a", true, false), ("b", true, true)]);
        second.Paired();
        Assert.Equal(4, Done(second).Length);
        Assert.False(second.Shows);
        Assert.False(Run().Shows); // never again on this device
    }

    [Fact]
    public void A_terminal_gone_by_the_next_start_gives_way_to_one_running_then()
    {
        Run().Seen([("a", true, false)]);

        var second = Run();
        second.Seen([("a", false, false), ("b", true, false)]); // a ended: it proves nothing
        Assert.Equal([GetStartedViewModel.Terminal], Done(second));
        second.Seen([("b", true, false)]);
        Assert.Equal([GetStartedViewModel.Terminal], Done(second)); // b was chosen this run

        var third = Run();
        third.Seen([("b", true, false)]);
        Assert.Contains(GetStartedViewModel.Reopen, Done(third));
    }

    [Fact]
    public void A_terminal_on_a_computer_that_lists_its_terminals_later_still_ticks_step_2()
    {
        Run().Seen([("remote", true, false)]);

        // Restarted: this computer's terminals come first, the other computer's a moment later.
        var second = Run();
        second.Seen([("local", true, false)]);
        Assert.DoesNotContain(GetStartedViewModel.Reopen, Done(second));
        second.Seen([("local", true, false), ("remote", true, false)]);
        Assert.Contains(GetStartedViewModel.Reopen, Done(second));
    }

    [Fact]
    public void Put_away_it_stays_away_until_the_palette_brings_it_back_and_a_phone_has_no_pairing_step()
    {
        var card = Run(computer: false);
        Assert.Equal(3, card.Steps.Count);
        card.HideCommand.Execute(null);
        Assert.False(card.Shows);
        Assert.False(Run(computer: false).Shows);

        card.Bring();
        Assert.True(card.Shows);
        Assert.True(Run(computer: false).Shows);
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
