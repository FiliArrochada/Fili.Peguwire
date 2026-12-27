using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.UnitTests;

/// <summary>Whether pictures move: the system's setting and the person's. The pictures themselves are tested in UnitTests.</summary>
public class PixelArtTests
{
    [Theory]
    [InlineData(null, true, true)]
    [InlineData(null, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    public void Motion_follows_the_system_unless_set(bool? setting, bool system, bool expected) =>
        Assert.Equal(expected, new AppSettings { Motion = setting }.MotionAllowed(() => system));

    [Theory]
    [InlineData("[Settings]\ngtk-theme-name=Adwaita\ngtk-enable-animations=false\n", false)]
    [InlineData("[Settings]\r\ngtk-enable-animations = 1\r\n", true)]
    [InlineData("[Settings]\ngtk-theme-name=Adwaita\n", null)] // says nothing: ask the next source
    [InlineData(null, null)]                                   // no file
    public void A_gtk_settings_file_says_whether_things_move(string? ini, bool? expected) =>
        Assert.Equal(expected, Fili.Peguwire.Common.PlatformDefaults.GtkIniMotion(ini));

    [Theory]
    [InlineData("[KDE]\nAnimationDurationFactor=0\n", false)]
    [InlineData("[KDE]\nAnimationDurationFactor=0.5\n", true)]
    [InlineData("[General]\nColorScheme=Breeze\n", null)]
    public void Kde_turns_animation_off_with_a_zero_speed(string globals, bool? expected) =>
        Assert.Equal(expected, Fili.Peguwire.Common.PlatformDefaults.KdeMotion(globals));

    [Theory]
    [InlineData("false\n", false)] // gsettings and xfconf-query end their answer with a newline
    [InlineData("true", true)]
    [InlineData("Property \"/Gtk/EnableAnimations\" does not exist", null)]
    public void A_tool_answer_is_read_as_yes_no_or_nothing(string output, bool? expected) =>
        Assert.Equal(expected, Fili.Peguwire.Common.PlatformDefaults.BoolWord(output));

    [Theory]
    [InlineData("gtk-enable-animations=true\ngtk-enable-animations=false\n", false)] // the last one wins
    [InlineData("my-gtk-enable-animations=false\n", null)]                           // another key that ends the same
    [InlineData("=false\n", null)]                                                   // no key at all
    [InlineData(" gtk-enable-animations =  TRUE \n", true)]
    [InlineData("gtk-enable-animations=0\n", false)]
    [InlineData("gtk-enable-animations=maybe\n", null)]
    public void Only_the_whole_key_counts_in_a_settings_file(string ini, bool? expected) =>
        Assert.Equal(expected, Fili.Peguwire.Common.PlatformDefaults.GtkIniMotion(ini));

    [Fact]
    public void A_kde_speed_that_is_not_a_number_says_nothing() =>
        Assert.Null(Fili.Peguwire.Common.PlatformDefaults.KdeMotion("AnimationDurationFactor=fast\n"));

    [Fact]
    public void On_Linux_the_first_source_that_answers_wins_and_none_means_yes()
    {
        using var config = new TempFolder("peguwire-motion-");
        var asked = new List<string>();
        var answers = new Dictionary<string, string?>();
        string? Run(string tool, string[] args)
        {
            asked.Add(tool + " " + string.Join(' ', args));
            return answers.GetValueOrDefault(tool);
        }
        bool Allows(string desktop)
        {
            asked.Clear();
            return Fili.Peguwire.Common.PlatformDefaults.LinuxAllowsMotion(config.Path, desktop, Run);
        }
        void Write(string relative, string text)
        {
            var path = Path.Combine(config.Path, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

        // Nothing anywhere: yes, after asking only xfconf (gsettings only on GNOME or Unity).
        Assert.True(Allows("XFCE"));
        Assert.Equal(["xfconf-query -c xsettings -p /Gtk/EnableAnimations"], asked);
        answers["xfconf-query"] = "false\n";
        Assert.False(Allows("XFCE"));

        answers["gsettings"] = "true\n";
        Assert.True(Allows("ubuntu:GNOME"));
        Assert.Equal(["gsettings get org.gnome.desktop.interface enable-animations"], asked);
        Assert.True(Allows("Unity"));
        Assert.Equal("gsettings", asked[0].Split(' ')[0]);

        // A file answers before any tool, GTK 4's before GTK 3's before KDE's.
        answers.Clear(); // the tools say nothing from here on: each "no" below is a file's
        Write("kdeglobals", "[KDE]\nAnimationDurationFactor=0\n");
        Assert.False(Allows("KDE"));
        Write(Path.Combine("gtk-3.0", "settings.ini"), "[Settings]\ngtk-enable-animations=true\n");
        Assert.True(Allows("KDE"));
        Write(Path.Combine("gtk-4.0", "settings.ini"), "[Settings]\ngtk-enable-animations=false\n");
        Assert.False(Allows("GNOME"));
        Assert.Empty(asked);
    }
}
