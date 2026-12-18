using Avalonia.Media;
using Avalonia.Styling;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>The touch key row's held modifiers, and the colours that tell workspaces and computers apart (docs/design/18).</summary>
public class TouchAndIdentityTests
{
    [Fact]
    public void A_held_modifier_applies_to_one_key_then_lets_go()
    {
        var keys = new TouchKeys { Ctrl = true, Alt = true };

        Assert.True(keys.IsHeld);
        Assert.Equal(ChordModifiers.Control | ChordModifiers.Alt, keys.Take());
        Assert.False(keys.IsHeld);
        Assert.Equal(ChordModifiers.None, keys.Take());
    }

    [Theory]
    [InlineData("c", ChordKey.C, "c")]
    [InlineData("C", ChordKey.C, "c")]
    [InlineData("z", ChordKey.Z, "z")]
    [InlineData("7", ChordKey.D7, "7")]
    [InlineData(" ", ChordKey.Space, " ")]
    public void Touch_keyboard_text_stands_for_its_key_while_a_modifier_is_held(string text, ChordKey key, string symbol) =>
        Assert.Equal((key, symbol), TouchKeys.KeyFor(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("é")]
    [InlineData("[")]
    public void Anything_else_is_typed_as_it_is(string? text) => Assert.Null(TouchKeys.KeyFor(text));

    [Fact]
    public void There_is_one_identity_colour_per_badge_colour()
    {
        Assert.Equal(MachineBadge.Accents, IdentityPalette.Count);
        Assert.Same(IdentityPalette.Fill(1), IdentityPalette.Fill(1 + IdentityPalette.Count));
        Assert.Same(IdentityPalette.Fill(2), IdentityPalette.Fill(-2));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Every_identity_colour_carries_its_letters_at_four_and_a_half_to_one(bool light)
    {
        var text = IdentityPalette.TextColor(light);
        for (var i = 0; i < IdentityPalette.Count; i++)
            Assert.True(Contrast(IdentityPalette.FillColor(i, light), text) >= 4.5,
                $"accent {i} ({(light ? "light" : "dark")}): {Contrast(IdentityPalette.FillColor(i, light), text):0.00}:1");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Identity_colours_are_told_apart_from_each_other(bool light)
    {
        var hues = Enumerable.Range(0, IdentityPalette.Count).Select(i => IdentityPalette.FillColor(i, light)).ToList();
        Assert.Equal(hues.Count, hues.Distinct().Count());
    }

    [Fact]
    public void The_dark_set_is_for_dark_and_anything_not_light()
    {
        Assert.True(IdentityPalette.IsLight(ThemeVariant.Light));
        Assert.False(IdentityPalette.IsLight(ThemeVariant.Dark));
        Assert.False(IdentityPalette.IsLight(new ThemeVariant("Contrast", ThemeVariant.Dark)));
        Assert.True(IdentityPalette.IsLight(new ThemeVariant("Paper", ThemeVariant.Light)));
        Assert.False(IdentityPalette.IsLight(null));
    }

    /// <summary>WCAG 2 contrast ratio.</summary>
    static double Contrast(Color a, Color b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    static double Luminance(Color c)
    {
        static double Channel(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }
}
