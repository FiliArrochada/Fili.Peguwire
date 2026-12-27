using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;
using static Fili.Peguwire.UnitTests.TerminalDisplayRulesTests;

namespace Fili.Peguwire.UnitTests;

public class ChordMapTests
{
    [Fact]
    public void Defaults_are_the_documented_chords()
    {
        var map = new ChordMap(new Dictionary<string, string>(), mac: false);

        Assert.Equal(ChordMap.Palette, map.Find(ChordKey.P, ChordModifiers.Control | ChordModifiers.Shift));
        Assert.Null(map.Find(ChordKey.Tab, ChordModifiers.Control)); // no tabs: Ctrl+Tab is the program's
        Assert.Equal(ChordMap.Copy, map.Find(ChordKey.C, ChordModifiers.Control | ChordModifiers.Shift));
        Assert.Equal(ChordMap.Paste, map.Find(ChordKey.V, ChordModifiers.Control | ChordModifiers.Shift));
        Assert.Null(map.Find(ChordKey.C, ChordModifiers.Control)); // Ctrl+C is the program's
        Assert.Equal("Ctrl+Shift+T", map.Gesture(ChordMap.NewTerminal));
    }

    [Fact]
    public void The_companion_s_chords_are_listed_in_settings_only_where_the_companion_is_on()
    {
        var map = new ChordMap(new Dictionary<string, string>(), mac: false);
        Assert.Equal(ChordMap.Companion, map.Find(ChordKey.K, ChordModifiers.Control | ChordModifiers.Shift));
        Assert.Equal(ChordMap.CompanionStop, map.Find(ChordKey.OemPeriod, ChordModifiers.Control | ChordModifiers.Shift));

        string[] companion = [ChordMap.Companion, ChordMap.CompanionStop];
        Assert.DoesNotContain(new SettingsViewModel(new AppSettings(), _ => { }, mac: false).Chords, r => companion.Contains(r.Id));
        Assert.Equal(2, new SettingsViewModel(new AppSettings(), _ => { }, mac: false, companion: true).Chords.Count(r => companion.Contains(r.Id)));
    }

    [Fact]
    public void Settings_saved_without_the_companion_keep_its_chords_and_give_none_of_them_away()
    {
        var stored = new AppSettings { Chords = new Dictionary<string, string> { [ChordMap.Companion] = "Ctrl+Alt+J" } };
        var vm = new SettingsViewModel(stored, _ => { }, mac: false);

        Assert.Equal("Ctrl+Alt+J", vm.Build()!.Chords[ChordMap.Companion]); // not dropped by a run that hides it

        var palette = vm.Chords.Single(r => r.Id == ChordMap.Palette);
        foreach (var chord in (string[])["Ctrl+Alt+J", "Ctrl+Shift+OemPeriod"]) // its stored chord, and the stop's default
        {
            palette.Text = chord;
            Assert.Null(vm.Build());
            Assert.Contains(ChordMap.Actions.Single(a => a.Id == (chord == "Ctrl+Alt+J" ? ChordMap.Companion : ChordMap.CompanionStop)).Title, palette.Error);
        }
    }

    [Fact]
    public void An_override_moves_an_action_and_frees_its_default()
    {
        var map = new ChordMap(new Dictionary<string, string> { [ChordMap.Palette] = "Ctrl+Alt+K" }, mac: false);

        Assert.Equal(ChordMap.Palette, map.Find(ChordKey.K, ChordModifiers.Control | ChordModifiers.Alt));
        Assert.Null(map.Find(ChordKey.P, ChordModifiers.Control | ChordModifiers.Shift));
        Assert.Equal("Ctrl+Alt+K", map.Gesture(ChordMap.Palette));
    }

    [Fact]
    public void A_saved_shortcut_for_the_gone_tab_actions_is_ignored()
    {
        var map = new ChordMap(new Dictionary<string, string> { ["nextTab"] = "Ctrl+Alt+T", ["previousTab"] = "Ctrl+Alt+Y" }, mac: false);

        Assert.Null(map.Find(ChordKey.T, ChordModifiers.Control | ChordModifiers.Alt));
        Assert.Equal(ChordMap.Palette, map.Find(ChordKey.P, ChordModifiers.Control | ChordModifiers.Shift));
    }

