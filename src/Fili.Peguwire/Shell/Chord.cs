namespace Fili.Peguwire.Shell;

/// <summary>
/// A key with its modifiers, as a shortcut or a key the touch row presses, without Avalonia. Its text
/// is <c>settings.json</c>'s, read the way Avalonia's <c>KeyGesture.Parse</c> reads it (<c>ChordKeyTests</c>
/// compares the two on every key and many spellings), so a shortcut saved by an older build reads the same.
/// </summary>
public readonly record struct Chord(ChordKey Key, ChordModifiers Modifiers = ChordModifiers.None)
{
    /// <summary>
    /// Reads "Ctrl+Shift+P": parts split on '+' (a '+' that starts a part is the key, as in "Ctrl++"),
    /// each trimmed, a modifier by name (ctrl, control, cmd, meta, win, alt, shift; any case), anything
    /// else a key by name or number (any case; '+', '-', '.' and ',' as themselves). The last key wins,
    /// and a modifier after it leaves none ("P+Ctrl" is Ctrl alone).
    /// </summary>
    /// <exception cref="ArgumentException">A part is neither a modifier nor a key.</exception>
    public static Chord Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var key = ChordKey.None;
        var modifiers = ChordModifiers.None;
        var start = 0;
        for (var i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && (text[i] != '+' || i == start))
                continue;
            var part = text[start..i].Trim();
            start = i + 1;
            if (ModifierOf(part) is { } modifier)
                (modifiers, key) = (modifiers | modifier, ChordKey.None);
            else
                key = KeyOf(part);
        }
        return new Chord(key, modifiers);
    }

    static ChordModifiers? ModifierOf(string part) => part.ToLowerInvariant() switch
    {
        "ctrl" or "control" => ChordModifiers.Control,
        "cmd" or "meta" or "win" => ChordModifiers.Meta,
        "alt" => ChordModifiers.Alt,
        "shift" => ChordModifiers.Shift,
        _ => null,
    };

    static ChordKey KeyOf(string part) => part switch
    {
        "+" => ChordKey.OemPlus,
        "-" => ChordKey.OemMinus,
        "." => ChordKey.OemPeriod,
        "," => ChordKey.OemComma,
        _ when part.Length > 0 && Enum.TryParse<ChordKey>(part, ignoreCase: true, out var key) => key,
        _ => throw new ArgumentException($"'{part}' is not a key.", nameof(part)),
    };
}
