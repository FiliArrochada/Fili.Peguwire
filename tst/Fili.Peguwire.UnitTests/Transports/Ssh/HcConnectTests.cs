using System.Diagnostics;
using System.Text;

namespace Fili.Peguwire.UnitTests;

/// <summary>The helper a paired administrator's key runs (ADR-0022): its arguments, its command line, and the relay that is its whole job.</summary>
public sealed class HcConnectTests
{
    [Fact]
    public void Hc_and_session_are_read_in_any_order()
    {
        Assert.Equal((@"C:\hc.exe", "work"), HcConnect.Program.Parse(["--session", "work", "--hc", @"C:\hc.exe"]));
        Assert.Equal(((string?)null, (string?)null), HcConnect.Program.Parse([]));
        Assert.Equal(((string?)null, "default"), HcConnect.Program.Parse(["--session", "default", "--stray"]));
    }

    [Fact]
    public void The_command_line_splits_back_into_the_same_arguments()
    {
        if (!OperatingSystem.IsWindows())
            return;
        Assert.Equal(@"""C:\Program Files\hc.exe"" server start", HcConnect.Unelevated.CommandLine(@"C:\Program Files\hc.exe", ["server", "start"]));
        Assert.Equal(@"hc.exe ""a \""b\"""" ""c d\\"" """"", HcConnect.Unelevated.CommandLine("hc.exe", ["a \"b\"", @"c d\", ""]));
    }

    /// <summary>A stand-in for hc connect: echoes its input line by line, says something on stderr and exits 3 at the end of input.</summary>
    const string EchoScript =
        "$i = [Console]::In; while (($l = $i.ReadLine()) -ne $null) { [Console]::Out.WriteLine('echo ' + $l); [Console]::Out.Flush() }; [Console]::Error.Write('bye'); exit 3";

    [Fact]
    public async Task The_relay_carries_both_ways_and_gives_the_exit_code()
    {
        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("powershell.exe", ["-NoProfile", "-Command", EchoScript])
            : new ProcessStartInfo("sh", ["-c", "while read l; do echo \"echo $l\"; done; printf bye >&2; exit 3"]);
        start.UseShellExecute = false;
        start.RedirectStandardInput = start.RedirectStandardOutput = start.RedirectStandardError = true;
        using var child = new HcConnect.ProcessChild(Process.Start(start)!);

        await AssertEchoes(child);
    }

    [Fact]
    public async Task A_program_started_unelevated_is_relayed_through_its_pipes()
    {
        if (!OperatingSystem.IsWindows())
            return;
        var powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        using var child = HcConnect.Unelevated.Start(powershell, ["-NoProfile", "-Command", EchoScript]);

        await AssertEchoes(child);
    }

    static async Task AssertEchoes(HcConnect.IChild child)
    {
        using var input = new MemoryStream(Encoding.ASCII.GetBytes("one\ntwo\n"));
        using var output = new MemoryStream();
        using var error = new MemoryStream();

        var code = await Task.Run(() => HcConnect.Program.Relay(child, input, output, error)).WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(3, code);
        Assert.Equal(["echo one", "echo two"], Encoding.ASCII.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')));
        Assert.Equal("bye", Encoding.ASCII.GetString(error.ToArray()));
    }
}
