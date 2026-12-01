#!/usr/bin/env dotnet
// Release notes from docs/versions/: the one place they are written (docs/versions/README.md says how).
//
// A version's page is the source of the GitHub release's notes and of the notes packed into the
// update (vpk --releaseNotes, which installed copies read from the feed). Both are rendered here, the
// same way: HTML comments dropped, empty sections left out, wrapped lines joined (a release body breaks
// at every newline) and relative links pointed at the files at the tag. The GitHub notes add which file
// to download. A page fails when it is missing, names another version, has nothing under What changed,
// holds raw HTML, has a section of another name or links to a file that does not exist.
//
//   dotnet run build/release-notes.cs -- --tag v0.2.0 --out <github.md> --package-out <package.md>
//   dotnet run build/release-notes.cs -- --version unreleased          (check the page being written)
//   dotnet run build/release-notes.cs -- --changed <paths> --messages <commit messages> [--exempt true]
//
// Options:
//   --version <v>        the page to read: a version, or unreleased; default: --tag's, or <Version> in
//                        Directory.Build.props
//   --tag <v...>         the release's tag: must be v<Version> from Directory.Build.props, which must be
//                        the page's version; links point at it (default: v<version>)
//   --out <file>         write the GitHub release's notes
//   --package-out <file> write the notes packed into the update
//   --android <true>     with --out: the Download table lists the Android APK (release.yml's android job
//                        renders the notes again with it once the APK is attached)
//   --promote <v>        with --version unreleased and --page-out: write the page as version <v>'s,
//                        comments and empty sections dropped (build/bump.cs)
//   --page-out <file>    where --promote writes
//   --changed <file>     CI: the paths a change touched, one a line. A change to src/ needs a line in
//                        docs/versions/unreleased.md (or in the page of a version whose tag does not
//                        exist yet, after build/bump.cs), unless a commit message has a line no-release-note
//   --messages <file>    CI: the change's commit messages
//   --exempt <true>      CI: the change is marked no-release-note another way (a pull request's label)
//   --repository <url>   default: https://github.com/FiliArrochada/Fili.Peguwire
//   --root <dir>         the repository; default: the one holding this file
#:property PublishAot=false

using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var options = Args.Parse(args, ["version", "tag", "out", "package-out", "promote", "page-out", "changed", "messages", "exempt", "repository", "root", "android"]);
var root = Path.GetFullPath(options.GetValueOrDefault("root") ?? Path.Combine(Path.GetDirectoryName(Here())!, ".."));
var versions = Path.Combine(root, "docs", "versions");
var repository = (options.GetValueOrDefault("repository") ?? "https://github.com/FiliArrochada/Fili.Peguwire").TrimEnd('/');

