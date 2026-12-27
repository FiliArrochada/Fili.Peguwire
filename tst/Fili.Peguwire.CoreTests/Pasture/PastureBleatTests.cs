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

    [Fact]
    public void Its_header_says_16_bit_mono_PCM_at_its_rate_and_the_data_that_follows()
    {
        var wav = PastureBleat.Make(); // fresh, not the copy Wav keeps

        Assert.Equal(PastureBleat.Wav, wav);
        Assert.Equal("fmt "u8.ToArray(), wav[12..16]);
        Assert.Equal(16, BitConverter.ToInt32(wav, 16)); // the format chunk's size
        Assert.Equal((short)1, BitConverter.ToInt16(wav, 20)); // PCM
        Assert.Equal((short)1, BitConverter.ToInt16(wav, 22)); // mono
        Assert.Equal(PastureBleat.Rate * 2, BitConverter.ToInt32(wav, 28)); // bytes a second
        Assert.Equal((short)2, BitConverter.ToInt16(wav, 32)); // bytes a sample
        Assert.Equal("data"u8.ToArray(), wav[36..40]);
        Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));
    }

    [Fact]
    public void It_sounds_at_a_sheeps_pitch_and_comes_in_quickly()
    {
        var wav = PastureBleat.Make();
        var samples = Enumerable.Range(0, (wav.Length - 44) / 2).Select(i => (double)BitConverter.ToInt16(wav, 44 + i * 2)).ToArray();

        // The strongest repeat (autocorrelation) is one period of the voice: 290–400 Hz, a bleat, not a whistle or a growl.
        foreach (var seconds in new[] { 0.1, 0.3, 0.5 })
        {
            var start = (int)(seconds * PastureBleat.Rate);
            var lag = Enumerable.Range(40, 80).MaxBy(l => Enumerable.Range(start, 1024).Sum(i => samples[i] * samples[i + l]));
            Assert.InRange(PastureBleat.Rate / (double)lag, 290, 400);
        }

        // In within 40 ms: the first 5 ms are much softer than the next 50.
        double Loudest(double from, double to) => samples[(int)(from * PastureBleat.Rate)..(int)(to * PastureBleat.Rate)].Max(Math.Abs);
        Assert.True(Loudest(0, 0.005) * 3 < Loudest(0.05, 0.1), "it comes in, not on at once");
        Assert.True(Loudest(0.6, 0.65) * 2 < Loudest(0.3, 0.35), "it fades out over its last quarter second");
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
