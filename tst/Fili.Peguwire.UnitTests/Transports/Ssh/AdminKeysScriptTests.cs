using System.Diagnostics;
using Fili.Peguwire.Transport.Ssh.Host;

namespace Fili.Peguwire.UnitTests;

/// <summary>The elevated step's scripts: values go in as literals, and only the phone's tagged line is removed.</summary>
public sealed class AdminKeysScriptTests : IDisposable
{
    const string Tag = "peguwire-device:";
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-adminkeys-").FullName;

    string KeysFile => Path.Combine(_dir, "administrators_authorized_keys");

    [Fact]
    public void A_single_quote_is_doubled_and_nothing_else_changes() =>
        Assert.Equal(@"'it''s ""C:\Program Files\hc.exe"" $x `n'", AdminKeysScript.Quote(@"it's ""C:\Program Files\hc.exe"" $x `n"));

    [Fact]
    public void A_key_line_with_a_newline_is_refused() =>
        Assert.Throws<ArgumentException>(() => AdminKeysScript.Append(KeysFile, "ssh-ed25519 AAAA\nssh-rsa BBBB"));

    [Fact]
    public void Append_then_remove_leave_the_other_lines_as_they_were()
    {
        if (!OperatingSystem.IsWindows())
            return;
        // An existing file: the script then leaves its ACL alone (a test cannot set Administrators-only).
        File.WriteAllText(KeysFile, "ssh-ed25519 AAAAother someone@box");
        var line = $"restrict,command=\"\\\"C:\\Program Files\\hc.exe\\\" connect --session it's\" ssh-ed25519 AAAAphone {Tag}abc123:pixel";

        Run(AdminKeysScript.Append(KeysFile, line));
        Assert.Equal(["ssh-ed25519 AAAAother someone@box", line], File.ReadAllLines(KeysFile));

        Run(AdminKeysScript.Remove(KeysFile, Tag, "abc"));      // another id's prefix: nothing goes
        Assert.Equal(2, File.ReadAllLines(KeysFile).Length);

        Run(AdminKeysScript.Remove(KeysFile, Tag, "abc123"));
        Assert.Equal(["ssh-ed25519 AAAAother someone@box"], File.ReadAllLines(KeysFile));
    }

    [Fact]
    public void Set_command_rewrites_only_the_tagged_lines_and_keeps_their_keys()
    {
        if (!OperatingSystem.IsWindows())
            return;
        string[] before =
        [
            "ssh-ed25519 AAAAother someone@box",
            $"restrict,command=\"\\\"C:\\Program Files\\hc.exe\\\" connect --session default\" ssh-ed25519 AAAAphone {Tag}abc123:pixel",
            "",
            $"restrict,command=\"hc connect --session default\" ssh-ed25519 AAAAtablet {Tag}def456:tab",
            "restrict,command=\"hc connect\" ssh-ed25519 AAAAmine not-a-device",
        ];
        File.WriteAllLines(KeysFile, before);
        var command = @"\""C:\Users\it's me\PeguwireBridge\current\Fili.Peguwire.Desktop.exe\"" hc-connect --session default";

        Run(AdminKeysScript.SetCommand(KeysFile, Tag, command));

        Assert.Equal(
        [
            before[0],
            $"restrict,command=\"{command}\" ssh-ed25519 AAAAphone {Tag}abc123:pixel",
            "",
            $"restrict,command=\"{command}\" ssh-ed25519 AAAAtablet {Tag}def456:tab",
            before[4],
        ], File.ReadAllLines(KeysFile));
    }

    [Fact]
    public void Set_command_on_a_missing_file_changes_nothing()
    {
        if (!OperatingSystem.IsWindows())
            return;
        Run(AdminKeysScript.SetCommand(KeysFile, Tag, "hc connect"));
        Assert.False(File.Exists(KeysFile));
    }

    static void Run(string script)
    {
        var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, RedirectStandardError = true };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", AdminKeysScript.Encode(script) })
            start.ArgumentList.Add(a);
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, error);
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