    [Fact]
    public void An_empty_override_turns_the_action_off()
    {
        var map = new ChordMap(new Dictionary<string, string> { [ChordMap.Copy] = "" }, mac: false);

        Assert.Null(map.Find(ChordKey.C, ChordModifiers.Control | ChordModifiers.Shift));
        Assert.Null(map.Gesture(ChordMap.Copy));
    }

    [Theory]
    [InlineData("Shift+P")] // typing
    [InlineData("P")]
    [InlineData("not a key")]
    public void A_bad_override_keeps_the_default(string text)
    {
        var map = new ChordMap(new Dictionary<string, string> { [ChordMap.Palette] = text }, mac: false);

        Assert.Equal(ChordMap.Palette, map.Find(ChordKey.P, ChordModifiers.Control | ChordModifiers.Shift));
    }

    [Fact]
    public void Two_actions_on_one_gesture_the_first_keeps_it()
    {
        var map = new ChordMap(new Dictionary<string, string> { [ChordMap.Paste] = "Ctrl+Shift+P" }, mac: false);

        Assert.Equal(ChordMap.Palette, map.Find(ChordKey.P, ChordModifiers.Control | ChordModifiers.Shift));
        Assert.Null(map.Gesture(ChordMap.Paste));
    }

    [Fact]
    public void Validate_needs_Ctrl_or_Alt()
    {
        Assert.NotNull(ChordMap.Validate("Alt+F2", out _, mac: false));
        Assert.Null(ChordMap.Validate("Shift+F2", out var error, mac: false));
        Assert.Contains("Ctrl or Alt", error);
        Assert.Null(ChordMap.Validate("Meta+K", out _, mac: false)); // the Windows key is the OS's
    }

    [Fact]
    public void On_macOS_shortcuts_use_Cmd_and_Ctrl_C_stays_the_programs()
    {
        var map = new ChordMap(new Dictionary<string, string>(), mac: true);

        Assert.Equal(ChordMap.Palette, map.Find(ChordKey.P, ChordModifiers.Meta | ChordModifiers.Shift));
        Assert.Equal(ChordMap.Copy, map.Find(ChordKey.C, ChordModifiers.Meta));
        Assert.Equal(ChordMap.Paste, map.Find(ChordKey.V, ChordModifiers.Meta));
        Assert.Null(map.Find(ChordKey.C, ChordModifiers.Control));
        Assert.Null(map.Find(ChordKey.P, ChordModifiers.Control | ChordModifiers.Shift));
        Assert.Equal("Cmd+Shift+P", map.Gesture(ChordMap.Palette));
    }

    [Fact]
    public void A_shortcut_is_shown_with_the_keycaps_character_and_stored_by_its_key_name()
    {
        var map = new ChordMap(new Dictionary<string, string>(), mac: false);

        Assert.Equal("Alt+Shift+=", map.Gesture(ChordMap.SplitRight));
        Assert.Equal("Alt+Shift+-", map.Gesture(ChordMap.SplitDown));
        Assert.Equal("Ctrl+Shift+.", map.Gesture(ChordMap.CompanionStop));
        Assert.Equal("Ctrl+Alt+1", ChordMap.Shown(Chord.Parse("Ctrl+Alt+D1")));
        Assert.Equal("Ctrl+PageDown", map.Gesture(ChordMap.NextPaneTab));
        Assert.Equal("Alt+Shift+OemPlus", ChordMap.Format(map.KeyOf(ChordMap.SplitRight)!.Value));
    }

