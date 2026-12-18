#!/usr/bin/env dotnet
// Writes a head's THIRD-PARTY-NOTICES.md: every package that build ships, with its licence, copyright
// and project page, the licence and notice files the package carries, and the .NET runtime's notices
// (every head carries its runtime). The desktop's is at the repository root (shipped beside the
// executable); a single-view head's is in its project folder, embedded in the app (About reads it).
//
// Reads the release restore of the head (its obj/project.assets.json for the runtime), keeps only
// packages that put files into the app (runtime or native assets), and reads each package's nuspec
// and files from the NuGet cache. A package with only a licence expression gets the SPDX text of
// that licence (fetched once per licence). Identical texts are written once. Run it after any
// dependency change and commit the result; build/pack.cs runs it too.
//
//   dotnet run build/notices.cs
//   dotnet run build/notices.cs -- --head Browser     # also Android, iOS: run all four after a dependency change
//
// Options:
//   --head Desktop|Browser|Android|iOS   default Desktop
//   --runtime <rid>          Desktop: win-x64 (the committed copy), linux-x64, osx-*. The other heads have one each.
//   --terminal-src <clone>   the same terminal-control source the build uses (a clone ships its own files
//                            and notices); default: the DevolutionsTerminalSrc environment variable
//   --publish-dir <folder>   notice and licence files found there (shipped by a dependency's build) are added too
//   --out <file>             where to write; default the head's committed copy
#:property PublishAot=false

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var options = Args.Parse(args, ["head", "runtime", "terminal-src", "publish-dir", "out"]);
var head = options.GetValueOrDefault("head") ?? "Desktop";
string[] heads = ["Desktop", "Browser", "Android", "iOS"];
head = heads.FirstOrDefault(h => h.Equals(head, StringComparison.OrdinalIgnoreCase))
    ?? throw new ArgumentException($"--head must be one of {string.Join(", ", heads)}");
var runtime = options.GetValueOrDefault("runtime") ?? head switch
{
    "Desktop" => "win-x64",
    "Browser" => "browser-wasm",
    "Android" => "android-arm64",
    _ => "ios-arm64",
};
var terminalSrc = options.GetValueOrDefault("terminal-src") ?? Environment.GetEnvironmentVariable("DevolutionsTerminalSrc");
var publishDir = options.GetValueOrDefault("publish-dir");
var outFile = options.GetValueOrDefault("out");

var repo = Path.GetDirectoryName(Path.GetDirectoryName(Here()))!;
var headDir = Path.Combine(repo, "src", $"Fili.Peguwire.{head}");
var project = Path.Combine(headDir, $"Fili.Peguwire.{head}.csproj");

// The runtime packs the head carries: .NET's (CoreCLR on the desktop, Mono elsewhere), and on a phone
// the platform's own (name pattern, title, licence, copyright, project page).
List<(string Name, string Title, string Licence, string Copyright, string Url)> runtimePacks =
[
    (head == "Desktop" ? $"microsoft.netcore.app.runtime.{runtime}" : $"microsoft.netcore.app.runtime.mono.{runtime}",
        "Microsoft .NET runtime", "MIT", ".NET Foundation and Contributors", "https://github.com/dotnet/runtime"),
];
if (head == "Android") runtimePacks.Add(($"microsoft.android.runtime.mono.*.{runtime}", ".NET for Android runtime", "MIT", "Microsoft Corporation", "https://github.com/dotnet/android"));
if (head == "iOS") runtimePacks.Add(($"microsoft.ios.runtime.{runtime}.*", ".NET for iOS runtime", "MIT", "Microsoft Corporation", "https://github.com/dotnet/macios"));

List<string> restoreArgs = ["restore", project, "-p:Configuration=Release", "-r", runtime, "-v", "q"];
if (!string.IsNullOrEmpty(terminalSrc)) restoreArgs.Add($"-p:DevolutionsTerminalSrc={terminalSrc}");
if (Run.Quiet("dotnet", restoreArgs) != 0) throw new InvalidOperationException("restore failed");

