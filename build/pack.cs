#!/usr/bin/env dotnet
// Builds Peguwire's installer and update packages with Velopack (packId Peguwire) for one OS.
//
//   1. Publishes the app self-contained for the runtime, in Release, into artifacts/publish/<runtime>.
//   2. Writes the third-party notices for that build (build/notices.cs) into its output; for
//      win-x64 also THIRD-PARTY-NOTICES.md at the repository root, the committed copy. Publishes the
//      browser head into its browser/ folder, which the web gateway serves (ADR-0019); on Windows,
//      mstsc's Remote Desktop plug-in into rdp/ and the hc connect helper as one file into hcconnect/
//      (both NativeAOT, which needs Visual Studio's C++ build tools), and Microsoft's C++ runtime beside
//      whisper.cpp (voice input), from the same tools' redistributable files.
//   3. Packs it with vpk (pinned in dotnet-tools.json) into artifacts/releases. Windows:
//      Peguwire-win-Setup.exe (per-user, no admin) and a portable zip. Linux: Peguwire.AppImage, and
//      Peguwire-linux-arm64.AppImage on its own channel. Every OS: full and delta packages and its feed
//      files (releases.<channel>.json: win, linux, linux-arm64, osx) to upload. The
//      version's notes (docs/versions/<version>.md, through build/release-notes.cs) go into the feed,
//      as Markdown, for installed copies to read; required with --tag.
//
// Windows and Linux packages are made from Windows (vpk's [linux] directive). macOS packages are
// made only on a Mac: vpk cannot pack (or sign and notarise) an app bundle from another OS.
// The installers never install, start or update Herdr Core (ADR-0003); the app's settings are
// not touched by install, update or uninstall.
//
//   dotnet run build/pack.cs -- --update-url https://github.com/<owner>/<repo>
//   dotnet run build/pack.cs -- --runtime linux-x64 --update-url https://github.com/<owner>/<repo>
//
// Options:
//   --runtime <rid>          win-x64 (default), linux-x64, linux-arm64, osx-arm64 or osx-x64
//   --version <version>      release version; default: <Version> in Directory.Build.props
//   --update-url <url>       where installed copies look for updates: a GitHub repository URL (its
//                            releases) or a plain feed URL or folder. None: this build never checks
//   --terminal-src <clone>   build the terminal control from a devolutions-terminal clone instead of the
//                            published package (only to work on the control); default: the
//                            DevolutionsTerminalSrc environment variable
//   --tag <name>             the release's git tag (the release workflow passes it): refuses unless it is
//                            v<version>, so a tag never publishes a build that calls itself something else
#:property PublishAot=false

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Xml.Linq;

var options = Args.Parse(args, ["runtime", "version", "update-url", "terminal-src", "tag"]);
var runtime = options.GetValueOrDefault("runtime") ?? "win-x64";
string[] runtimes = ["win-x64", "linux-x64", "linux-arm64", "osx-arm64", "osx-x64"];
if (!runtimes.Contains(runtime)) throw new ArgumentException($"--runtime must be one of {string.Join(", ", runtimes)}");
var updateUrl = options.GetValueOrDefault("update-url") ?? "";
var terminalSrc = options.GetValueOrDefault("terminal-src") ?? Environment.GetEnvironmentVariable("DevolutionsTerminalSrc");

var build = Path.GetDirectoryName(Here())!;
var repo = Path.GetDirectoryName(build)!;
var os = runtime.Split('-')[0];          // win, linux, osx: also vpk's directive
// The Velopack channel, the feed's suffix: the OS, except linux-arm64, which has its own so it never
// meets x64's feed or AppImage (owner, 2026-12-14; permanent once published: installed copies follow it).
var channel = runtime == "linux-arm64" ? "linux-arm64" : os;
var hostOs = OperatingSystem.IsMacOS() ? "osx" : OperatingSystem.IsLinux() ? "linux" : "win";
if (os == "osx" && hostOs != "osx")
    return Fail("macOS packages are made on a Mac: vpk cannot build, sign or notarise an app bundle from another OS.");