    [Fact]
    public void Every_action_has_its_documented_default_on_each_platform()
    {
        // The guide lists these; a person's muscle memory depends on them not moving.
        var expected = new Dictionary<string, (string Other, string Mac)>
        {
            [ChordMap.Palette] = ("Ctrl+Shift+P", "Cmd+Shift+P"),
            [ChordMap.NewTerminal] = ("Ctrl+Shift+T", "Cmd+Shift+T"),
            [ChordMap.FocusLeft] = ("Ctrl+Shift+Left", "Cmd+Shift+Left"),
            [ChordMap.FocusRight] = ("Ctrl+Shift+Right", "Cmd+Shift+Right"),
            [ChordMap.FocusUp] = ("Ctrl+Shift+Up", "Cmd+Shift+Up"),
            [ChordMap.FocusDown] = ("Ctrl+Shift+Down", "Cmd+Shift+Down"),
            [ChordMap.NextNeedsYou] = ("Ctrl+Shift+N", "Cmd+Shift+N"),
            [ChordMap.MarkRead] = ("Ctrl+Shift+R", "Cmd+Shift+R"),
            [ChordMap.Copy] = ("Ctrl+Shift+C", "Cmd+C"),
            [ChordMap.Paste] = ("Ctrl+Shift+V", "Cmd+V"),
            [ChordMap.SplitRight] = ("Alt+Shift+OemPlus", "Cmd+D"),
            [ChordMap.SplitDown] = ("Alt+Shift+OemMinus", "Cmd+Shift+D"),
            [ChordMap.ClosePane] = ("Ctrl+Shift+W", "Cmd+Shift+W"),
            [ChordMap.NextPaneTab] = ("Ctrl+PageDown", "Cmd+Shift+OemCloseBrackets"),
            [ChordMap.PreviousPaneTab] = ("Ctrl+PageUp", "Cmd+Shift+OemOpenBrackets"),
            [ChordMap.FocusSidebar] = ("Ctrl+Shift+E", "Cmd+Shift+E"),
            [ChordMap.Pasture] = ("Ctrl+Shift+H", "Cmd+Shift+H"),
            [ChordMap.Companion] = ("Ctrl+Shift+K", "Cmd+Shift+K"),
            [ChordMap.CompanionStop] = ("Ctrl+Shift+OemPeriod", "Cmd+Shift+OemPeriod"),
            [ChordMap.CompanionTalk] = ("Ctrl+Shift+M", "Cmd+Shift+M"),
        };
        var other = new ChordMap(new Dictionary<string, string>(), mac: false);
        var mac = new ChordMap(new Dictionary<string, string>(), mac: true);

        Assert.Equal(expected.Keys.Order(), ChordMap.Actions.Select(a => a.Id).Order());
        foreach (var (id, (otherText, macText)) in expected)
        {
            Assert.Equal(Chord.Parse(otherText), other.KeyOf(id)); // as parsed: OemOpenBrackets and Oem4 are one key
            Assert.Equal(Chord.Parse(macText), mac.KeyOf(id));
        }
    }

    [Fact]
    public void Each_refusal_says_why_in_the_platforms_words()
    {
        Assert.Null(ChordMap.Validate("Ctrl+Shift+NoSuchKey", out var error, mac: false));
        Assert.Equal(Fmt(Tr.Chord_NotAShortcut, "Ctrl"), error);
        Assert.Null(ChordMap.Validate("Ctrl+Shift+NoSuchKey", out error, mac: true));
        Assert.Equal(Fmt(Tr.Chord_NotAShortcut, "Cmd"), error);

        Assert.Null(ChordMap.Validate("Ctrl+Shift", out error, mac: false));
        Assert.Equal(Tr.Chord_NeedsKey, error);

        Assert.Null(ChordMap.Validate("Shift+K", out error, mac: true));
        Assert.Equal(Tr.Chord_NeedsModifierMac, error);
        Assert.Null(ChordMap.Validate("Shift+K", out error, mac: false));
        Assert.Equal(Tr.Chord_NeedsModifier, error);

        Assert.NotNull(ChordMap.Validate(" Ctrl+K ", out error, mac: false));
        Assert.Null(error);
    }

