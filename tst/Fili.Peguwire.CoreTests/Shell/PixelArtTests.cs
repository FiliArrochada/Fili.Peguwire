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
}
