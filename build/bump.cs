#!/usr/bin/env dotnet
// Makes the next version: the release's notes become its page, and <Version> moves to it.
//
//   1. Checks the version (x.y.z or x.y.z-pre, above <Version> in Directory.Build.props, no page and no
//      tag of that name yet) and docs/versions/unreleased.md (build/release-notes.cs: its shape, and at
//      least one change listed).
//   2. Saves that page as docs/versions/<version>.md without its comments and empty groups, adds its row
//      to docs/versions/README.md, sets <Version>, and starts a fresh unreleased.md.
//
// Every check runs before anything is written, and a failed write puts back every file it had changed,
// so the repository is never left half bumped. It commits and tags nothing: commit, then push the tag
// v<version> to release (.github/workflows/release.yml).
//
//   dotnet run build/bump.cs -- --version 0.2.0
//
// Options:
//   --version <v>   the version to make (required)
//   --root <dir>    the repository; default: the one holding this file
#:property PublishAot=false

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var options = Args.Parse(args, ["version", "root"]);
var version = options.GetValueOrDefault("version") ?? throw new ArgumentException("--version is required (--help lists the options)");
var build = Path.GetDirectoryName(Here())!;
var root = Path.GetFullPath(options.GetValueOrDefault("root") ?? Path.Combine(build, ".."));
var props = Path.Combine(root, "Directory.Build.props");
var versions = Path.Combine(root, "docs", "versions");
var unreleased = Path.Combine(versions, "unreleased.md");
var index = Path.Combine(versions, "README.md");
var page = Path.Combine(versions, version + ".md");

// 1. Everything that can refuse, before any file changes.
if (SemVer.Parse(version) is not { } next)
    return Fail($"{version} is not a version: x.y.z, or x.y.z-pre for a pre-release.");
var current = XDocument.Load(props).Descendants("Version").Select(v => v.Value.Trim()).FirstOrDefault(v => v != "");
if (current is null || SemVer.Parse(current) is not { } now)
    return Fail("Directory.Build.props has no <Version> to move on from.");
if (next.CompareTo(now) <= 0)
    return Fail($"{version} is not above the current version, {current}.");
if (File.Exists(page))
    return Fail($"docs/versions/{version}.md already exists: that version has its notes.");
if (Run("git", ["tag", "--list", "v" + version], root) is { Code: 0, Output: var tags } && tags.Trim().Length > 0)
    return Fail($"tag v{version} already exists.");
var propsText = File.ReadAllText(props);
var versionElement = new Regex($@"<Version>\s*{Regex.Escape(current)}\s*</Version>");
if (versionElement.Matches(propsText).Count != 1)
    return Fail("Directory.Build.props should hold <Version> once.");
if (!File.Exists(index))
    return Fail("docs/versions/README.md, the list of versions, does not exist.");
var indexText = File.ReadAllText(index);
var newline = indexText.Contains("\r\n") ? "\r\n" : "\n";
if (!UnreleasedRow.IsMatch(indexText))
    return Fail("docs/versions/README.md has no '| *[Unreleased](unreleased.md)* |' row to put the new version under.");

var promoted = Path.Combine(Path.GetTempPath(), $"peguwire-bump-{Guid.NewGuid():N}.md");
try
{
    if (Run("dotnet", ["run", Path.Combine(build, "release-notes.cs"), "--", "--root", root, "--version", "unreleased",
            "--promote", version, "--page-out", promoted], root) is { Code: not 0 } check)
        return Fail(check.Output.Trim());
    var pageText = File.ReadAllText(promoted);

    var before = pageText.Contains("\n## Before you update\n") ? $"[Read first]({version}.md#before-you-update)" : "Nothing to do";
    // The newest release is in bold: the last one loses it, the new one goes under Unreleased.
    var newIndex = Regex.Replace(indexText, @"^\| \*\*\[([^\]]+)\]\(([^)]+)\)\*\* \|", "| [$1]($2) |", RegexOptions.Multiline);
    var below = UnreleasedRow.Match(newIndex);
    newIndex = newIndex.Insert(below.Index + below.Length, $"| **[{version}]({version}.md)** | {before} |{newline}");

    // 2. Write each file beside itself, then move it into place; on any failure put every one back.
    Transaction.Apply([
        (page, pageText.ReplaceLineEndings(newline)),
        (unreleased, Fresh.ReplaceLineEndings(newline)),
        (props, versionElement.Replace(propsText, $"<Version>{version}</Version>")),
        (index, newIndex),
    ]);
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException)
{
    return Fail($"nothing changed: {e.Message}");
}
finally
{
    File.Delete(promoted);
}