    [Fact]
    public void The_command_key_is_Cmd_on_macOS_and_Meta_elsewhere()
    {
        var gesture = new Chord(ChordKey.K, ChordModifiers.Meta | ChordModifiers.Control | ChordModifiers.Alt | ChordModifiers.Shift);
        Assert.Equal("Ctrl+Meta+Alt+Shift+K", ChordMap.Format(gesture, mac: false));
        Assert.Equal("Ctrl+Cmd+Alt+Shift+K", ChordMap.Format(gesture, mac: true));
        Assert.True(ChordMap.HasCommandModifier(ChordModifiers.Meta, mac: true));
        Assert.False(ChordMap.HasCommandModifier(ChordModifiers.Meta | ChordModifiers.Shift, mac: false));
    }

    [Theory]
    [InlineData(ChordKey.D0, "0")]
    [InlineData(ChordKey.D9, "9")]
    [InlineData(ChordKey.OemComma, ",")]
    [InlineData(ChordKey.OemOpenBrackets, "[")]
    [InlineData(ChordKey.OemCloseBrackets, "]")]
    [InlineData(ChordKey.OemSemicolon, ";")]
    [InlineData(ChordKey.OemQuotes, "'")]
    [InlineData(ChordKey.OemQuestion, "/")]
    [InlineData(ChordKey.OemPipe, "\\")]
    [InlineData(ChordKey.OemBackslash, "\\")]
    [InlineData(ChordKey.OemTilde, "`")]
    [InlineData(ChordKey.NumPad9, "NumPad9")] // past the digit row: its own name
    [InlineData(ChordKey.F2, "F2")]
    public void Each_punctuation_key_is_shown_as_its_keycap(ChordKey key, string cap) =>
        Assert.Equal("Ctrl+" + cap, ChordMap.Shown(new Chord(key, ChordModifiers.Control), mac: false));

    [Fact]
    public void On_macOS_Cmd_counts_and_round_trips()
    {
        var gesture = ChordMap.Validate("Cmd+Alt+K", out _, mac: true);

        Assert.NotNull(gesture);
        Assert.Equal("Cmd+Alt+K", ChordMap.Format(gesture.Value, mac: true));
        Assert.Equal(gesture, ChordMap.Validate(ChordMap.Format(gesture.Value, mac: true), out _, mac: true));
    }

    [Fact]
    public void On_macOS_the_settings_store_only_what_differs_from_the_Mac_defaults()
    {
        var saved = new List<AppSettings>();
        var vm = new SettingsViewModel(new AppSettings(), saved.Add, mac: true);
        Assert.Equal("Cmd+C", vm.Chords.Single(c => c.Id == ChordMap.Copy).Text);

        vm.Chords.Single(c => c.Id == ChordMap.Palette).Text = "Cmd+K";
        vm.SaveCommand.Execute(null);

        Assert.Equal(new Dictionary<string, string> { [ChordMap.Palette] = "Cmd+K" }, Assert.Single(saved).Chords);
    }
}

