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
    public void Typographic_single_quotes_are_doubled_too() =>
        Assert.Equal("'O‘‘Brien’’s ‚‚x‛‛'", AdminKeysScript.Quote("O‘Brien’s ‚x‛"));

    [Fact]
    public void A_path_with_a_typographic_quote_reaches_the_file_it_names()
    {
        if (!OperatingSystem.IsWindows())
            return;
        // PowerShell ends a single-quoted literal at ’ as at ': undoubled, the script names another file.
        var file = Path.Combine(Directory.CreateDirectory(Path.Combine(_dir, "O’Brien")).FullName, "administrators_authorized_keys");
        File.WriteAllText(file, "ssh-ed25519 AAAAother someone@box");
        var line = $"restrict,command=\"hc connect\" ssh-ed25519 AAAAphone {Tag}abc123:pixel";

        Run(AdminKeysScript.Append(file, line));

        Assert.Equal(["ssh-ed25519 AAAAother someone@box", line], File.ReadAllLines(file));
    }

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

    [Fact]
    public void Remove_and_set_command_leave_every_other_byte_as_it_was()
    {
        if (!OperatingSystem.IsWindows())
            return;
        // CRLF, a blank line, a comment and no newline at the end: none of them Peguwire's to change.
        var others = "# mine\r\nssh-ed25519 AAAAother someone@box\r\n\r\n";
        var phone = $"restrict,command=\"hc connect\" ssh-ed25519 AAAAphone {Tag}abc123:pixel\r\n";
        var last = "ssh-rsa AAAAlast last@box";
        File.WriteAllText(KeysFile, others + phone + last);

        Run(AdminKeysScript.SetCommand(KeysFile, Tag, "hc-connect"));
        Assert.Equal(others + phone.Replace("\"hc connect\"", "\"hc-connect\"") + last, File.ReadAllText(KeysFile));

        Run(AdminKeysScript.Remove(KeysFile, Tag, "abc123"));
        Assert.Equal(others + last, File.ReadAllText(KeysFile));
    }

    [Fact]
    public void A_byte_order_mark_stays()
    {
        if (!OperatingSystem.IsWindows())
            return;
        File.WriteAllText(KeysFile, $"ssh-ed25519 AAAAother someone@box\nrestrict,command=\"hc connect\" ssh-ed25519 AAAAphone {Tag}abc123:pixel\n",
            new System.Text.UTF8Encoding(true));

        Run(AdminKeysScript.Remove(KeysFile, Tag, "abc123"));

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }.Concat("ssh-ed25519 AAAAother someone@box\n"u8.ToArray()).ToArray(),
            File.ReadAllBytes(KeysFile));
    }

    [Fact]
    public void A_keys_file_that_cannot_be_written_stays_as_it_was()
    {
        if (!OperatingSystem.IsWindows())
            return;
        var text = $"ssh-ed25519 AAAAother someone@box\nrestrict,command=\"hc connect\" ssh-ed25519 AAAAphone {Tag}abc123:pixel\n";
        File.WriteAllText(KeysFile, text);
        // Nothing can be written where the new file goes, as on a full disk.
        Directory.CreateDirectory(KeysFile + ".peguwire-new");

        Assert.NotEqual(0, Exit(AdminKeysScript.Remove(KeysFile, Tag, "abc123")));
        Assert.Equal(text, File.ReadAllText(KeysFile));
        Assert.NotEqual(0, Exit(AdminKeysScript.SetCommand(KeysFile, Tag, "hc-connect")));
        Assert.Equal(text, File.ReadAllText(KeysFile));
    }

    static void Run(string script)
    {
        var (code, error) = RunScript(script);
        Assert.True(code == 0, error);
    }

    static int Exit(string script) => RunScript(script).Code;

    static (int Code, string Error) RunScript(string script)
    {
        var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, RedirectStandardError = true };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", AdminKeysScript.Encode(script) })
            start.ArgumentList.Add(a);
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, error);
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