var assets = JsonNode.Parse(File.ReadAllText(Path.Combine(headDir, "obj", "project.assets.json")))!.AsObject();
var cache = assets["packageFolders"]!.AsObject().First().Key;
var target = assets["targets"]!.AsObject().FirstOrDefault(t => t.Key.EndsWith($"/{runtime}", StringComparison.OrdinalIgnoreCase));
if (target.Value is null) throw new InvalidOperationException($"no {runtime} target in the assets file");
var libraries = assets["libraries"]!.AsObject();

var texts = new List<(string Hash, string Title, string Text)>();
string AddText(string title, string text)
{
    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];
    if (!texts.Exists(t => t.Hash == hash)) texts.Add((hash, title, text));
    return hash;
}

using var http = new HttpClient();
var spdx = new Dictionary<string, string>();
string GetSpdx(string id)
{
    if (!spdx.TryGetValue(id, out var text))
    {
        var url = $"https://raw.githubusercontent.com/spdx/license-list-data/main/text/{id}.txt";
        spdx[id] = text = http.GetStringAsync(url).GetAwaiter().GetResult().Trim().Replace("\r\n", "\n");
    }
    return text;
}

var entries = new List<Entry>();
foreach (var (name, value) in target.Value.AsObject().OrderBy(l => l.Key, StringComparer.InvariantCultureIgnoreCase))
{
    var entry = value!.AsObject();
    var slash = name.IndexOf('/');
    var (id, version) = (name[..slash], name[(slash + 1)..]);
    var type = (string?)entry["type"];
    var path = (string)libraries[name]!["path"]!;
    // The app's own projects (the shared base, the translations) are not third-party.
    if (type == "project" && id.StartsWith("Fili.Peguwire", StringComparison.OrdinalIgnoreCase)) continue;
    if (type == "project")
    {
        // A project reference (a library not on nuget.org yet): its repository's LICENSE.
        var dir = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(headDir, path)));
        while (dir is not null && !File.Exists(Path.Combine(dir, "LICENSE"))) dir = Path.GetDirectoryName(dir);
        if (dir is null) throw new InvalidOperationException($"no LICENSE above project {id}");
        var text = ReadText(Path.Combine(dir, "LICENSE"));
        var kind = Regex.IsMatch(text, @"^\s*(The )?MIT License", RegexOptions.Multiline | RegexOptions.IgnoreCase) ? "MIT" : "see text";
        var copyright = Regex.Match(text, @"^Copyright[^\n]*", RegexOptions.Multiline | RegexOptions.IgnoreCase) is { Success: true } m ? m.Value : "";
        entries.Add(new(id, version, kind, copyright, "", [AddText($"{id} licence", text)]));
        continue;
    }
    if (!Ships(id, entry)) continue;

    var packageDir = Path.GetFullPath(Path.Combine(cache, path));
    var nuspec = XDocument.Load(Directory.GetFiles(packageDir, "*.nuspec").Order(StringComparer.OrdinalIgnoreCase).First());
    var meta = nuspec.Root!.Elements().First(e => e.Name.LocalName == "metadata");
    XElement? Meta(string element) => meta.Elements().FirstOrDefault(e => e.Name.LocalName == element);
    var licenseElement = Meta("license");
    var licence = licenseElement is not null ? licenseElement.Value : Meta("licenseUrl")?.Value ?? "";
    var licenceType = (string?)licenseElement?.Attribute("type");
    var files = new List<string>();
    if (licenceType == "file") files.Add(Path.GetFullPath(Path.Combine(packageDir, licence)));
    files.AddRange(Directory.GetFiles(packageDir).Where(IsLicenceFile).Order(StringComparer.OrdinalIgnoreCase));
    var hashes = files.Distinct(StringComparer.OrdinalIgnoreCase)
        .Select(f => AddText($"{id} {Path.GetFileName(f)}", ReadText(f))).ToList();
    if (hashes.Count == 0 && licenceType == "expression")
    {
        foreach (var spdxId in Regex.Split(licence, @"\s+(?:AND|OR|WITH)\s+", RegexOptions.IgnoreCase))
            hashes.Add(AddText($"{spdxId} (SPDX text)", GetSpdx(spdxId.Trim('(', ')'))));
    }
    entries.Add(new(id, version, licence, Meta("copyright")?.Value ?? "", Meta("projectUrl")?.Value ?? "", hashes));
}

