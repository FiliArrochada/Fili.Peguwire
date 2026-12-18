using Avalonia.Input;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Peguwire's keys are Avalonia's, by name and number, so the GUI converts by cast and a shortcut saved
/// in <c>settings.json</c> reads and prints exactly as it did when Avalonia parsed it.
/// </summary>
public sealed class ChordKeyTests
{
    [Fact]
    public void Every_key_has_Avalonias_name_and_number()
    {
        Assert.Equal(Enum.GetNames<Key>().Order(), Enum.GetNames<ChordKey>().Order());
        foreach (var name in Enum.GetNames<Key>())
            Assert.Equal((int)Enum.Parse<Key>(name), (int)Enum.Parse<ChordKey>(name));
    }

    [Fact]
    public void Every_key_prints_as_Avalonias_does()
    {
        // Several names share a number (Enter and Return): the one printed, and so stored, must be the same.
        foreach (var key in Enum.GetValues<Key>())
            Assert.Equal(key.ToString(), ((ChordKey)(int)key).ToString());
    }

    [Fact]
    public void Every_modifier_has_Avalonias_name_and_number()
    {
        Assert.Equal(Enum.GetNames<KeyModifiers>().Order(), Enum.GetNames<ChordModifiers>().Order());
        foreach (var name in Enum.GetNames<KeyModifiers>())
            Assert.Equal((int)Enum.Parse<KeyModifiers>(name), (int)Enum.Parse<ChordModifiers>(name));
    }

    [Fact]
    public void A_shortcut_reads_as_Avalonia_read_it()
    {
        string[] parts =
        [
            "Ctrl", "control", "Cmd", "Meta", "win", "Alt", "SHIFT", "None", "Option", "+", "-", ".", ",", "=", "[", "/", " ", "",
            "1", "65", "-1", "0x41", "P", "p", "Enter", "Return", "Esc", "PageUp", "Prior", "f12", "D1", "OemPlus", "Oem6", "Capital", "Foo",
        ];
        var texts = new HashSet<string>(Enum.GetNames<Key>().SelectMany(n => new[] { "Ctrl+Shift+" + n, "Alt+" + n.ToLowerInvariant() }));
        foreach (var a in parts)
            foreach (var b in parts)
            {
                texts.Add(a + "+" + b);
                texts.Add(" " + a + " + " + b + " ");
                foreach (var c in parts)
                    texts.Add(a + "+" + b + "+" + c);
            }

        var differ = texts.Where(t => Read(t) != ReadAsAvalonia(t)).Take(5).ToList();
        Assert.True(differ.Count == 0, "read differently: " + string.Join(", ", differ.Select(t => $"[{t}] {Read(t)} vs {ReadAsAvalonia(t)}")));
    }

    [Fact]
    public void Every_default_shortcut_is_stored_as_before()
    {
        foreach (var action in ChordMap.Actions)
            foreach (var mac in new[] { false, true })
            {
                var text = action.DefaultFor(mac);
                var avalonia = KeyGesture.Parse(text);
                Assert.Equal(ChordMap.Format(Chord.Parse(text), mac), ChordMap.Format(new Chord((ChordKey)(int)avalonia.Key, (ChordModifiers)(int)avalonia.KeyModifiers), mac));
                Assert.Equal(avalonia.Key.ToString(), Chord.Parse(text).Key.ToString());
            }
    }

    static string Read(string text)
    {
        try
        {
            var chord = Chord.Parse(text);
            return $"{(int)chord.Key}/{(int)chord.Modifiers}";
        }
        catch (ArgumentException)
        {
            return "refused";
        }
    }

    static string ReadAsAvalonia(string text)
    {
        try
        {
            var gesture = KeyGesture.Parse(text);
            return $"{(int)gesture.Key}/{(int)gesture.KeyModifiers}";
        }
        catch (ArgumentException)
        {
            return "refused";
        }
    }
}
