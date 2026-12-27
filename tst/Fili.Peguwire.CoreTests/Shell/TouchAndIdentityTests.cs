using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>The touch key row's held modifiers (docs/design/18). The identity colours are tested in UnitTests.</summary>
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
}
