using System.Buffers;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using HerdrNet;
using HerdrNet.Model;

namespace M1.Bakeoff;

sealed record Step(int DelayMs, string Input);

sealed record Scenario(string Name, TerminalRunOptions Run, Step[] Script, string? AfterRead = null);

sealed record RecordingMeta(string Name, int Cols, int Rows, string CoreScreen, long Bytes, double Seconds);

/// <summary>
/// Runs real programs in a scratch core, records the attach stream byte for byte, then asks the core
/// for its own reading of the screen (terminal.read, rendered by libghostty-vt inside herdr-core).
/// </summary>
static class Recorder
{
    public const int Cols = 120, Rows = 40;

    public static IEnumerable<Scenario> Scenarios(string synthPath, string? repo)
    {
        yield return new("pwsh", new TerminalRunOptions(), [
            new(1500, "Get-ChildItem -Force $env:SystemRoot | Select-Object -First 25\r"),
            new(1500, "Get-Process | Sort-Object CPU -Descending | Select-Object -First 12 | Format-Table -AutoSize\r"),
            new(1500, "Write-Host 'truecolor' -ForegroundColor Magenta; '中文 日本語 한국어 👍🏽 é'\r"),
            new(1000, "$PSStyle.Foreground.FromRgb(255,128,0) + 'orange' + $PSStyle.Reset\r"),
            new(800, "Get-Chi"),   // leaves PSReadLine's prediction / completion on screen
        ]);

        var vim = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "usr", "bin", "vim.exe");
        if (File.Exists(vim))
            yield return new("vim", new TerminalRunOptions { Argv = [vim, "-u", "NONE", "-N", "-c", "syntax on", "-c", "set number"] }, [
                new(1500, "i"),
                new(300, "hello from vim\r中文 wide 👍 text\r"),
                new(300, "\x1b"),
                new(300, ":split\r"),
                new(300, ":vsplit\r"),
                new(300, "ithird pane\x1b"),
            ], AfterRead: ":qa!\r");

        yield return new("synthetic-agent", new TerminalRunOptions
        {
            // The console must be on UTF-8 (65001), or ConPTY decodes the raw bytes with the OEM code page.
            Argv = ["pwsh", "-NoProfile", "-Command", $"[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); $b=[IO.File]::ReadAllBytes('{synthPath}'); $o=[Console]::OpenStandardOutput(); $o.Write($b,0,$b.Length); $o.Flush(); Start-Sleep 30"],
        }, [new(3000, "")]);

        if (repo is not null)
            yield return new("git-log", new TerminalRunOptions
            {
                Argv = ["git", "-C", repo, "--no-pager", "log", "--graph", "--color=always", "--decorate", "--stat", "-n", "300"],
                Keep = true,
            }, [new(4000, "")]);
    }

    public static async Task RecordAllAsync(string session, string outDir, string? repo, string? only)
    {
        Directory.CreateDirectory(outDir);
        var synth = Path.Combine(outDir, "synthetic-agent.input");
        await File.WriteAllBytesAsync(synth, Synthetic.AgentUi());

        await using var core = await HerdrConnection.ConnectAsync(session);
        Console.WriteLine($"herdr-core {core.Hello.Version} session={session}");
        foreach (var s in Scenarios(synth, repo))
        {
            if (only is not null && s.Name != only) continue;
            var meta = await RecordAsync(core, s, outDir);
            Console.WriteLine($"{s.Name,-18} {meta.Bytes,10:N0} bytes in {meta.Seconds:F1}s");
        }
    }

    static async Task<RecordingMeta> RecordAsync(HerdrConnection core, Scenario s, string outDir)
    {
        var run = s.Run with
        {
            Name = $"m1-{s.Name}-{Environment.ProcessId}",
            Labels = new Dictionary<string, string> { ["m1.bakeoff"] = "1" },
            Size = new InitialSize { Cols = Cols, Rows = Rows },
            Env = new Dictionary<string, string> { ["COLORTERM"] = "truecolor" },
        };
        var started = await core.Terminals.RunAsync(run);
        var sw = Stopwatch.StartNew();
        try
        {
            await using var stream = await core.Terminals.AttachAsync(started.Address, new TerminalAttachOptions { Cols = Cols, Rows = Rows });
            var bytes = new MemoryStream();
            var last = Stopwatch.StartNew();
            using var stop = new CancellationTokenSource();
            var pump = Task.Run(async () =>
            {
                try
                {
                    while (true)
                    {
                        var r = await stream.Output.ReadAsync(stop.Token);
                        foreach (var seg in r.Buffer) bytes.Write(seg.Span);
                        if (!r.Buffer.IsEmpty) lock (last) last.Restart();
                        stream.Output.AdvanceTo(r.Buffer.End);
                        if (r.IsCompleted) return;
                    }
                }
                catch (OperationCanceledException) { }
            });

            foreach (var step in s.Script)
            {
                await Task.Delay(step.DelayMs);
                if (step.Input.Length > 0) await stream.WriteInputAsync(Encoding.UTF8.GetBytes(step.Input));
            }
            // Quiet for 1.5 s (or 30 s at most): the screen has settled.
            var deadline = Stopwatch.StartNew();
            while (deadline.Elapsed < TimeSpan.FromSeconds(30))
            {
                await Task.Delay(250);
                lock (last) if (last.Elapsed > TimeSpan.FromMilliseconds(1500)) break;
            }

            var screen = await core.Terminals.ReadAsync(started.Address, lines: 0);
            if (s.AfterRead is not null) await stream.WriteInputAsync(Encoding.UTF8.GetBytes(s.AfterRead));
            stop.Cancel();
            await pump;

            var meta = new RecordingMeta(s.Name, Cols, Rows, screen.Text, bytes.Length, sw.Elapsed.TotalSeconds);
            await File.WriteAllBytesAsync(Path.Combine(outDir, s.Name + ".vt"), bytes.ToArray());
            await File.WriteAllTextAsync(Path.Combine(outDir, s.Name + ".json"), JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true }));
            return meta;
        }
        finally
        {
            try { await core.Terminals.KillAsync(started.Address); } catch (HerdrRpcException) { /* already finished */ }
        }
    }
}