public class SettingsViewModelTests
{
    static SettingsViewModel Open(AppSettings? settings = null, List<AppSettings>? saved = null) =>
        new(settings ?? new AppSettings(), s => saved?.Add(s), mac: false);

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, false, false)]
    public void The_motion_note_names_the_setting_this_system_has_or_says_none_is_read(bool windows, bool linux, bool android)
    {
        var note = SettingsViewModel.MotionNoteFor(windows, linux, android);
        var follows = windows ? Tr.Settings_MotionFollowsWindows : linux ? Tr.Settings_MotionFollowsLinux
            : android ? Tr.Settings_MotionFollowsAndroid : Tr.Settings_MotionNotRead;

        Assert.Equal($"{Tr.Settings_MotionNote} {follows}", note);
        // Only this system's sentence: Windows' setting is never named on Linux, nor on a Mac.
        Assert.Single(new[] { Tr.Settings_MotionFollowsWindows, Tr.Settings_MotionFollowsLinux, Tr.Settings_MotionFollowsAndroid, Tr.Settings_MotionNotRead }, note.Contains);
    }

    [Fact]
    public void The_heads_own_reading_of_motion_wins_and_a_scale_of_zero_means_none()
    {
        // Android's "Remove animations" sets the animator scale to 0; the head reads it, the base cannot.
        Assert.False(Common.PlatformDefaults.AnimatorMotion(0f));
        Assert.True(Common.PlatformDefaults.AnimatorMotion(0.5f));
        Assert.True(Common.PlatformDefaults.AnimatorMotion(1f));
        var before = Common.PlatformDefaults.HeadAllowsMotion;
        try
        {
            // Both ways, so it holds whatever this machine's own setting says.
            Common.PlatformDefaults.HeadAllowsMotion = () => false;
            Assert.False(Common.PlatformDefaults.SystemAllowsMotion());
            Common.PlatformDefaults.HeadAllowsMotion = () => true;
            Assert.True(Common.PlatformDefaults.SystemAllowsMotion());
            Common.PlatformDefaults.HeadAllowsMotion = null;
            var own = Common.PlatformDefaults.SystemAllowsMotion();
            Common.PlatformDefaults.HeadAllowsMotion = () => null; // no answer: this OS's own reading
            Assert.Equal(own, Common.PlatformDefaults.SystemAllowsMotion());
        }
        finally
        {
            Common.PlatformDefaults.HeadAllowsMotion = before;
        }
    }

    [Fact]
    public void Off_a_computer_the_computer_sections_are_hidden_and_their_values_kept()
    {
        var saved = new List<AppSettings>();
        var current = new AppSettings { Connections = [new("vm", "ssh vm hc connect")], LocalBadge = "ME", CheckForUpdates = false };
        var vm = new SettingsViewModel(current, saved.Add, mac: false, onComputer: false);

        Assert.False(vm.OnComputer);
        vm.Theme = Themes.Light;
        vm.SaveCommand.Execute(null);

        var s = Assert.Single(saved);
        Assert.Equal(Themes.Light, s.Theme);
        Assert.Equal("ssh vm hc connect", Assert.Single(s.Connections).Command);
        Assert.Equal("ME", s.LocalBadge);
        Assert.False(s.CheckForUpdates);
        Assert.True(Open().OnComputer);
    }

    [Fact]
    public async Task The_bleat_is_offered_only_where_the_head_can_play_it_and_kept_where_not()
    {
        await using var main = new MainViewModelTests();
        SettingsViewModel? dialog = null;
        main.View.SettingsRequested += d => dialog = d;

        main.Vm.OpenSettingsCommand.Execute(null); // a phone or a page: no sound registered
        Assert.False(dialog!.HasSound);

        main.Vm.Pasture.Sound = new SilentSound();
        main.Vm.OpenSettingsCommand.Execute(null);
        Assert.True(dialog!.HasSound);

        var saved = new List<AppSettings>();
        var phone = new SettingsViewModel(new AppSettings { PastureBleat = true }, saved.Add, mac: false, onComputer: false) { HasSound = false };
        phone.SaveCommand.Execute(null);
        Assert.True(Assert.Single(saved).PastureBleat);
    }

    sealed class SilentSound : Pasture.IPastureSound
    {
        public void Play(byte[] wav) { }
    }

    [Fact]
    public void Rendering_is_automatic_by_default_and_each_choice_is_saved()
    {
        var saved = new List<AppSettings>();
        var vm = Open(saved: saved);
        Assert.Equal([null, false, true], vm.RenderingChoices.Select(c => c.Value));
        Assert.Null(vm.Rendering.Value);
        vm.SaveCommand.Execute(null);
        Assert.Null(saved[^1].SoftwareRendering);

        foreach (var choice in new bool?[] { true, false })
        {
            vm = Open(saved[^1], saved);
            vm.Rendering = vm.RenderingChoices.Single(c => c.Value == choice);
            vm.SaveCommand.Execute(null);
            Assert.Equal(choice, saved[^1].SoftwareRendering);
            Assert.Equal(choice, Open(saved[^1]).Rendering.Value);
        }
    }

    [Fact]
    public void Motion_follows_the_system_by_default_and_each_choice_is_saved()
    {
        var saved = new List<AppSettings>();
        var vm = Open(saved: saved);
        Assert.Equal([null, true, false], vm.MotionChoices.Select(c => c.Value));
        Assert.Null(vm.Motion.Value);

        foreach (var choice in new bool?[] { false, true, null })
        {
            vm.Motion = vm.MotionChoices.Single(c => c.Value == choice);
            vm.SaveCommand.Execute(null);
            Assert.Equal(choice, saved[^1].Motion);
            Assert.Equal(choice, Open(saved[^1]).Motion.Value);
        }
    }

    [Fact]
    public void A_found_lack_of_GPU_is_kept_until_a_rendering_choice_is_made_again()
    {
        var saved = new List<AppSettings>();
        var noGpu = new AppSettings { NoGpuFound = true };

        var vm = Open(noGpu, saved);
        Assert.EndsWith(Tr.Settings_RenderingNoGpu, vm.RenderingNote);
        vm.SaveCommand.Execute(null);
        Assert.True(saved[^1].NoGpuFound); // Automatic kept: still no GPU

        vm = Open(noGpu, saved);
        vm.Rendering = vm.RenderingChoices.Single(c => c.Value == false);
        vm.SaveCommand.Execute(null);
        Assert.Null(saved[^1].NoGpuFound); // a choice made again: checked again
        Assert.Equal(Tr.Settings_RenderingNote, Open(saved[^1]).RenderingNote);
    }

    [Fact]
    public void Starts_from_the_current_settings()
    {
        var vm = Open(new AppSettings { Theme = Themes.Light, FontFace = "Consolas", FontSize = 14, Chords = new() { [ChordMap.Copy] = "Ctrl+Alt+C" } });

        Assert.Equal(Themes.Light, vm.Theme);
        Assert.Equal("Consolas", vm.FontFace);
        Assert.Equal(14m, vm.FontSize);
        Assert.Equal("Ctrl+Alt+C", vm.Chords.Single(c => c.Id == ChordMap.Copy).Text);
        Assert.Equal("Ctrl+Shift+P", vm.Chords.Single(c => c.Id == ChordMap.Palette).Text);
    }

    [Fact]
    public void Only_changed_shortcuts_are_stored()
    {
        var saved = new List<AppSettings>();
        var vm = Open(saved: saved);
        vm.Chords.Single(c => c.Id == ChordMap.Palette).Text = "Ctrl+Alt+P";
        vm.Chords.Single(c => c.Id == ChordMap.Copy).Text = "";

        vm.SaveCommand.Execute(null);

        var chords = Assert.Single(saved).Chords;
        Assert.Equal(2, chords.Count);
        Assert.Equal("Ctrl+Alt+P", chords[ChordMap.Palette]);
        Assert.Equal("", chords[ChordMap.Copy]); // off
    }

    [Fact]
    public void A_shortcut_without_Ctrl_or_Alt_or_used_twice_is_not_saved()
    {
        var saved = new List<AppSettings>();
        var vm = Open(saved: saved);
        var paste = vm.Chords.Single(c => c.Id == ChordMap.Paste);
        paste.Text = "Ctrl+Shift+P";

        vm.SaveCommand.Execute(null);
        Assert.Empty(saved);
        Assert.Contains("Command palette", paste.Error);

        paste.Text = "Shift+V";
        vm.SaveCommand.Execute(null);
        Assert.Empty(saved);
        Assert.True(paste.HasError);

        paste.ResetCommand.Execute(null);
        vm.SaveCommand.Execute(null);
        Assert.Single(saved);
        Assert.False(paste.HasError);
    }

    [Fact]
    public void A_missing_hc_file_or_a_font_size_out_of_range_is_not_saved()
    {
        var saved = new List<AppSettings>();
        var vm = Open(saved: saved);
        vm.HcPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "hc.exe");
        vm.SaveCommand.Execute(null);
        Assert.True(vm.HasHcPathError);

        vm.HcPath = "";
        vm.FontSize = 2;
        vm.SaveCommand.Execute(null);
        Assert.True(vm.HasError);

        vm.FontSize = null;
        vm.SaveCommand.Execute(null);
        var s = Assert.Single(saved);
        Assert.Null(s.HcPath);
        Assert.Null(s.FontSize);
    }

    [Fact]
    public void Saving_keeps_what_the_window_does_not_show()
    {
        var saved = new List<AppSettings>();
        var vm = Open(new AppSettings { Session = "scratch", LastViewByCore = new() { ["core"] = new LastView("w", "t") } }, saved);
        vm.FontFace = "  Consolas ";

        vm.SaveCommand.Execute(null);

        var s = Assert.Single(saved);
        Assert.Equal("scratch", s.Session);
        Assert.Equal("Consolas", s.FontFace);
        Assert.Equal(Themes.Dark, s.Theme);
        Assert.Single(s.LastViewByCore);
    }
}

