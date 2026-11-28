using System.Text;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>
/// The PowerShell a computer runs elevated (one UAC prompt) to change Windows'
/// <c>administrators_authorized_keys</c>, the only keys file sshd reads for an administrator account
/// by default. Values go in as single-quoted literals, so nothing in them is run. Only lines tagged
/// <c>peguwire-device:&lt;id&gt;</c> are ever removed; the file keeps its ACL (sshd refuses a file others
/// may change), and a new file gets Administrators and SYSTEM only.
/// </summary>
public static class AdminKeysScript
{
    /// <summary>Appends <paramref name="line"/> to <paramref name="file"/>, creating it locked down when missing.</summary>
    public static string Append(string file, string line)
    {
        if (line.Contains('\n') || line.Contains('\r'))
            throw new ArgumentException("A key line is one line.", nameof(line));
        return Script(
            $"$f = {Quote(file)}",
            $"$line = {Quote(line)}",
            "if (-not (Test-Path -LiteralPath $f)) {",
            "  New-Item -ItemType File -Force -Path $f | Out-Null",
            "  icacls $f /inheritance:r /grant '*S-1-5-32-544:F' '*S-1-5-18:F' | Out-Null",
            "  if ($LASTEXITCODE -ne 0) { exit 3 }",
            "}",
            "$text = [IO.File]::ReadAllText($f)",
            "$sep = if ($text.Length -gt 0 -and -not $text.EndsWith(\"`n\")) { \"`n\" } else { '' }",
            "[IO.File]::AppendAllText($f, $sep + $line + \"`n\", (New-Object Text.UTF8Encoding $false))");
    }

    /// <summary>Removes the line tagged for device <paramref name="id"/> from <paramref name="file"/>; nothing else.</summary>
    public static string Remove(string file, string tag, string id) =>
        Script(
            $"$f = {Quote(file)}",
            $"$mark = {Quote($" {tag}{id}")}",
            "if (-not (Test-Path -LiteralPath $f)) { exit 0 }",
            "$keep = [IO.File]::ReadAllLines($f) | Where-Object { $_.Length -gt 0 -and -not $_.Contains($mark + ':') -and -not $_.EndsWith($mark) }",
            "$body = if ($keep) { ($keep -join \"`n\") + \"`n\" } else { '' }",
            "[IO.File]::WriteAllText($f, $body, (New-Object Text.UTF8Encoding $false))");

    /// <summary>
    /// Gives every line tagged <paramref name="tag"/> in <paramref name="file"/> the forced command
    /// <paramref name="command"/> (as it goes between <c>command="</c> and <c>"</c>), keeping its key and
    /// tag; every other line stays as it is (ADR-0022: keys paired before the <c>hc-connect</c> helper).
    /// </summary>
    public static string SetCommand(string file, string tag, string command)
    {
        if (command.Contains('\n') || command.Contains('\r'))
            throw new ArgumentException("A command is one line.", nameof(command));
        return Script(
            $"$f = {Quote(file)}",
            $"$mark = {Quote($" {tag}")}",
            $"$command = {Quote(command)}",
            "if (-not (Test-Path -LiteralPath $f)) { exit 0 }",
            // The old command: from its opening quote to the first one not escaped with a backslash.
            """$lines = @([IO.File]::ReadAllLines($f) | ForEach-Object { if ($_.Contains($mark) -and $_ -match '^restrict,command="(?:[^"\\]|\\.)*"') { 'restrict,command="' + $command + '"' + $_.Substring($Matches[0].Length) } else { $_ } })""",
            "$body = if ($lines.Count -gt 0) { ($lines -join \"`n\") + \"`n\" } else { '' }",
            "[IO.File]::WriteAllText($f, $body, (New-Object Text.UTF8Encoding $false))");
    }

    /// <summary>The script as <c>-EncodedCommand</c> takes it (UTF-16LE, base64): no quoting through the command line.</summary>
    public static string Encode(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    /// <summary>A PowerShell single-quoted literal: only <c>'</c> is special, written twice.</summary>
    public static string Quote(string value) => "'" + value.Replace("'", "''") + "'";

    /// <summary>The lines as one script that stops at the first error.</summary>
    internal static string Script(params string[] lines) =>
        "$ErrorActionPreference = 'Stop'\n" + string.Join("\n", lines) + "\n";
}
