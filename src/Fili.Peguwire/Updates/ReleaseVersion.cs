namespace Fili.Peguwire.Updates;

/// <summary>
/// Compares release versions as tags and version names spell them (<c>v0.5.1</c>, <c>0.6.0-beta.2</c>): the
/// numbers first, then a pre-release below its release, its identifiers compared as SemVer does. Build
/// metadata (<c>+commit</c>) is ignored.
/// </summary>
public static class ReleaseVersion
{
    /// <summary>Whether <paramref name="candidate"/> is a later version than <paramref name="current"/>; false when either does not read.</summary>
    public static bool IsNewer(string? candidate, string? current) =>
        Read(candidate) is { } a && Read(current) is { } b && Compare(a, b) > 0;

    /// <summary>The version without a leading <c>v</c> or build metadata, or null when it is not one.</summary>
    public static string? Clean(string? text) => Read(text) is { } v ? v.Text : null;

    sealed record Parsed(string Text, int[] Numbers, string[] Pre);

    static Parsed? Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var t = text.Trim();
        if (t.StartsWith('v') || t.StartsWith('V'))
            t = t[1..];
        if (t.IndexOf('+') is var plus and >= 0)
            t = t[..plus];
        var dash = t.IndexOf('-');
        var core = dash >= 0 ? t[..dash] : t;
        var pre = dash >= 0 ? t[(dash + 1)..] : "";
        var parts = core.Split('.');
        if (parts.Length is < 1 or > 4)
            return null;
        var numbers = new int[3];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n))
                return null;
            if (i < 3)
                numbers[i] = n;
        }

        if (dash >= 0 && pre.Length == 0)
            return null;
        return new Parsed(t, numbers, pre.Length == 0 ? [] : pre.Split('.'));
    }

    static int Compare(Parsed a, Parsed b)
    {
        for (var i = 0; i < 3; i++)
            if (a.Numbers[i] != b.Numbers[i])
                return a.Numbers[i].CompareTo(b.Numbers[i]);
        // A release is later than any of its pre-releases.
        if (a.Pre.Length == 0 || b.Pre.Length == 0)
            return a.Pre.Length == b.Pre.Length ? 0 : a.Pre.Length == 0 ? 1 : -1;
        for (var i = 0; i < Math.Min(a.Pre.Length, b.Pre.Length); i++)
        {
            var x = a.Pre[i];
            var y = b.Pre[i];
            var xn = int.TryParse(x, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var xi);
            var yn = int.TryParse(y, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var yi);
            var c = (xn, yn) switch
            {
                (true, true) => xi.CompareTo(yi),
                (true, false) => -1, // numeric identifiers sort below words
                (false, true) => 1,
                _ => string.CompareOrdinal(x, y),
            };
            if (c != 0)
                return Math.Sign(c);
        }

        return a.Pre.Length.CompareTo(b.Pre.Length);
    }
}