Console.WriteLine($"""
    Version {version}: docs/versions/{version}.md, its row in docs/versions/README.md, <Version> in
    Directory.Build.props and a fresh docs/versions/unreleased.md. Next: commit, then push the tag v{version}.
    """);
return 0;

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

static string Here([CallerFilePath] string path = "") => path;

static (int Code, string Output) Run(string program, string[] arguments, string folder)
{
    var start = new ProcessStartInfo(program) { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (var a in arguments) start.ArgumentList.Add(a);
    try
    {
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }
    catch (System.ComponentModel.Win32Exception)
    {
        return (-1, $"{program} could not be started");
    }
}

partial class Program
{
    static readonly Regex UnreleasedRow = new(@"^\| \*\[Unreleased\]\(unreleased\.md\)\* \|.*$\r?\n", RegexOptions.Multiline);

    // The page the next version's notes are written in (docs/versions/README.md has the rules).
    const string Fresh = """
        # Unreleased

        <!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
        version's. A sentence or two of summary, then each change as one item with a bold headline under
        Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
        do first. The rules are in README.md. -->

        ## What changed

        ### Added

        ### Improved

        ### Fixed

        ## Before you update

        """;
}

// Writes several files together: each is written beside itself and moved into place, and if any step
// fails every file is put back as it was (a new one deleted).
static class Transaction
{
    public static void Apply(IReadOnlyList<(string Path, string Text)> files)
    {
        var originals = files.Select(f => (f.Path, Bytes: File.Exists(f.Path) ? File.ReadAllBytes(f.Path) : null)).ToList();
        var done = 0;
        try
        {
            foreach (var (path, text) in files)
            {
                var staged = path + ".bump-tmp";
                File.WriteAllText(staged, text, new UTF8Encoding(false));
                File.Move(staged, path, overwrite: true);
                done++;
            }
        }
        catch
        {
            foreach (var (path, bytes) in originals.Take(done + 1))
            {
                if (File.Exists(path + ".bump-tmp")) File.Delete(path + ".bump-tmp");
                if (bytes is null) { if (File.Exists(path)) File.Delete(path); }
                else File.WriteAllBytes(path, bytes);
            }
            throw;
        }
    }
}

readonly record struct SemVer(int Major, int Minor, int Patch, string[] Pre) : IComparable<SemVer>
{
    public static SemVer? Parse(string text)
    {
        var m = Regex.Match(text, @"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-((?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*))*))?$");
        if (!m.Success || !int.TryParse(m.Groups[1].Value, out var major) || !int.TryParse(m.Groups[2].Value, out var minor)
            || !int.TryParse(m.Groups[3].Value, out var patch))
            return null;
        return new SemVer(major, minor, patch, m.Groups[4].Success ? m.Groups[4].Value.Split('.') : []);
    }

    // SemVer's order: a pre-release comes before its release; numeric identifiers below text ones.
    public int CompareTo(SemVer other)
    {
        var c = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        if (c != 0) return c;
        if (Pre.Length == 0 || other.Pre.Length == 0)
            return Pre.Length == other.Pre.Length ? 0 : Pre.Length == 0 ? 1 : -1;
        for (var i = 0; i < Math.Min(Pre.Length, other.Pre.Length); i++)
        {
            var (a, b) = (Pre[i], other.Pre[i]);
            var (an, bn) = (long.TryParse(a, out var x), long.TryParse(b, out var y));
            c = an && bn ? x.CompareTo(y) : an ? -1 : bn ? 1 : string.CompareOrdinal(a, b);
            if (c != 0) return c;
        }
        return Pre.Length.CompareTo(other.Pre.Length);
    }
}

// --name value options; --help prints this file's header.
static class Args
{
    public static Dictionary<string, string> Parse(string[] args, string[] names, [CallerFilePath] string file = "")
    {
        var result = new Dictionary<string, string>();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "-h" or "--help" or "-?")
            {
                foreach (var line in File.ReadLines(file).Skip(1).TakeWhile(l => l.StartsWith("//")))
                    Console.WriteLine(line.Length > 3 ? line[3..] : "");
                Environment.Exit(0);
            }
            var name = args[i].StartsWith("--") ? args[i][2..] : null;
            if (name is null || !names.Contains(name)) throw new ArgumentException($"unknown argument {args[i]} (--help lists them)");
            if (i + 1 >= args.Length) throw new ArgumentException($"--{name} needs a value");
            result[name] = args[++i];
        }
        return result;
    }
}
