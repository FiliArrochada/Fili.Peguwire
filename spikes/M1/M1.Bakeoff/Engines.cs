using System.Text;

namespace M1.Bakeoff;

/// <summary>The smallest surface every candidate engine offers: feed bytes, read replies, read the screen.</summary>
interface IVtEngine : IDisposable
{
    string Name { get; }
    void Feed(ReadOnlySpan<byte> data);
    /// <summary>The visible rows as text (no trimming; callers normalise).</summary>
    string[] Screen();
    /// <summary>Everything the engine wanted to send back to the program (DA, DSR, DECRQM replies…).</summary>
    StringBuilder Replies { get; }
}

static class Engines
{
    public static readonly string[] Names = ["xterm.net", "devolutions", "royal-managed", "libghostty-vt"];

    public static IVtEngine Create(string name, int cols, int rows, bool scrollback = false) => name switch
    {
        "xterm.net" => new XTermNetEngine(cols, rows),
        "devolutions" => new DevolutionsEngine(cols, rows),
        "royal-managed" => new RoyalManagedEngine(cols, rows),
        "libghostty-vt" => new GhosttyEngine(cols, rows, scrollback),
        _ => throw new ArgumentException($"unknown engine {name}"),
    };
}

/// <summary>XTerm.NET: the engine inside Iciclecreek.Avalonia.Terminal (and SvcSystems.UI.Terminal).</summary>
sealed class XTermNetEngine : IVtEngine
{
    readonly XTerm.Terminal _t;
    public string Name => "xterm.net";
    public StringBuilder Replies { get; } = new();

    public XTermNetEngine(int cols, int rows)
    {
        _t = new XTerm.Terminal(new XTerm.Options.TerminalOptions { Cols = cols, Rows = rows });
        _t.DataReceived += (_, e) => Replies.Append(e.Data);
    }

    public void Feed(ReadOnlySpan<byte> data) => _t.Write(data);
    public string[] Screen() => _t.GetVisibleLines();
    public void Dispose() { }
}

/// <summary>Devolutions.Terminal.Core: the engine inside Devolutions.Terminal.Control.</summary>
sealed class DevolutionsEngine : IVtEngine
{
    readonly Devolutions.Terminal.Core.TerminalEngine _e;
    public string Name => "devolutions";
    public StringBuilder Replies { get; } = new();

    public DevolutionsEngine(int cols, int rows)
    {
        _e = new Devolutions.Terminal.Core.TerminalEngine(cols, rows);
        _e.ResponseReady += (_, b) => Replies.Append(Encoding.UTF8.GetString(b));
    }

    public void Feed(ReadOnlySpan<byte> data) => _e.Feed(data);

    public string[] Screen()
    {
        var rows = new string[_e.Rows];
        for (var y = 0; y < rows.Length; y++)
            rows[y] = _e.Buffer.GetText(0, y, _e.Columns - 1, y).TrimEnd('\r', '\n');
        return rows;
    }

    public void Dispose() => _e.Dispose();
}

/// <summary>RoyalTerminal's managed VT processor (its other backend is libghostty-vt, measured separately).</summary>
sealed class RoyalManagedEngine : IVtEngine
{
    readonly RoyalTerminal.Avalonia.Rendering.TerminalScreen _screen;
    readonly RoyalTerminal.Terminal.BasicVtProcessor _p;
    readonly int _rows;
    public string Name => "royal-managed";
    public StringBuilder Replies { get; } = new();

    public RoyalManagedEngine(int cols, int rows)
    {
        _rows = rows;
        _screen = new RoyalTerminal.Avalonia.Rendering.TerminalScreen(cols, rows);
        _p = new RoyalTerminal.Terminal.BasicVtProcessor(_screen) { ResponseCallback = b => Replies.Append(Encoding.UTF8.GetString(b)) };
    }

    public void Feed(ReadOnlySpan<byte> data) => _p.Process(data);

    public string[] Screen()
    {
        var rows = new string[_rows];
        var sb = new StringBuilder();
        for (var y = 0; y < _rows; y++)
        {
            sb.Clear();
            foreach (var cell in _screen.GetViewportRow(y).ReadOnlyCells)
                sb.Append(
                    !string.IsNullOrEmpty(cell.Grapheme) ? cell.Grapheme :
                    cell.Codepoint != 0 ? char.ConvertFromUtf32(cell.Codepoint) :
                    cell.Width == 0 ? "" :      // right half of a wide glyph
                    " ");                       // never written
            rows[y] = sb.ToString();
        }
        return rows;
    }

    public void Dispose() => _p.Dispose();
}

/// <summary>libghostty-vt through DeBlasis.GhosttyVt: the engine herdr-core itself uses for first paints and terminal.read.</summary>
sealed class GhosttyEngine : IVtEngine
{
    readonly Ghostty.Vt.Terminal _t;
    readonly int _rows;
    public string Name => "libghostty-vt";
    public StringBuilder Replies { get; } = new();

    public GhosttyEngine(int cols, int rows, bool scrollback)
    {
        _rows = rows;
        _t = new Ghostty.Vt.Terminal(cols, rows, o =>
        {
            // No scrollback when comparing screens, so the formatter's output is exactly the screen.
            o.MaxScrollbackLines = scrollback ? 10_000u : 0u;
            o.OnWritePty = b => Replies.Append(Encoding.UTF8.GetString(b));
        });
    }

    public void Feed(ReadOnlySpan<byte> data) => _t.VTWrite(data);

    public string[] Screen()
    {
        using var f = _t.CreateFormatter(Ghostty.Vt.Enums.FormatterFormat.PlainText, o => o.Trim = false);
        var lines = f.ToString().Split('\n');
        // The formatter emits history then the screen, and may omit trailing blank rows: skip the history.
        var start = Math.Min(_t.ScrollbackRows, lines.Length);
        var screen = lines[start..];
        return screen.Length >= _rows ? screen[.._rows] : [.. screen, .. Enumerable.Repeat("", _rows - screen.Length)];
    }

    public void Dispose() => _t.Dispose();
}
