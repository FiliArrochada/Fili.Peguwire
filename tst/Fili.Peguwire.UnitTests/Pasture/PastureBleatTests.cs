using Fili.Peguwire.Pasture;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests;

/// <summary>The Pasture's opt-in bleat: a well-formed sound, heard only when an agent comes to need you while you are away.</summary>
[Collection(nameof(PastureLooksCollection))]
public class PastureBleatTests
{
    [Fact]
    public void The_bleat_is_a_whole_wave_file_soft_at_both_ends_and_never_clipped()
    {
        var wav = PastureBleat.Wav;

        Assert.Equal("RIFF"u8.ToArray(), wav[..4]);
        Assert.Equal("WAVE"u8.ToArray(), wav[8..12]);
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        Assert.Equal(PastureBleat.Rate, BitConverter.ToInt32(wav, 24));
        Assert.Equal((short)16, BitConverter.ToInt16(wav, 34));
        var samples = Enumerable.Range(0, (wav.Length - 44) / 2).Select(i => BitConverter.ToInt16(wav, 44 + i * 2)).ToArray();
        Assert.Equal((int)(PastureBleat.Rate * PastureBleat.Length.TotalSeconds), samples.Length);
        var peak = samples.Max(s => Math.Abs((int)s));
        Assert.InRange(peak, short.MaxValue / 5, short.MaxValue * 6 / 10); // heard, but never at full scale
        Assert.True(Math.Abs((int)samples[0]) < 200 && Math.Abs((int)samples[^1]) < 200, "it starts and ends softly, no click");
    }

    sealed class Speaker : IPastureSound
    {
        public int Played;

        public void Play(byte[] wav) => Played++;
    }

    sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    static Terminal Agent(string address, string status) =>
        TerminalDisplayRulesTests.T(address, status, reported: true);

    [Fact]
    public void It_bleats_once_when_an_agent_comes_to_need_you_while_you_are_away_and_not_too_often()
    {
        var tree = new WorkspaceTreeViewModel();
        var pasture = new PastureViewModel();
        var (speaker, clock) = (new Speaker(), new Clock());
        (pasture.Sound, pasture.Clock) = (speaker, clock);
        var rows = new Dictionary<string, TerminalItemViewModel>();
        void Show(params Terminal[] terminals)
        {
            var items = terminals.Select(t =>
            {
                if (rows.TryGetValue(t.Address, out var row))
                    row.Update(t);
                else
                    rows[t.Address] = row = new TerminalItemViewModel(t);
                return row;
            }).ToList();
            tree.Sync(WorkspaceDocument.Empty, items, null);
            pasture.Sync([(null, tree)]);
        }
        try
        {
            PastureLooks.Apply(new AppSettings { PastureBleat = true });
            pasture.Watch(null, mainActive: false); // away from Peguwire

            Show(Agent("t1", "blocked"), Agent("t2", "working")); // first seen needing you: not announced
            Assert.Equal(0, speaker.Played);

            Show(Agent("t1", "blocked"), Agent("t2", "blocked")); // came to need you
            Assert.Equal(1, speaker.Played);

            Show(Agent("t1", "working"), Agent("t2", "blocked"));
            Show(Agent("t1", "blocked"), Agent("t2", "blocked")); // again, but within ten seconds: once is enough
            Assert.Equal(1, speaker.Played);

            clock.Now += PastureBleat.Apart;
            Show(Agent("t1", "working"), Agent("t2", "blocked"));
            Show(Agent("t1", "blocked"), Agent("t2", "blocked"));
            Assert.Equal(2, speaker.Played);

            // Looking at Peguwire: silent.
            pasture.Watch(null, mainActive: true);
            clock.Now += PastureBleat.Apart;
            Show(Agent("t1", "working"), Agent("t2", "blocked"));
            Show(Agent("t1", "blocked"), Agent("t2", "blocked"));
            Assert.Equal(2, speaker.Played);

            // Quiet, or the bleat off: silent too.
            pasture.Watch(null, mainActive: false);
            foreach (var settings in new[] { new AppSettings { PastureBleat = true, PastureQuiet = true }, new AppSettings() })
            {
                PastureLooks.Apply(settings);
                clock.Now += PastureBleat.Apart;
                Show(Agent("t1", "working"), Agent("t2", "blocked"));
                Show(Agent("t1", "blocked"), Agent("t2", "blocked"));
            }
            Assert.Equal(2, speaker.Played);
        }
        finally
        {
            PastureLooks.Apply(new AppSettings());
        }
    }

    [Fact]
    public void Quiet_and_the_bleat_are_off_until_chosen_and_kept_when_saved()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings(), saved.Add, mac: false);
        Assert.False(vm.PastureQuiet);
        Assert.False(vm.PastureBleat);

        (vm.PastureQuiet, vm.PastureBleat) = (true, true);
        vm.SaveCommand.Execute(null);

        Assert.Equal((true, true), (Assert.Single(saved).PastureQuiet, saved[0].PastureBleat));
    }
}

/// <summary>Tests that set the Pasture's looks (a static) run one at a time.</summary>
[CollectionDefinition(nameof(PastureLooksCollection), DisableParallelization = true)]
public sealed class PastureLooksCollection;