var version = options.GetValueOrDefault("version")
    ?? XDocument.Load(Path.Combine(repo, "Directory.Build.props")).Descendants("Version").Select(v => v.Value).First(v => v != "");
if (options.GetValueOrDefault("tag") is { } tag && tag != $"v{version}")
    return Fail($"tag {tag} does not match version {version}: the tag must be v<Version> from Directory.Build.props.");
var publish = Path.Combine(repo, "artifacts", "publish", runtime);
var releases = Path.Combine(repo, "artifacts", "releases");
var mainExe = os == "win" ? "Fili.Peguwire.Desktop.exe" : "Fili.Peguwire.Desktop";

// The version's notes from its page (build/release-notes.cs, the same text as the GitHub release's),
// packed for installed copies to read. A tagged release must have them; a local pack of a version with
// no page goes without.
string? notes = null;
if (options.ContainsKey("tag") || File.Exists(Path.Combine(repo, "docs", "versions", version + ".md")))
{
    notes = Path.Combine(repo, "artifacts", "release-notes", $"{version}.package.md");
    List<string> notesArgs = ["run", Path.Combine(build, "release-notes.cs"), "--", "--version", version, "--package-out", notes];
    if (options.GetValueOrDefault("tag") is { } t) notesArgs.AddRange(["--tag", t]);
    if (Run.Inherit("dotnet", notesArgs, repo) != 0) return Fail("release notes failed: see docs/versions/README.md");
}
else Console.Error.WriteLine($"WARNING: No docs/versions/{version}.md: packing without release notes.");

// The releases folder accumulates versions (deltas are made against the previous one), and vpk refuses
// a version it already holds.
var feed = Path.Combine(releases, $"releases.{channel}.json");
if (File.Exists(feed) && JsonNode.Parse(File.ReadAllText(feed))?["Assets"] is JsonArray held
    && held.Any(a => (string?)a?["Version"] == version))
    return Fail($"artifacts/releases already holds {channel} {version}: raise <Version> in Directory.Build.props, or delete artifacts/releases to start over.");

if (Directory.Exists(publish)) Directory.Delete(publish, recursive: true);
List<string> publishArgs = ["publish", "src/Fili.Peguwire.Desktop/Fili.Peguwire.Desktop.csproj", "-c", "Release", "-r", runtime, "--self-contained",
    "-o", publish, $"-p:Version={version}", $"-p:PeguwireUpdateUrl={updateUrl}", "-v", "q", "-nologo"];
if (!string.IsNullOrEmpty(terminalSrc))
{
    publishArgs.Add($"-p:DevolutionsTerminalSrc={terminalSrc}");
    Console.Error.WriteLine($"Note: the terminal control comes from the clone at {terminalSrc}, not the published package.");
}
if (Run.Inherit("dotnet", publishArgs, repo) != 0) return Fail("publish failed");

// Notices from what this build really ships (same control source, plus files found in the output).
var notices = Path.Combine(publish, "THIRD-PARTY-NOTICES.md");
List<string> noticesArgs = ["run", Path.Combine(build, "notices.cs"), "--", "--runtime", runtime, "--publish-dir", publish, "--out", notices];
if (!string.IsNullOrEmpty(terminalSrc)) noticesArgs.AddRange(["--terminal-src", terminalSrc]);
if (Run.Inherit("dotnet", noticesArgs, repo) != 0) return Fail("notices failed");
if (runtime == "win-x64") File.Copy(notices, Path.Combine(repo, "THIRD-PARTY-NOTICES.md"), overwrite: true);

