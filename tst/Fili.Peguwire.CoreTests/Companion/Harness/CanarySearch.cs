using System.Text;

namespace Fili.Peguwire.UnitTests.Companion.Harness;

/// <summary>
/// Looks for a canary phrase in files and captured strings, the way the companion's words could leak:
/// as UTF-8 or UTF-16 text, or base64 inside a label or document (at any of the three byte
/// alignments, standard or URL-safe). A hit names where and how it was found, never the phrase.
/// Not found: base64 wrapped across lines, a phrase written with JSON escapes, compressed or encrypted
/// data. A canary too short for a base64 pattern of its own is refused, not searched in part.
/// </summary>
public static class CanarySearch
{
    public sealed record Hit(string Where, string Encoding);

    /// <summary>Every file under <paramref name="roots"/> (files or folders, recursively), and every captured string.</summary>
    public static IReadOnlyList<Hit> Find(string canary, IEnumerable<string> roots, IEnumerable<(string Name, string Text)>? captured = null)
    {
        var needles = Needles(canary);
        var hits = new List<Hit>();
        foreach (var root in roots)
        {
            var files = File.Exists(root) ? [root]
                : Directory.Exists(root) ? Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                : [];
            foreach (var file in files)
            {
                byte[] bytes;
                try { bytes = File.ReadAllBytes(file); }
                catch (IOException) { continue; } // a file another process holds open exclusively
                foreach (var (encoding, needle) in needles)
                    if (bytes.AsSpan().IndexOf(needle) >= 0)
                        hits.Add(new Hit(file, encoding));
            }
        }

        foreach (var (name, text) in captured ?? [])
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            foreach (var (encoding, needle) in needles)
                if (bytes.AsSpan().IndexOf(needle) >= 0)
                    hits.Add(new Hit(name, encoding));
        }

        return hits;
    }

    /// <summary>The byte patterns a phrase takes once written: plain, UTF-16LE, and base64 at each alignment.</summary>
    internal static IReadOnlyList<(string Encoding, byte[] Needle)> Needles(string canary)
    {
        var utf8 = Encoding.UTF8.GetBytes(canary);
        var list = new List<(string, byte[])> { ("utf-8", utf8), ("utf-16", Encoding.Unicode.GetBytes(canary)) };
        // Base64 of a phrase inside longer data depends on its offset mod 3: encode with 0, 1 or 2
        // leading bytes and keep only the characters that depend on the phrase alone.
        for (var pad = 0; pad < 3; pad++)
        {
            var padded = new byte[pad + utf8.Length];
            utf8.CopyTo(padded, pad);
            var b64 = Convert.ToBase64String(padded).TrimEnd('=');
            var skip = pad == 0 ? 0 : pad == 1 ? 2 : 3;   // characters touched by the leading bytes
            var tail = (pad + utf8.Length) % 3 == 0 ? 0 : 1; // the last character mixes in what follows
            if (b64.Length - skip - tail < 8)
                throw new ArgumentException("A canary this short has no base64 pattern of its own; use one of at least 12 characters.", nameof(canary));
            var core = b64[skip..^tail];
            list.Add(($"base64+{pad}", Encoding.ASCII.GetBytes(core)));
            var url = core.Replace('+', '-').Replace('/', '_');
            if (url != core)
                list.Add(($"base64url+{pad}", Encoding.ASCII.GetBytes(url)));
        }

        return list;
    }
}