// The runtime ships inside every head's build: a runtime pack from the NuGet cache (a self-contained
// publish) or the dotnet install's packs folder (a workload's). The dotnet install is three folders
// above this runtime's (shared/Microsoft.NETCore.App/<version>).
var dotnetRoot = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
var dotnetPacks = Path.Combine(dotnetRoot, "packs");
foreach (var pack in runtimePacks)
{
    var packDir = new[] { cache, dotnetPacks }
        .SelectMany(root => Directory.Exists(root) ? Directory.GetDirectories(root, pack.Name).Order(StringComparer.OrdinalIgnoreCase) : Enumerable.Empty<string>())
        .FirstOrDefault();
    var versionDir = packDir is null ? null : Directory.GetDirectories(packDir)
        .Where(d => char.IsAsciiDigit(Path.GetFileName(d)[0])
            && (!pack.Name.StartsWith("microsoft.netcore.", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(d).StartsWith("10.", StringComparison.Ordinal)))
        .OrderBy(d => Version.TryParse(Regex.Replace(Path.GetFileName(d), "-.*$", ""), out var v) ? v : new Version())
        .LastOrDefault();
    if (versionDir is null)
    {
        Console.Error.WriteLine($"WARNING: No {pack.Name} in the NuGet cache or {dotnetPacks}: build the head for {runtime} once (the desktop: build/pack.cs), then run this again.");
        continue;
    }
    var hashes = Directory.GetFiles(versionDir).Where(IsLicenceFile).Order(StringComparer.OrdinalIgnoreCase)
        .Select(f => AddText($"{pack.Title} {Path.GetFileName(f)}", ReadText(f))).ToList();
    entries.Add(new(pack.Title, Path.GetFileName(versionDir), pack.Licence, pack.Copyright, pack.Url, hashes));
}

// Voice input on Windows (src/Fili.Peguwire.Desktop): whisper.cpp's native files, taken from a package whose own
// targets are not used, and Microsoft's C++ runtime, which build/pack.cs puts beside them.
if (head == "Desktop" && runtime == "win-x64")
{
    var packages = XDocument.Load(Path.Combine(repo, "Directory.Packages.props"));
    var native = packages.Descendants("PackageVersion").First(p => (string?)p.Attribute("Include") == "Whisper.net.Runtime").Attribute("Version")!.Value;
    const string ggml = "Copyright (c) 2023-2026 The ggml authors";
    entries.Add(new("whisper.cpp (Whisper.net.Runtime)", native, "MIT", ggml, "https://github.com/ggml-org/whisper.cpp",
        [AddText("whisper.cpp licence", $"MIT License\n\n{ggml}\n\n" + string.Join("\n\n", GetSpdx("MIT").Split("\n\n").SkipWhile(p => !p.StartsWith("Permission is hereby granted", StringComparison.Ordinal))))]));
    entries.Add(new("Microsoft Visual C++ runtime", "14", "Microsoft Visual Studio licence terms (distributable code)", "Microsoft Corporation",
        "https://learn.microsoft.com/cpp/windows/redistributing-visual-cpp-files", []));
}

// The Pasture's art and font, inside the app itself (src/Fili.Peguwire.GUI/Assets/Pasture) in every head: all CC0,
// credited although no credit is required. Where each came from and how it was checked: ASSET_CREDITS.md.
(string Title, string Author, string Url)[] art =
[
    ("Free 16x16 Mini World Sprites", "Kurt Gabriel Sotelo (octoshrimpy)", "https://merchant-shade.itch.io/16x16-mini-world-sprites"),
    ("Tiny Farm", "Kenney (www.kenney.nl)", "https://kenney.nl/assets/tiny-farm"),
    ("Tiny Town", "Kenney (www.kenney.nl)", "https://kenney.nl/assets/tiny-town"),
    ("monogram (font)", "Vinícius Menézio (datagoblin)", "https://datagoblin.itch.io/monogram"),
];
var cc0 = AddText("CC0-1.0 (SPDX text)", GetSpdx("CC0-1.0"));
foreach (var (title, author, url) in art)
    entries.Add(new(title, "", "CC0-1.0", author, url, [cc0]));

if (!string.IsNullOrEmpty(publishDir))
{
    // Notice files a dependency's build drops into the output (not in any package root).
    string[] own = ["LICENSE.txt", "THIRD-PARTY-NOTICES.md"];
    var found = Directory.GetFiles(publishDir).Order(StringComparer.OrdinalIgnoreCase)
        .Where(f => Regex.IsMatch(Path.GetFileName(f), "(notice|licen[cs]e)", RegexOptions.IgnoreCase)
            && !own.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase))
        .Select(f => AddText(Path.GetFileName(f), ReadText(f))).ToList();
    if (found.Count > 0) entries.Add(new("Notice files shipped in the build", "", "see text", "", "", found));
}

