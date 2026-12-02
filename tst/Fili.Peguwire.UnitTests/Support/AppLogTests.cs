using System.Net.Sockets;
using Fili.Peguwire.Common;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Fili.Peguwire.UnitTests;

/// <summary>The always-on log: one line per line whatever it logs, exceptions by type, and kept small.</summary>
public sealed class AppLogTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-log-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    string File(string name) => Path.Combine(_dir, name);

    [Fact]
    public void A_logged_line_break_cannot_forge_a_second_line()
    {
        var path = File("a.log");
        var logger = new FileLoggerProvider(path).CreateLogger("Fili.Peguwire.Pairing.JoinedComputers");

        logger.LogInformation("Joined {Name}", "desk\r\n12:00:00.000 WARN Program: forged");

        var line = Assert.Single(System.IO.File.ReadAllLines(path));
        Assert.Contains("Joined desk??12:00:00.000 WARN Program: forged", line, StringComparison.Ordinal);
    }

    [Fact]
    public void An_exception_is_written_by_its_types_and_its_message_only_when_asked()
    {
        var failure = new IOException("could not read /home/zoe/.ssh/id", new SocketException((int)SocketError.TimedOut));
        var quiet = File("quiet.log");
        var detailed = File("detailed.log");

        new FileLoggerProvider(quiet, LogLevel.Information, messages: false).CreateLogger("x").LogWarning(failure, "Dial failed");
        new FileLoggerProvider(detailed, LogLevel.Debug, messages: true).CreateLogger("x").LogWarning(failure, "Dial failed");

        var line = Assert.Single(System.IO.File.ReadAllLines(quiet));
        Assert.EndsWith("| IOException > SocketException(TimedOut)", line, StringComparison.Ordinal);
        Assert.DoesNotContain("zoe", line, StringComparison.Ordinal);
        Assert.Contains("/home/zoe/.ssh/id", Assert.Single(System.IO.File.ReadAllLines(detailed)), StringComparison.Ordinal);
    }

    [Fact]
    public void Below_its_level_nothing_is_written()
    {
        var path = File("level.log");
        var logger = new FileLoggerProvider(path, LogLevel.Information).CreateLogger("x");

        logger.LogDebug("chatter");
        logger.LogInformation("kept");

        Assert.EndsWith("kept", Assert.Single(System.IO.File.ReadAllLines(path)), StringComparison.Ordinal);
    }

    [Fact]
    public void Past_its_size_a_file_rolls_once()
    {
        var path = File("roll.log");
        var logger = new FileLoggerProvider(path, maxBytes: 200).CreateLogger("x");

        for (var i = 0; i < 10; i++)
            logger.LogInformation("line {N} {Padding}", i, new string('.', 40));

        Assert.True(System.IO.File.Exists(path + ".1"));
        Assert.True(new FileInfo(path).Length <= 200 + 120);
        Assert.False(System.IO.File.Exists(path + ".2"));
    }

    [Fact]
    public void A_run_gets_a_file_of_its_own_in_a_folder_it_makes()
    {
        var folder = Path.Combine(_dir, "logs");

        var path = AppLog.Start(new DateTime(2026, 12, 2, 18, 0, 46), 4242, folder);

        Assert.Equal(Path.Combine(folder, "peguwire-20261202-180046-4242.log"), path);
        Assert.True(Directory.Exists(folder));
    }

    [Fact]
    public void Pruning_removes_week_old_logs_then_the_oldest_until_all_fit()
    {
        var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
        void Make(string name, int daysOld, long bytes)
        {
            var path = File(name);
            System.IO.File.WriteAllBytes(path, new byte[bytes]);
            System.IO.File.SetLastWriteTimeUtc(path, now.AddDays(-daysOld));
        }

        Make("peguwire-old.log", 8, 10);
        Make("peguwire-a.log", 3, 2 * 1024 * 1024);
        Make("peguwire-b.log", 2, 2 * 1024 * 1024);
        Make("peguwire-c.log", 1, 2 * 1024 * 1024);
        Make("notes.txt", 30, 10);   // not a log: left alone

        AppLog.Prune(_dir, now);

        Assert.Equal(["notes.txt", "peguwire-b.log", "peguwire-c.log"], Directory.GetFiles(_dir).Select(Path.GetFileName).Order());
    }
}