public class RenameAndKeepTests
{
    [Fact]
    public void A_name_is_stored_by_address_and_blank_drops_it()
    {
        var doc = WorkspaceDocument.Empty.WithName("t7", " api ");
        Assert.Equal("api", doc.Names["t7"]);

        Assert.Empty(doc.WithName("t7", "  ").Names);
        Assert.Equal("api", doc.WithName("t8", "web").Names["t7"]);
    }

    [Fact]
    public void A_display_name_wins_over_the_core_name_until_cleared()
    {
        var item = new TerminalItemViewModel(T("t7") with { Name = "core-name" });
        Assert.Equal("core-name", item.Title);

        item.SetDisplayName("mine");
        Assert.Equal("mine", item.Title);
        item.Update(T("t7") with { Name = "renamed-in-core", Turn = 2 });
        Assert.Equal("mine", item.Title); // a mirror update keeps it

        item.SetDisplayName(null);
        Assert.Equal("renamed-in-core", item.Title);
    }

    [Fact]
    public void A_kept_terminal_says_so()
    {
        var item = new TerminalItemViewModel(T("t7") with { Keep = true });

        Assert.True(item.IsKept);
        Assert.EndsWith("· kept", item.Detail);
    }
}

public class RenderingTests
{
    [Theory]
    [InlineData(null, null, false, true)]   // automatic, nothing found yet: GPU, and look
    [InlineData(null, true, true, false)]   // automatic, no GPU found: processor, nothing to look at
    [InlineData(false, true, false, false)] // the graphics card, whatever was found
    [InlineData(true, null, true, false)]   // the processor
    public void Automatic_draws_on_the_processor_only_once_a_start_found_no_GPU(bool? choice, bool? noGpu, bool software, bool probe)
    {
        var settings = new AppSettings { SoftwareRendering = choice, NoGpuFound = noGpu };
        Assert.Equal(software, Rendering.UseSoftware(settings));
        Assert.Equal(probe, Rendering.ShouldProbe(settings));
    }

    [Theory]
    [InlineData("llvmpipe (LLVM 19.1.7, 256 bits)", true)]
    [InlineData("softpipe", true)]
    [InlineData("Google SwiftShader", true)]
    [InlineData("ANGLE (Microsoft, Microsoft Basic Render Driver (0x0000008C) Direct3D11 vs_5_0 ps_5_0, D3D11)", true)]
    [InlineData("ANGLE (AMD, AMD Radeon RX 6600 (0x000073FF) Direct3D11 vs_5_0 ps_5_0, D3D11)", false)]
    [InlineData("Mesa Intel(R) UHD Graphics 620 (KBL GT2)", false)]
    [InlineData(null, false)]
    public void Software_renderers_are_told_apart_by_name(string? renderer, bool software) =>
        Assert.Equal(software, Rendering.IsSoftwareRenderer(renderer));
}
