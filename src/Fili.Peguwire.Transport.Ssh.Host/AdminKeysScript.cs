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
            Lines,
            "$body = -join ($parts | Where-Object { $c = $_.TrimEnd(\"`n\").TrimEnd(\"`r\"); -not ($c.Contains($mark + ':') -or $c.EndsWith($mark)) })",
            SwapIn);

    /// <summary>
    /// The file's lines with their own endings (<c>$text</c>, <c>$parts</c>): joined again, they give the
    /// file back byte for byte, so lines without the tag are never touched.
    /// </summary>
    const string Lines =
        "$text = [IO.File]::ReadAllText($f)\n" +
        "$parts = @([regex]::Split($text, '(?<=\\n)') | Where-Object { $_.Length -gt 0 })";

    /// <summary>
    /// Puts <c>$body</c> in place of the file, when it changed: written beside it, then swapped in with
    /// ReplaceFile, which keeps the file's ACL (sshd refuses a file others may change). A write that fails
    /// (a full disk) leaves the file as it was instead of cut short, with every administrator's key.
    /// </summary>
    const string SwapIn =
        "if ($body -ceq $text) { exit 0 }\n" +
        "$tmp = $f + '.peguwire-new'\n" +
        // ReadAllText drops a byte-order mark; a file that had one gets it back.
        "$head = [IO.File]::ReadAllBytes($f)\n" +
        "$bom = $head.Length -ge 3 -and $head[0] -eq 0xEF -and $head[1] -eq 0xBB -and $head[2] -eq 0xBF\n" +
        "try {\n" +
        "  [IO.File]::WriteAllText($tmp, $body, (New-Object Text.UTF8Encoding $bom))\n" +
        // PowerShell hands a .NET string parameter "" for $null, which Replace refuses as a backup name.
        "  [IO.File]::Replace($tmp, $f, [NullString]::Value)\n" +
        "} catch {\n" +
        "  if (Test-Path -LiteralPath $tmp -PathType Leaf) { Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue }\n" +
        "  throw\n" +
        "}";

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
            Lines,
            // The old command: from its opening quote to the first one not escaped with a backslash. A line
            // keeps its own ending.
            """$body = -join ($parts | ForEach-Object { $c = $_.TrimEnd("`n").TrimEnd("`r"); if ($c.Contains($mark) -and $c -match '^restrict,command="(?:[^"\\]|\\.)*"') { 'restrict,command="' + $command + '"' + $c.Substring($Matches[0].Length) + $_.Substring($c.Length) } else { $_ } })""",
            SwapIn);
    }

    /// <summary>The script as <c>-EncodedCommand</c> takes it (UTF-16LE, base64): no quoting through the command line.</summary>
    public static string Encode(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    /// <summary>
    /// A PowerShell single-quoted literal: only a single quote is special, written twice. PowerShell takes
    /// the typographic ‘ ’ ‚ ‛ as single quotes too, so a path such as <c>O’Brien</c> would end the literal.
    /// </summary>
    public static string Quote(string value) =>
        "'" + string.Concat(value.Select(c => c is '\'' or '‘' or '’' or '‚' or '‛' ? $"{c}{c}" : $"{c}")) + "'";

    /// <summary>The lines as one script that stops at the first error.</summary>
    internal static string Script(params string[] lines) =>
        "$ErrorActionPreference = 'Stop'\n" + string.Join("\n", lines) + "\n";
}