try
{
    if (options.GetValueOrDefault("changed") is { } changed)
        return CheckChange(changed);
    return Release();
}
catch (NotesException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

int Release()
{
    var tag = options.GetValueOrDefault("tag");
    var version = options.GetValueOrDefault("version") ?? (tag is not null ? tag.TrimStart('v') : PackageVersion());
    var unreleased = version == "unreleased";
    if (tag is not null)
    {
        // A tagged release documents the version it packs: tag, <Version> and page agree.
        var package = PackageVersion();
        if (tag != $"v{package}")
            throw new NotesException($"tag {tag} does not match <Version>{package}</Version> in Directory.Build.props.");
        if (version != package)
            throw new NotesException($"--version {version} is not the version being released, {package}.");
    }

    var file = Path.Combine(versions, (unreleased ? "unreleased" : version) + ".md");
    var page = Page.Read(file, unreleased ? "Unreleased" : version, allowEmpty: false);
    var linkTag = tag ?? (unreleased ? "master" : $"v{version}");
    var notes = page.Render(link => Link(link, linkTag));

    if (options.GetValueOrDefault("promote") is { } promoted)
    {
        if (!unreleased)
            throw new NotesException("--promote takes the unreleased page (--version unreleased).");
        Write(options.GetValueOrDefault("page-out") ?? throw new NotesException("--promote needs --page-out."), page.AsVersion(promoted));
    }
    if (options.GetValueOrDefault("package-out") is { } packageOut)
        Write(packageOut, notes);
    if (options.GetValueOrDefault("out") is { } output)
        Write(output, notes + "\n" + (options.GetValueOrDefault("android") == "true" ? WithAndroid(Downloads) : Downloads));
    Console.WriteLine($"docs/versions/{Path.GetFileName(file)}: notes for {(unreleased ? "the next version" : version)} are in order.");
    return 0;
}

// A change to what ships says so in unreleased.md, or says it needs no note.
int CheckChange(string changedFile)
{
    var changed = File.ReadAllLines(changedFile).Select(l => l.Trim().Replace('\\', '/')).Where(l => l.Length > 0).ToList();
    var shipped = changed.Where(Ships).ToList();
    if (changed.Contains("docs/versions/unreleased.md"))
        Page.Read(Path.Combine(versions, "unreleased.md"), "Unreleased", allowEmpty: true).Render(link => Link(link, "master"));
    // Between build/bump.cs and the tag, the version being made has its own page, and a late change's
    // line goes there: that page counts as the note, until its tag exists.
    var pending = changed.Select(PendingVersion).OfType<string>().ToList();
    foreach (var version in pending)
        Page.Read(Path.Combine(versions, version + ".md"), version, allowEmpty: false).Render(link => Link(link, "master"));
    if (shipped.Count == 0)
    {
        Console.WriteLine("Nothing that ships changed: no release note needed.");
        return 0;
    }
    if (changed.Contains("docs/versions/unreleased.md"))
    {
        Console.WriteLine("The change has its release note in docs/versions/unreleased.md.");
        return 0;
    }
    if (pending.Count > 0)
    {
        Console.WriteLine($"The change has its release note in docs/versions/{pending[0]}.md, a version not released yet.");
        return 0;
    }
    var messages = options.GetValueOrDefault("messages") is { } m ? File.ReadAllLines(m) : [];
    if (options.GetValueOrDefault("exempt") == "true" || messages.Any(l => l.Trim() == "no-release-note"))
    {
        Console.WriteLine("Marked no-release-note: the change needs no release note.");
        return 0;
    }
    throw new NotesException(
        $"This change touches what ships ({string.Join(", ", shipped.Take(5))}{(shipped.Count > 5 ? ", ..." : "")}) "
        + "but not docs/versions/unreleased.md, nor the page of a version not tagged yet. Add a line there, or, for a change nobody using Peguwire would notice, "
        + "a line no-release-note in a commit message (or the label on a pull request).");
}

// docs/versions/<version>.md whose tag v<version> does not exist yet: its version is being made.
string? PendingVersion(string path)
{
    var m = Regex.Match(path, @"^docs/versions/(\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)\.md$");
    if (!m.Success || !File.Exists(Path.Combine(versions, m.Groups[1].Value + ".md")))
        return null;
    return TagExists("v" + m.Groups[1].Value) ? null : m.Groups[1].Value;
}

// Asks git; when git cannot answer, the tag is taken as existing, so nothing is let through by mistake.
bool TagExists(string tag)
{
    try
    {
        using var git = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git", ["-C", root, "rev-parse", "-q", "--verify", $"refs/tags/{tag}"])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        git.StandardOutput.ReadToEnd();
        git.StandardError.ReadToEnd();
        git.WaitForExit();
        return git.ExitCode != 1;   // 0: it exists; 1: it does not; anything else: git could not tell
    }
    catch (System.ComponentModel.Win32Exception)
    {
        return true;
    }
}

// What a person runs: the app and the relay. A launch profile is the developer's.
static bool Ships(string path) =>
    path.StartsWith("src/", StringComparison.Ordinal) && !path.EndsWith("/Properties/launchSettings.json", StringComparison.Ordinal);

string PackageVersion() =>
    XDocument.Load(Path.Combine(root, "Directory.Build.props")).Descendants("Version").Select(v => v.Value.Trim()).FirstOrDefault(v => v != "")
    ?? throw new NotesException("Directory.Build.props has no <Version>.");

// A relative link points at the file at the tag; one to a file that does not exist fails.
string Link(string target, string tag)
{
    var hash = target.IndexOf('#');
    var (path, anchor) = hash < 0 ? (target, "") : (target[..hash], target[hash..]);
    var full = Path.GetFullPath(Path.Combine(versions, path));
    var relative = Path.GetRelativePath(root, full).Replace('\\', '/');
    if (relative.StartsWith("..", StringComparison.Ordinal) || !File.Exists(full) && !Directory.Exists(full))
        throw new NotesException($"a link leads to {target}, which is not a file in the repository.");
    return $"{repository}/{(Directory.Exists(full) ? "tree" : "blob")}/{tag}/{relative}{anchor}";
}

static void Write(string file, string text)
{
    var full = Path.GetFullPath(file);
    Directory.CreateDirectory(Path.GetDirectoryName(full)!);
    File.WriteAllText(full, text.ReplaceLineEndings("\n"), new UTF8Encoding(false));
}

static string Here([CallerFilePath] string path = "") => path;

// Which file to take, after the version's own notes on the GitHub release only: an installed copy
// already has its file.
partial class Program
{
    // Only on a release the android job attached an APK to (it needs the signing key's secrets): its row
    // goes under the Linux one.
    const string AndroidRow = "| Android 7 or later, ARM64 | **Peguwire-android-arm64.apk**: open it on the phone and allow installing from that source. To update, install the next one over it; Android keeps your computers. |";

    static string WithAndroid(string downloads)
    {
        var linux = downloads.IndexOf("| Linux, x64 |", StringComparison.Ordinal);
        var end = downloads.IndexOf('\n', linux);
        return downloads.Insert(end + 1, AndroidRow + "\n");
    }

    const string Downloads = """
        ## Download

        | System | File |
        |---|---|
        | Windows 10 or 11, x64 | **Peguwire-win-Setup.exe** installs it for you alone (no administrator needed) and keeps it up to date. **Peguwire-win-Portable.zip** runs from wherever you unpack it. |
        | Linux, x64 | **Peguwire.AppImage**: make it executable (`chmod +x Peguwire.AppImage`) and run it. It needs FUSE: `fuse3`, and `libfuse2` (`libfuse2t64` on Debian 13 and Ubuntu 24.04). |

        ### The relay

        A relay lets a device reach a computer when neither can reach the other directly: both dial out to a relay you run yourself, which passes only encrypted bytes. It also serves Peguwire's web page, so a browser can join through it. You do not need one to use Peguwire. To run one, see docs/relay.md in the repository:

        | Where | What |
        |---|---|
        | Docker (x64 or ARM64) | `docker pull ghcr.io/filiarrochada/peguwire-relay` |
        | Windows, x64 | **peguwire-relay-*-win-x64.zip** |
        | Linux, x64 or ARM64 | **peguwire-relay-*-linux-x64.tar.gz**, **peguwire-relay-*-linux-arm64.tar.gz** |

        Peguwire shows the terminals of Herdr Core, which is installed separately: Peguwire never installs, starts or updates it.

        The builds are not signed yet, so Windows may warn before the first start.

        The `.nupkg` and `releases.*.json` files are for Peguwire's own updates: installed copies fetch them from here. There is no need to download them.

        """;
}

sealed class NotesException(string message) : Exception(message);

// One version's page: a summary, What changed (Added, Improved, Fixed), and Before you update.
sealed class Page
{
    public static readonly string[] Changes = ["Added", "Improved", "Fixed"];
    const string WhatChanged = "What changed", BeforeYouUpdate = "Before you update";

    readonly string _name;
    readonly List<string> _summary;
    readonly List<(string Title, List<string> Lines)> _changes;
    readonly List<string> _before;

    Page(string name, List<string> summary, List<(string, List<string>)> changes, List<string> before) =>
        (_name, _summary, _changes, _before) = (name, summary, changes, before);

    public static Page Read(string file, string heading, bool allowEmpty)
    {
        var name = "docs/versions/" + Path.GetFileName(file);
        if (!File.Exists(file))
            throw new NotesException(heading == "Unreleased"
                ? $"{name} does not exist: it is where the next version's changes are written."
                : $"{name} does not exist: build/bump.cs makes it from unreleased.md.");
        var text = Regex.Replace(File.ReadAllText(file).ReplaceLineEndings("\n"), "<!--.*?-->", "", RegexOptions.Singleline);
        var lines = text.Split('\n').Select(l => l.TrimEnd()).ToList();
        if (lines.Count == 0 || lines[0] != "# " + heading)
            throw new NotesException($"{name} does not open with '# {heading}'.");
        if (RawHtml(text) is { } html)
            throw new NotesException($"{name} holds raw HTML ({html}): the notes are shown as Markdown, write it as Markdown.");

        List<string> summary = [], before = [];
        List<(string, List<string>)> changes = [];
        List<string>? into = summary;
        string? section = null;
        var fenced = false;
        foreach (var line in lines.Skip(1))
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
                fenced = !fenced;
            if (!fenced && line.StartsWith("## ", StringComparison.Ordinal))
            {
                var next = line[3..].Trim();
                into = (section, next) switch
                {
                    (null, WhatChanged) => null,
                    (WhatChanged, BeforeYouUpdate) => before,
                    _ => throw new NotesException($"{name}: '## {next}' is not a section here. A page has a summary, '## {WhatChanged}' and, if needed, '## {BeforeYouUpdate}', once each and in that order."),
                };
                section = next;
            }
            else if (!fenced && line.StartsWith("### ", StringComparison.Ordinal) && section == WhatChanged)
            {
                var title = line[4..].Trim();
                var at = Array.IndexOf(Changes, title);
                if (at < 0 || changes.Any(c => Array.IndexOf(Changes, c.Item1) >= at))
                    throw new NotesException($"{name}: '### {title}' under {WhatChanged}: the groups are {string.Join(", ", Changes)}, once each and in that order.");
                changes.Add((title, into = []));
            }
            else if (into is null)
            {
                if (line.Length > 0)
                    throw new NotesException($"{name}: under {WhatChanged}, everything goes in {string.Join(", ", Changes.Select(c => "'### " + c + "'"))}.");
            }
            else
                into.Add(line);
        }
        if (section is null)
            throw new NotesException($"{name} has no '## {WhatChanged}'.");
        if (!allowEmpty && !changes.Any(c => c.Item2.Any(IsItem)))
            throw new NotesException($"{name}: nothing is listed under {WhatChanged}: each change is an item ('- ...') under {string.Join(", ", Changes)}.");
        return new Page(name, summary, changes, before);
    }

    // The notes as released: no heading (the release names the version), empty sections left out.
    public string Render(Func<string, string> link)
    {
        var parts = new List<string>();
        if (Block(_summary) is { Length: > 0 } summary)
            parts.Add(summary);
        if (_changes.Where(c => Block(c.Lines).Length > 0).ToList() is { Count: > 0 } changes)
            parts.Add($"## {WhatChanged}\n\n" + string.Join("\n\n", changes.Select(c => $"### {c.Title}\n\n{Block(c.Lines)}")));
        if (Block(_before) is { Length: > 0 } before)
            parts.Add($"## {BeforeYouUpdate}\n\n{before}");
        var text = string.Join("\n\n", parts.Select(p => string.Join("\n", Unwrap(p.Split('\n'))))) + "\n";
        return Regex.Replace(text, @"(!?)\[([^\]]*)\]\((?!https?:|#|mailto:)([^)\s]+)\)",
            m => $"{m.Groups[1].Value}[{m.Groups[2].Value}]({(m.Groups[1].Value.Length > 0 ? link(m.Groups[3].Value).Replace("/blob/", "/raw/") : link(m.Groups[3].Value))})");
    }

    // The page as a released version's: the same text, comments and empty sections gone, lines kept as written.
    public string AsVersion(string version)
    {
        var parts = new List<string> { "# " + version };
        if (Block(_summary) is { Length: > 0 } summary)
            parts.Add(summary);
        parts.Add($"## {WhatChanged}");
        parts.AddRange(_changes.Where(c => Block(c.Lines).Length > 0).Select(c => $"### {c.Title}\n\n{Block(c.Lines)}"));
        if (Block(_before) is { Length: > 0 } before)
            parts.Add($"## {BeforeYouUpdate}\n\n{before}");
        return string.Join("\n\n", parts) + "\n";
    }

    static bool IsItem(string line) => Regex.IsMatch(line, @"^\s*([-*]|\d+\.) \S");

    // The lines without the blank ones round them, and no run of blank lines.
    static string Block(List<string> lines) =>
        Regex.Replace(string.Join("\n", lines).Trim('\n', ' '), @"\n{3,}", "\n\n");

    // HTML outside code would reach a page or the app as markup; Markdown is the only format here.
    static string? RawHtml(string text)
    {
        var prose = Regex.Replace(text, "```.*?```", "", RegexOptions.Singleline);
        prose = Regex.Replace(prose, "`[^`\n]*`", "");
        var match = Regex.Match(prose, @"</?[A-Za-z][A-Za-z0-9-]*(\s[^>]*)?/?>");
        return match.Success && !Regex.IsMatch(match.Value, @"^<(https?|mailto):") ? match.Value : null;
    }

    // Joins a paragraph's or list item's wrapped lines; headings, tables, quotes, list items and fenced
    // code start their own line.
    static IEnumerable<string> Unwrap(IEnumerable<string> lines)
    {
        var starts = new Regex(@"^(#|\||>|[-*] |\d+\. )");
        var output = new List<string>();
        var fenced = false;
        foreach (var line in lines)
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                fenced = !fenced;
                output.Add(line);
            }
            else if (fenced || line.Trim().Length == 0 || starts.IsMatch(line.TrimStart()) || output.Count == 0
                     || output[^1].Trim().Length == 0 || Regex.IsMatch(output[^1], @"^\s*(#|\||```)"))
                output.Add(line);
            else
                output[^1] += " " + line.Trim();
        }
        return output;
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
