using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using M1.Bakeoff;

// M1 terminal-engine bake-off. Commands:
//   record  --out DIR [--session S] [--repo PATH] [--only NAME]   record attach streams from a scratch core
//   compare --in DIR                                              replay each recording into every engine, compare with the core's screen
//   modes                                                         DECRQM / DSR / kitty-keyboard probes, wide-character widths
//   bench   --in DIR [--mib N]                                    parse throughput per engine
Console.OutputEncoding = Encoding.UTF8;
var cmd = args.FirstOrDefault() ?? "help";
string? Opt(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();

switch (cmd)
{
    case "record":
        await Recorder.RecordAllAsync(Opt("--session") ?? "herdrnet-probe", Opt("--out") ?? throw new ArgumentException("--out"), Opt("--repo"), Opt("--only"));
        break;
    case "compare": Compare(Opt("--in") ?? throw new ArgumentException("--in")); break;
    case "modes": Modes(); break;
    case "dump": Dump(Opt("--in")!, Opt("--name")!, Opt("--engine") ?? "xterm.net"); break;
    case "bench": Bench(Opt("--in") ?? throw new ArgumentException("--in"), int.Parse(Opt("--mib") ?? "32")); break;
    default: Console.WriteLine("record | compare | modes | bench"); break;
}

static void Compare(string dir)
{
    Console.WriteLine("Screen agreement with herdr-core's own terminal.read (rows equal / rows compared; 'base' ignores combining marks, ZWJ and emoji modifiers)\n");
    Console.WriteLine($"| Recording | Bytes | {string.Join(" | ", Engines.Names)} |");
    Console.WriteLine($"|---|---:|{string.Concat(Engines.Names.Select(_ => "---|"))}");
    var diffs = new StringBuilder();
    foreach (var json in Directory.GetFiles(dir, "*.json").Order())
    {
        var meta = JsonSerializer.Deserialize<RecordingMeta>(File.ReadAllText(json))!;
        var bytes = File.ReadAllBytes(Path.ChangeExtension(json, ".vt"));
        var expected = Normalize(meta.CoreScreen.Split('\n'));
        var cells = new List<string>();
        foreach (var name in Engines.Names)
        {
            try
            {
                using var e = Engines.Create(name, meta.Cols, meta.Rows);
                FeedChunked(e, bytes, 4096);
                var actual = Normalize(e.Screen());
                var exp = expected.Length > actual.Length ? expected[^actual.Length..] : expected;
                var (exact, total, firstDiff) = Score(exp, actual, baseOnly: false);
                var (baseEq, _, _) = Score(exp, actual, baseOnly: true);
                cells.Add(exact == total ? "✅ all" : $"{exact}/{total} (base {baseEq})");
                if (firstDiff is { } d)
                    diffs.AppendLine($"- {meta.Name} / {name}, row {d}: core `{Show(exp, d)}` vs engine `{Show(actual, d)}`");
            }
            catch (Exception ex) { cells.Add($"💥 {ex.GetType().Name}"); diffs.AppendLine($"- {meta.Name} / {name}: {ex.GetType().Name}: {ex.Message}"); }
        }
        Console.WriteLine($"| {meta.Name} | {bytes.Length:N0} | {string.Join(" | ", cells)} |");
    }

    // Raw synthetic stream (no ConPTY in between): libghostty-vt as the reference.
    var synth = Synthetic.AgentUi();
    using var reference = Engines.Create("libghostty-vt", 120, 40);
    reference.Feed(synth);
    var refRows = Normalize(reference.Screen());
    var raw = new List<string>();
    foreach (var name in Engines.Names)
    {
        using var e = Engines.Create(name, 120, 40);
        FeedChunked(e, synth, 7);   // tiny chunks: sequences split mid-escape and mid-UTF-8
        var rows = Normalize(e.Screen());
        var (exact, total, firstDiff) = Score(refRows, rows, false);
        raw.Add(exact == total ? "✅ all" : $"{exact}/{total}");
        if (firstDiff is { } d) diffs.AppendLine($"- synthetic raw / {name}, row {d}: ghostty `{Show(refRows, d)}` vs engine `{Show(rows, d)}`");
    }
    Console.WriteLine($"| synthetic, raw, 7-byte chunks (vs libghostty-vt) | {synth.Length:N0} | {string.Join(" | ", raw)} |");
    Console.WriteLine("\nFirst differing row per case:\n" + diffs);
}

static void Dump(string dir, string name, string engine)
{
    var meta = JsonSerializer.Deserialize<RecordingMeta>(File.ReadAllText(Path.Combine(dir, name + ".json")))!;
    using var e = Engines.Create(engine, meta.Cols, meta.Rows);
    FeedChunked(e, File.ReadAllBytes(Path.Combine(dir, name + ".vt")), 4096);
    var core = meta.CoreScreen.Split('\n');
    var mine = e.Screen();
    for (var i = 0; i < Math.Max(core.Length, mine.Length); i++)
    {
        var a = i < core.Length ? core[i].TrimEnd() : "";
        var b = i < mine.Length ? mine[i].TrimEnd() : "";
        Console.WriteLine($"{i,2} {(a == b ? ' ' : '≠')} core: {a}");
        if (a != b) Console.WriteLine($"     {engine}: {b}");
    }
}

static void FeedChunked(IVtEngine e, byte[] bytes, int chunk)
{
    for (var i = 0; i < bytes.Length; i += chunk)
        e.Feed(bytes.AsSpan(i, Math.Min(chunk, bytes.Length - i)));
}

static string[] Normalize(IEnumerable<string> rows)
{
    var list = rows.Select(r => r.Replace("\r", "").TrimEnd().Normalize(NormalizationForm.FormC)).ToList();
    while (list.Count > 0 && list[^1].Length == 0) list.RemoveAt(list.Count - 1);
    return [.. list];
}

static string BaseOnly(string s)
{
    var sb = new StringBuilder();
    foreach (var r in s.Normalize(NormalizationForm.FormD).EnumerateRunes())
    {
        var cat = Rune.GetUnicodeCategory(r);
        if (cat is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format) continue;
        if (r.Value is >= 0xFE00 and <= 0xFE0F or >= 0x1F3FB and <= 0x1F3FF) continue;
        sb.Append(r.ToString());
    }
    return sb.ToString().Replace(" ", "");   // widths may differ, so spacing does too
}

// Bottom-aligned: terminal.read trims trailing blank rows and then returns the last `rows` lines, which
// can include a line of scrollback when the screen's bottom row is blank. Compare the engine's rows
// against the same number of rows ending at the core's last non-blank line.
static (int Equal, int Total, int? FirstDiff) Score(string[] expected, string[] actual, bool baseOnly)
{
    var total = Math.Max(expected.Length, actual.Length);
    int equal = 0; int? first = null;
    for (var i = 0; i < total; i++)
    {
        var a = i < expected.Length ? expected[i] : "";
        var b = i < actual.Length ? actual[i] : "";
        if (baseOnly ? BaseOnly(a) == BaseOnly(b) : a == b) equal++;
        else first ??= i;
    }
    return (equal, total, first);
}

static string Show(string[] rows, int i) => i < rows.Length ? (rows[i].Length > 70 ? rows[i][..70] + "…" : rows[i]).Replace("`", "'") : "(none)";

static void Modes()
{
    const string E = "\x1b";
    (string Name, int Mode)[] modes = [
        ("cursor keys DECCKM", 1), ("cursor visible", 25), ("mouse X10/normal", 1000), ("mouse button-event", 1002),
        ("mouse any-event", 1003), ("focus events", 1004), ("SGR mouse", 1006), ("SGR pixel mouse", 1016),
        ("alt screen + save", 1049), ("bracketed paste", 2004), ("synchronized output", 2026),
        ("grapheme clusters", 2027), ("color-scheme reports", 2031), ("in-band resize", 2048), ("win32-input-mode", 9001),
    ];
    Console.WriteLine($"| Probe | {string.Join(" | ", Engines.Names)} |");
    Console.WriteLine($"|---|{string.Concat(Engines.Names.Select(_ => "---|"))}");

    string Probe(string engine, string setup, string query, Func<string, string> judge)
    {
        try
        {
            using var e = Engines.Create(engine, 80, 24);
            e.Feed(Encoding.UTF8.GetBytes(setup));
            e.Replies.Clear();
            e.Feed(Encoding.UTF8.GetBytes(query));
            return judge(e.Replies.ToString());
        }
        catch (Exception ex) { return "💥 " + ex.GetType().Name; }
    }

    void Row(string label, string setup, string query, Func<string, string> judge) =>
        Console.WriteLine($"| {label} | {string.Join(" | ", Engines.Names.Select(n => Probe(n, setup, query, judge)))} |");

    foreach (var (name, mode) in modes)
        Row($"{name} (?{mode}) set → DECRQM", $"{E}[?{mode}h", $"{E}[?{mode}$p", r =>
            r.Contains($"?{mode};1$y") || r.Contains($"?{mode};3$y") ? "✅" :
            r.Contains($"?{mode};0$y") ? "❌ unknown" :
            r.Contains($"?{mode};2$y") || r.Contains($"?{mode};4$y") ? "⚠️ not set" : r.Length == 0 ? "– no reply" : "? " + Esc(r));

    Row("kitty keyboard push 1 → query", $"{E}[>1u", $"{E}[?u", r => r.Contains("?1u") ? "✅" : r.Length == 0 ? "– no reply" : "? " + Esc(r));
    Row("DA1", "", $"{E}[c", r => r.StartsWith($"{E}[?") ? "✅ " + Esc(r) : r.Length == 0 ? "– no reply" : "? " + Esc(r));
    Row("XTVERSION", "", $"{E}[>0q", r => r.Length > 0 ? "✅ " + Esc(r.Length > 30 ? r[..30] : r) : "– no reply");

    (string Label, string Text, int Col, string Setup)[] widths = [
        ("CJK a中b", "a中b", 5, ""), ("emoji 👍", "👍", 3, ""), ("emoji + skin tone 👍🏽", "👍🏽", 3, ""),
        ("ZWJ family (2027 on)", "👨‍👩‍👧", 3, $"{E}[?2027h"), ("ZWJ family (2027 off)", "👨‍👩‍👧", 0, ""),
        ("e + combining acute", "é", 2, ""), ("✻ U+273B", "✻", 2, ""), ("⎿ U+23BF", "⎿", 2, ""),
        ("VS16 ❤️", "❤️", 3, $"{E}[?2027h"),
    ];
    foreach (var (label, text, col, setup) in widths)
        Row($"width: {label} → cursor col", setup + $"{E}[H{E}[2J" + text, $"{E}[6n", r =>
        {
            var m = System.Text.RegularExpressions.Regex.Match(r, @"\[(\d+);(\d+)R");
            if (!m.Success) return r.Length == 0 ? "– no reply" : "? " + Esc(r);
            var got = int.Parse(m.Groups[2].Value);
            return col == 0 ? $"col {got}" : got == col ? $"✅ {got}" : $"❌ {got} (want {col})";
        });
}

static string Esc(string s) => s.Replace("\x1b", "␛").Replace("|", "\\|");

static void Bench(string dir, int mib)
{
    var corpus = new MemoryStream();
    foreach (var f in Directory.GetFiles(dir, "*.vt").Order()) corpus.Write(File.ReadAllBytes(f));
    corpus.Write(Synthetic.AgentUi());
    var unit = corpus.ToArray();
    var data = new byte[mib * 1024 * 1024];
    for (var i = 0; i < data.Length; i += unit.Length) unit.AsSpan(0, Math.Min(unit.Length, data.Length - i)).CopyTo(data.AsSpan(i));

    Console.WriteLine($"Corpus: recordings + synthetic ({unit.Length:N0} bytes) repeated to {mib} MiB, fed in 16 KiB chunks at 120×40 with scrollback; best of 3\n");
    Console.WriteLine("| Engine | MiB/s | ms for 1 MiB | allocated per MiB |");
    Console.WriteLine("|---|---:|---:|---:|");
    foreach (var name in Engines.Names)
    {
        try
        {
            double best = double.MaxValue; long alloc = 0;
            for (var run = 0; run < 3; run++)
            {
                using var e = Engines.Create(name, 120, 40, scrollback: true);
                GC.Collect(); GC.WaitForPendingFinalizers();
                var before = GC.GetAllocatedBytesForCurrentThread();
                var sw = Stopwatch.StartNew();
                FeedChunked(e, data, 16 * 1024);
                sw.Stop();
                if (sw.Elapsed.TotalSeconds < best) { best = sw.Elapsed.TotalSeconds; alloc = GC.GetAllocatedBytesForCurrentThread() - before; }
            }
            Console.WriteLine($"| {name} | {mib / best:F1} | {best * 1000 / mib:F1} | {alloc / mib / 1024:N0} KiB |");
        }
        catch (Exception ex) { Console.WriteLine($"| {name} | 💥 {ex.GetType().Name}: {ex.Message} | | |"); }
    }
}
