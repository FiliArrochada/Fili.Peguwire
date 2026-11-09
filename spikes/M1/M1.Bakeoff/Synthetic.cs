using System.Text;

namespace M1.Bakeoff;

/// <summary>Byte streams written to look like what coding agents draw: synchronized frames, truecolor, boxes, spinners, links, wide text.</summary>
static class Synthetic
{
    const string E = "\x1b";

    public static byte[] AgentUi()
    {
        var sb = new StringBuilder();
        sb.Append($"{E}[?25l");
        // A bordered header in a truecolor gradient.
        sb.Append($"{E}[?2026h");
        sb.Append(Gradient("╭" + new string('─', 60) + "╮")).Append("\r\n");
        sb.Append($"│ {E}[1m✻ Welcome{E}[22m  {E}[38;2;150;150;150mcwd: /work/project{E}[39m" + new string(' ', 28) + "│\r\n");
        sb.Append(Gradient("╰" + new string('─', 60) + "╯")).Append("\r\n");
        sb.Append($"{E}[?2026l");

        // Tool calls with status glyphs, a hyperlink, and wide text.
        sb.Append($"{E}[32m●{E}[39m Read({E}]8;;file:///work/project/src/app.cs{E}\\src/app.cs{E}]8;;{E}\\)\r\n");
        sb.Append($"  ⎿  Read {E}[1m120{E}[22m lines\r\n");
        sb.Append($"{E}[33m●{E}[39m Bash(dotnet test)\r\n");
        sb.Append($"  ⎿  {E}[38;2;255;95;95m✗ 2 failed{E}[39m, {E}[38;2;95;215;95m✓ 77 passed{E}[39m\r\n");
        sb.Append("● 中文の説明 — 한국어 — 👍🏽 👨‍👩‍👧 é ok\r\n");

        // A three-line status area redrawn in place, each frame synchronized.
        string[] spin = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"];
        sb.Append("\r\n\r\n\r\n");
        for (var i = 0; i < 40; i++)
        {
            sb.Append($"{E}[?2026h{E}[3A\r");
            sb.Append($"{E}[2K{E}[38;2;215;119;87m{spin[i % spin.Length]} Thinking… ({i / 10}s · ↑ {i * 37} tokens){E}[39m\r\n");
            sb.Append($"{E}[2K{E}[2m  esc to interrupt{E}[22m\r\n");
            sb.Append($"{E}[2K{E}[7m > {E}[27m type here" + new string(' ', i % 5) + "\r\n");
            sb.Append($"{E}[?2026l");
        }

        // Final prompt box, cursor shown.
        sb.Append($"{E}[3A\r{E}[J");
        sb.Append("╭" + new string('─', 60) + "╮\r\n");
        sb.Append("│ > " + new string(' ', 57) + "│\r\n");
        sb.Append("╰" + new string('─', 60) + "╯\r\n");
        sb.Append($"  {E}[2m? for shortcuts{E}[22m{E}[2A{E}[5G{E}[?25h");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    static string Gradient(string text)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            var t = i / (double)text.Length;
            sb.Append($"{E}[38;2;{(int)(215 - 100 * t)};{(int)(119 + 80 * t)};{(int)(87 + 150 * t)}m").Append(text[i]);
        }
        return sb.Append($"{E}[39m").ToString();
    }
}