var output = new StringBuilder();
void Line(string text = "") => output.Append(text).Append('\n');
Line("# Third-party notices");
Line();
Line("Peguwire is copyright (c) FiliArrochada, all rights reserved (see LICENSE). It ships the");
Line("components below, each under its own licence. Herdr Core is a separate program and is not shipped.");
Line($"Generated by build/notices.cs for the {head} head, {runtime}; do not edit by hand.");
Line();
Line("| Component | Version | Licence | Copyright |");
Line("|---|---|---|---|");
foreach (var e in entries)
{
    var name = e.Url != "" ? $"[{e.Id}]({e.Url})" : e.Id;
    Line($"| {name} | {e.Version} | {e.Licence} | {e.Copyright.Replace('|', '/')} |");
}
Line();
Line("## Licence and notice texts");
foreach (var t in texts)
{
    Line();
    Line($"### {t.Title}");
    Line();
    Line($"Applies to: {string.Join(", ", entries.Where(e => e.Texts.Contains(t.Hash)).Select(e => e.Id))}");
    Line();
    Line("```text");
    Line(t.Text);
    Line("```");
}
var outPath = !string.IsNullOrEmpty(outFile) ? Path.GetFullPath(outFile)
    : head == "Desktop" ? Path.Combine(repo, "THIRD-PARTY-NOTICES.md") : Path.Combine(headDir, "THIRD-PARTY-NOTICES.md");
File.WriteAllText(outPath, output.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
Console.WriteLine($"Wrote {outPath} ({entries.Count} components, {texts.Count} texts)");

bool Ships(string id, JsonObject entry)
{
    // Native libraries a build target links into the app (SkiaSharp and HarfBuzz for WebAssembly).
    if (runtime == "browser-wasm" && id.EndsWith(".NativeAssets.WebAssembly", StringComparison.OrdinalIgnoreCase)
        && entry["build"] is JsonObject { Count: > 0 }) return true;
    foreach (var key in new[] { "runtime", "native", "runtimeTargets" })
        if (entry[key] is JsonObject group && group.Any(f => !f.Key.EndsWith("_._", StringComparison.Ordinal))) return true;
    return false;
}

static bool IsLicenceFile(string path) => Regex.IsMatch(Path.GetFileName(path), "^(licen[cs]e|third[-_]?party)", RegexOptions.IgnoreCase);

static string ReadText(string path) => File.ReadAllText(path, Encoding.UTF8).Trim().Replace("\r\n", "\n");

static string Here([CallerFilePath] string path = "") => path;

record Entry(string Id, string Version, string Licence, string Copyright, string Url, List<string> Texts);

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

static class Run
{
    // Runs a program with its output swallowed; returns its exit code.
    public static int Quiet(string program, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in arguments) start.ArgumentList.Add(a);
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var outText = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) Console.Error.Write(outText + error.Result);
        return process.ExitCode;
    }
}
