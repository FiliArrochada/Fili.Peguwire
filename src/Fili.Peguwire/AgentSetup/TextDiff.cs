namespace Fili.Peguwire.AgentSetup;

/// <summary>One line of a shown change: <c>+</c> added, <c>-</c> taken out, <c> </c> around them, <c>…</c> lines left out.</summary>
public sealed record DiffLine(char Kind, string Text);

/// <summary>
/// The lines a change adds and takes out, with a little of what is around them, so the person sees
/// exactly what will be written before saying yes (D9). Settings files are small: a plain
/// longest-common-subsequence over lines is enough.
/// </summary>
public static class TextDiff
{
    public static IReadOnlyList<DiffLine> Lines(string? before, string after, int context = 2)
    {
        var a = Split(before);
        var b = Split(after);
        // lcs[i, j]: the longest common run of a[i..] and b[j..].
        var lcs = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
            for (var j = b.Length - 1; j >= 0; j--)
                lcs[i, j] = a[i] == b[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

        var all = new List<DiffLine>();
        int x = 0, y = 0;
        while (x < a.Length || y < b.Length)
        {
            if (x < a.Length && y < b.Length && a[x] == b[y])
            {
                all.Add(new DiffLine(' ', a[x++]));
                y++;
            }
            // On a tie the old line goes first: a replaced line reads "- old" then "+ new".
            else if (y < b.Length && (x == a.Length || lcs[x, y + 1] > lcs[x + 1, y]))
                all.Add(new DiffLine('+', b[y++]));
            else
                all.Add(new DiffLine('-', a[x++]));
        }

        // Only the changed lines and their context; a gap says lines were left out.
        var keep = new bool[all.Count];
        for (var i = 0; i < all.Count; i++)
        {
            if (all[i].Kind == ' ')
                continue;
            for (var k = Math.Max(0, i - context); k <= Math.Min(all.Count - 1, i + context); k++)
                keep[k] = true;
        }
        var shown = new List<DiffLine>();
        for (var i = 0; i < all.Count; i++)
        {
            if (keep[i])
                shown.Add(all[i]);
            else if (shown.Count == 0 || shown[^1].Kind != '…')
                shown.Add(new DiffLine('…', ""));
        }
        if (shown.Count > 0 && shown[^1].Kind == '…')
            shown.RemoveAt(shown.Count - 1);
        if (shown.Count > 0 && shown[0].Kind == '…')
            shown.RemoveAt(0);
        return shown;
    }

    static string[] Split(string? text) =>
        string.IsNullOrEmpty(text) ? [] : text.TrimStart('\uFEFF').Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
}
