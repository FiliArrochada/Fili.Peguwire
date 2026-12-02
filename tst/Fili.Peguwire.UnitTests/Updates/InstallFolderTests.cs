using System.Diagnostics;
using System.Text.RegularExpressions;
using Fili.Peguwire.Common;
using Fili.Peguwire.Updates;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Nothing Peguwire starts may work in the install folder: Windows will not rename or delete a folder a
/// running process works in, and Velopack renames it to update and deletes it to uninstall. A core
/// started from there, with its terminals' holders, once failed an update for weeks.
/// </summary>
public sealed partial class InstallFolderTests
{
    static readonly string Repo = RepoRoot();

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    /// <summary>
    /// The one child that keeps the folder it was given: the person's own status line, which the
    /// reporter wraps and which must run in the agent's folder, as it would unwrapped.
    /// </summary>
    static readonly string[] Inherits = [Path.Combine("Fili.Peguwire.Command", "Program.cs")];

    [GeneratedRegex(@"new\s+(System\.Diagnostics\.)?ProcessStartInfo\(")]
    private static partial Regex StartInfo();

    [Fact]
    public void Every_process_the_app_starts_is_given_a_working_folder()
    {
        var src = Path.Combine(Repo, "src");
        var missing = new List<string>();
        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(src, file);
            if (relative.Split(Path.DirectorySeparatorChar).Any(p => p is "obj" or "bin") || Inherits.Contains(relative))
                continue;
            var text = File.ReadAllText(file);
            foreach (Match m in StartInfo().Matches(text))
            {
                // The statement that makes it: up to the first line ending in a semicolon.
                var end = Regex.Match(text[m.Index..], @";\r?\n");
                var statement = end.Success ? text.Substring(m.Index, end.Index) : text[m.Index..];
                if (!statement.Contains("WorkingDirectory") && !statement.Contains(".Outside()"))
                    missing.Add($"{relative}:{text[..m.Index].Count(c => c == '\n') + 1}");
            }
        }

        Assert.True(missing.Count == 0, "Started without a working folder (it would inherit the app's): " + string.Join(", ", missing));
    }

    [Fact]
    public void The_unelevated_starts_name_a_folder_too()
    {
        // CreateProcessAsUser with a null folder inherits the caller's.
        var text = File.ReadAllText(Path.Combine(Repo, "src", "Fili.Peguwire.HcConnect", "Unelevated.cs"));
        var calls = Regex.Matches(text, @"if \(!CreateProcessAsUser\((?<args>[^;]*?)ref startup");
        Assert.Equal(2, calls.Count);
        Assert.All(calls, c => Assert.Contains("Program.Folder", c.Groups["args"].Value));
    }

    [Fact]
    public async Task A_child_started_outside_works_in_the_home_folder_not_the_callers()
    {
        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", ["/d", "/c", "cd"])
            : new ProcessStartInfo("/bin/sh", ["-c", "pwd"]);
        start.UseShellExecute = false;
        start.RedirectStandardOutput = true;
        using var child = Process.Start(start.Outside())!;
        var said = (await child.StandardOutput.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(20))).Trim();

        Assert.Equal(Path.TrimEndingDirectorySeparator(ChildFolder.Path), said, ignoreCase: OperatingSystem.IsWindows());
        Assert.NotEqual(Path.TrimEndingDirectorySeparator(Environment.CurrentDirectory), said, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_install_root_is_velopacks_root_and_only_for_an_installed_build()
    {
        var root = Path.Combine(Path.GetTempPath(), "Peguwire");
        Assert.Equal(root, InstallFolderUsers.Root(Path.Combine(root, "current") + Path.DirectorySeparatorChar));
        Assert.Null(InstallFolderUsers.Root(Path.Combine(root, "bin", "Debug")));
    }

    [Fact]
    public void Processes_working_in_the_install_folder_from_elsewhere_are_named()
    {
        var root = Path.Combine(Path.GetTempPath(), "AppData", "Local", "Peguwire");
        var current = Path.Combine(root, "current");
        var hc = Path.Combine(Path.GetTempPath(), "bin", "hc.exe");
        RunningProcess[] all =
        [
            new(10, "hc.exe", current, hc),                                                        // a holder that started there: missed by Velopack
            new(11, "pwsh.exe", (OperatingSystem.IsWindows() ? current.ToUpperInvariant() : current) + Path.DirectorySeparatorChar, "pwsh"), // its shell, any case on Windows
            new(12, "OpenConsole.exe", root, "OpenConsole.exe"),                                   // the root itself
            new(20, "Fili.Peguwire.Desktop.exe", current, Path.Combine(current, "x.exe")),         // run from inside: Velopack's to close
            new(21, "Fili.Peguwire.Desktop.exe", Path.Combine(root + "Bridge", "current"), null),  // the sibling PeguwireBridge is not inside
            new(22, "hc.exe", Path.GetTempPath(), hc),                                             // elsewhere
            new(23, "secret.exe", null, null),                                                     // unreadable
            new(30, "me.exe", current, hc),                                                        // this process, about to exit
        ];

        var users = InstallFolderUsers.Within(root, all, self: 30, ignoreCase: OperatingSystem.IsWindows());

        Assert.Equal([10, 11, 12], users.Select(u => u.Pid));
        Assert.Equal("hc.exe (10), pwsh.exe (11), OpenConsole.exe (12)", InstallFolderUsers.Describe(users));
    }
}