// The browser head, which the web gateway serves (ADR-0019), in browser/ beside the app with its own notices.
var browserPublish = Path.Combine(repo, "artifacts", "publish", "browser");
if (Directory.Exists(browserPublish)) Directory.Delete(browserPublish, recursive: true);
if (Run.Inherit("dotnet", ["publish", "src/Fili.Peguwire.Browser/Fili.Peguwire.Browser.csproj", "-c", "Release", "-o", browserPublish,
        $"-p:Version={version}", "-v", "q", "-nologo"], repo) != 0)
    return Fail("browser publish failed");
var site = Path.Combine(publish, "browser");
Site.Copy(Path.Combine(browserPublish, "wwwroot"), site);
File.Copy(Path.Combine(repo, "src", "Fili.Peguwire.Browser", "THIRD-PARTY-NOTICES.md"), Path.Combine(site, "THIRD-PARTY-NOTICES.md"));
// The version's notes beside the page, the same the feed carries: a page offering Reload to update shows them.
if (notes is not null) File.Copy(notes, Path.Combine(site, "peguwire-notes.md"));

// Windows: mstsc's plug-in for reaching computers by Remote Desktop (ADR-0019),
// a native DLL in rdp/ beside the app (RdpPlugin copies it out and registers it).
// NativeAOT links with the C++ build tools, which it finds through vswhere.
if (os == "win")
{
    var rdpPublish = Path.Combine(repo, "artifacts", "publish", "rdp");
    if (Directory.Exists(rdpPublish)) Directory.Delete(rdpPublish, recursive: true);
    var installer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer");
    if (Run.Inherit("dotnet", ["publish", "src/Fili.Peguwire.Transport.Rdp.Plugin/Fili.Peguwire.Transport.Rdp.Plugin.csproj", "-c", "Release", "-r", "win-x64",
            "-o", rdpPublish, $"-p:Version={version}", "-v", "q", "-nologo"], repo,
            environment: new() { ["PATH"] = installer + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH") }) != 0)
        return Fail("Remote Desktop plug-in publish failed (it needs Visual Studio's C++ build tools)");
    Directory.CreateDirectory(Path.Combine(publish, "rdp"));
    File.Copy(Path.Combine(rdpPublish, "PeguwireRdp.dll"), Path.Combine(publish, "rdp", "PeguwireRdp.dll"));

    // The hc connect helper an administrator's paired keys run (ADR-0022), as one native file in
    // hcconnect/: the app puts it straight under PeguwireBridge, a path with no junction in it, which
    // sshd's elevated login may not follow.
    var helperPublish = Path.Combine(repo, "artifacts", "publish", "hcconnect");
    if (Directory.Exists(helperPublish)) Directory.Delete(helperPublish, recursive: true);
    if (Run.Inherit("dotnet", ["publish", "src/Fili.Peguwire.HcConnect/Fili.Peguwire.HcConnect.csproj", "-c", "Release", "-r", "win-x64",
            "-p:PublishAot=true", "-p:PublishTrimmed=true", "-o", helperPublish, $"-p:Version={version}", "-v", "q", "-nologo"], repo,
            environment: new() { ["PATH"] = installer + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH") }) != 0)
        return Fail("hc connect helper publish failed (it needs Visual Studio's C++ build tools)");
    Directory.CreateDirectory(Path.Combine(publish, "hcconnect"));
    File.Copy(Path.Combine(helperPublish, "Fili.Peguwire.HcConnect.exe"), Path.Combine(publish, "hcconnect", "Fili.Peguwire.HcConnect.exe"));

    // whisper.cpp (voice input) needs Microsoft's C++ runtime, which a computer without Visual Studio may not
    // have: the redistributable files, copied beside it, where Windows looks for them first.
    var whisper = Path.Combine(publish, "runtimes", "win-x64");
    if (!File.Exists(Path.Combine(whisper, "whisper.dll"))) return Fail("the publish holds no whisper.dll");
    var found = Run.Output(Path.Combine(installer, "vswhere.exe"), ["-latest", "-products", "*", "-requires", "Microsoft.VisualStudio.Component.VC.Tools.x86.x64", "-property", "installationPath"]).Trim();
    var redist = Path.Combine(found, "VC", "Redist", "MSVC");
    var version14 = found == "" || !Directory.Exists(redist) ? null : Directory.GetDirectories(redist)
        .Where(d => Version.TryParse(Path.GetFileName(d), out _) && Directory.Exists(Path.Combine(d, "x64")))
        .MaxBy(d => Version.Parse(Path.GetFileName(d)));
    if (version14 is null) return Fail("Microsoft's C++ redistributable files were not found (they come with Visual Studio's C++ build tools)");
    foreach (var dll in new[] { "vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll", "vcomp140.dll" })
    {
        if (Directory.GetFiles(Path.Combine(version14, "x64"), dll, SearchOption.AllDirectories) is not [var file, ..])
            return Fail($"{dll} is not among Microsoft's C++ redistributable files in {version14}");
        File.Copy(file, Path.Combine(whisper, dll), overwrite: true);
    }
}

if (Run.Inherit("dotnet", ["tool", "restore"], repo, quiet: true) != 0) return Fail("dotnet tool restore failed");
List<string> vpk = ["vpk"];
if (os != hostOs) vpk.Add($"[{os}]");   // cross-packing directive (Linux from Windows)
// The installer's and the AppImage's icon; a Mac pack would need an .icns.
var icon = os == "win" ? "src/Fili.Peguwire.Desktop/fili-icon.ico" : "src/Fili.Peguwire.GUI/Assets/fili-icon.png";
vpk.AddRange(["pack", "--packId", "Peguwire", "--packVersion", version, "--packDir", publish, "--mainExe", mainExe,
    "--packTitle", "Peguwire", "--packAuthors", "FiliArrochada", "--runtime", runtime, "--outputDir", releases, "--icon", icon]);
if (channel != os) vpk.AddRange(["--channel", channel]);   // its own feed and Peguwire-<channel>.AppImage
if (notes is not null) vpk.AddRange(["--releaseNotes", notes]);
if (Run.Inherit("dotnet", vpk, repo) != 0) return Fail("vpk pack failed");
Console.WriteLine($"Peguwire {version} ({runtime}) packed into {releases} (update feed: {(updateUrl != "" ? updateUrl : "none")})");
return 0;

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

static string Here([CallerFilePath] string path = "") => path;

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

static class Site
{
    // The page's files, each once: Brotli-compressed where the publish made a .br (the gateway serves it
    // as is, or decompressed for a browser without br), as is otherwise; no .gz copies or source maps.
    public static void Copy(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            if (file.EndsWith(".gz", StringComparison.Ordinal) || file.EndsWith(".map", StringComparison.Ordinal)
                || !file.EndsWith(".br", StringComparison.Ordinal) && File.Exists(file + ".br"))
                continue;
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}

static class Run
{
    // Runs a program in a folder with this console; quiet swallows its output unless it fails.
    public static int Inherit(string program, IEnumerable<string> arguments, string folder, bool quiet = false, Dictionary<string, string>? environment = null)
    {
        var start = new ProcessStartInfo(program) { WorkingDirectory = folder, RedirectStandardOutput = quiet, RedirectStandardError = quiet };
        foreach (var a in arguments) start.ArgumentList.Add(a);
        foreach (var (name, value) in environment ?? []) start.Environment[name] = value;
        using var process = Process.Start(start)!;
        if (quiet)
        {
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0) Console.Error.Write(output + error.Result);
        }
        else process.WaitForExit();
        return process.ExitCode;
    }

    // What a program prints; nothing when it is not there or fails.
    public static string Output(string program, IEnumerable<string> arguments)
    {
        if (!File.Exists(program)) return "";
        var start = new ProcessStartInfo(program) { RedirectStandardOutput = true };
        foreach (var a in arguments) start.ArgumentList.Add(a);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output : "";
    }
}
