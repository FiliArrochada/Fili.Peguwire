#!/usr/bin/env dotnet
// Builds Peguwire's relay (ADR-0019, docs/relay.md) as self-contained binaries for the release, one
// archive per system in artifacts/relay: peguwire-relay-<version>-win-x64.zip and
// peguwire-relay-<version>-linux-x64.tar.gz / -linux-arm64.tar.gz, each holding the single-file
// executable, the licence and browser/, Peguwire's page, which the relay serves so a browser can join
// through it. The page is also left in artifacts/relay/browser for the container image, which is built
// from the relay's Dockerfile with it as build context "site".
//
//   dotnet run build/relay.cs
//   dotnet run build/relay.cs -- --version 0.2.0 --site artifacts/publish/win-x64/browser
//
// Options:
//   --version <version>   default: <Version> in Directory.Build.props
//   --site <dir|none>     the browser page as build/pack.cs left it (the release passes it); default:
//                         publish the browser head here (it needs the wasm-tools workload); none: no page
#:property PublishAot=false

using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

var options = Args.Parse(args, ["version", "site"]);
var build = Path.GetDirectoryName(Here())!;
var repo = Path.GetDirectoryName(build)!;
var version = options.GetValueOrDefault("version")
    ?? XDocument.Load(Path.Combine(repo, "Directory.Build.props")).Descendants("Version").Select(v => v.Value).First(v => v != "");
var output = Path.Combine(repo, "artifacts", "relay");
if (Directory.Exists(output)) Directory.Delete(output, recursive: true);
Directory.CreateDirectory(output);
const string project = "src/Fili.Peguwire.Transport.Relay.Server/Fili.Peguwire.Transport.Relay.Server.csproj";
const string program = "Fili.Peguwire.Transport.Relay.Server";

// The page: pack.cs's, or published here as pack.cs does it (Brotli-only files, its own notices).
var site = Path.Combine(output, "browser");
if (options.GetValueOrDefault("site") is { } given)
{
    if (given != "none")
    {
        // pack.cs keeps index.html only compressed, as most of the page.
        if (!File.Exists(Path.Combine(given, "index.html")) && !File.Exists(Path.Combine(given, "index.html.br")))
            return Fail($"--site {given} holds no index.html");
        Site.CopyAll(Path.GetFullPath(given), site);
    }
}
else
{
    var browserPublish = Path.Combine(output, "publish", "browser");
    if (Run("dotnet", ["publish", "src/Fili.Peguwire.Browser/Fili.Peguwire.Browser.csproj", "-c", "Release", "-o", browserPublish,
            $"-p:Version={version}", "-v", "q", "-nologo"], repo) != 0)
        return Fail("browser publish failed");
    Site.Copy(Path.Combine(browserPublish, "wwwroot"), site);
    File.Copy(Path.Combine(repo, "src", "Fili.Peguwire.Browser", "THIRD-PARTY-NOTICES.md"), Path.Combine(site, "THIRD-PARTY-NOTICES.md"));
}
var pages = Directory.Exists(site) ? Directory.GetFiles(site, "*", SearchOption.AllDirectories) : [];
if (pages.Length == 0) Console.Error.WriteLine("WARNING: No browser page: this relay serves none.");

foreach (var runtime in new[] { "win-x64", "linux-x64", "linux-arm64" })
{
    var publish = Path.Combine(output, "publish", runtime);
    var code = Run("dotnet", ["publish", project, "-c", "Release", "-r", runtime, "--self-contained", "-p:PublishSingleFile=true",
        "-p:DebugType=none", "-p:EnableCompressionInSingleFile=true", $"-p:Version={version}", "-o", publish, "-v", "q", "-nologo"], repo);
    if (code != 0) return Fail($"publish failed for {runtime}");
    var exe = runtime.StartsWith("win", StringComparison.Ordinal) ? program + ".exe" : program;
    var licence = Path.Combine(repo, "LICENSE");
    var name = $"peguwire-relay-{version}-{runtime}";
    if (runtime.StartsWith("win", StringComparison.Ordinal))
    {
        using var zip = ZipFile.Open(Path.Combine(output, name + ".zip"), ZipArchiveMode.Create);
        zip.CreateEntryFromFile(Path.Combine(publish, exe), exe, CompressionLevel.Optimal);
        zip.CreateEntryFromFile(licence, "LICENSE.txt", CompressionLevel.Optimal);
        foreach (var page in pages)
            zip.CreateEntryFromFile(page, Entry(page), CompressionLevel.Optimal);
    }
    else
    {
        // Written entry by entry: the executable bit must be set, which a Windows file does not carry.
        await using var file = File.Create(Path.Combine(output, name + ".tar.gz"));
        await using var gzip = new GZipStream(file, CompressionLevel.Optimal);
        await using var tar = new TarWriter(gzip, TarEntryFormat.Pax);
        await AddAsync(tar, Path.Combine(publish, exe), exe, (UnixFileMode)Convert.ToInt32("755", 8));
        await AddAsync(tar, licence, "LICENSE.txt", (UnixFileMode)Convert.ToInt32("644", 8));
        foreach (var page in pages)
            await AddAsync(tar, page, Entry(page), (UnixFileMode)Convert.ToInt32("644", 8));
    }

    Console.WriteLine($"{name}: done");
}

Directory.Delete(Path.Combine(output, "publish"), recursive: true);
Console.WriteLine($"Relay {version} in {output}{(pages.Length > 0 ? ", with its browser page" : "")}");
return 0;

// A page file's name in an archive: browser/<path>, forward slashes.
string Entry(string page) => "browser/" + Path.GetRelativePath(site, page).Replace('\\', '/');

static async Task AddAsync(TarWriter tar, string path, string name, UnixFileMode mode)
{
    await using var data = File.OpenRead(path);
    var entry = new PaxTarEntry(TarEntryType.RegularFile, name) { Mode = mode, DataStream = data, ModificationTime = DateTimeOffset.UtcNow };
    await tar.WriteEntryAsync(entry);
}

static int Run(string program, IEnumerable<string> arguments, string folder)
{
    var start = new ProcessStartInfo(program) { WorkingDirectory = folder };
    foreach (var a in arguments) start.ArgumentList.Add(a);
    using var process = Process.Start(start)!;
    process.WaitForExit();
    return process.ExitCode;
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

static string Here([CallerFilePath] string path = "") => path;

static class Site
{
    // The page's files, each once: Brotli-compressed where the publish made a .br (the relay serves it as
    // is, or decompressed for a browser without br), as is otherwise; no .gz copies or source maps.
    public static void Copy(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            if (file.EndsWith(".gz", StringComparison.Ordinal) || file.EndsWith(".map", StringComparison.Ordinal)
                || !file.EndsWith(".br", StringComparison.Ordinal) && File.Exists(file + ".br"))
                continue;
            CopyOne(from, to, file);
        }
    }

    // A page already made that way (build/pack.cs's), as it is.
    public static void CopyAll(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            CopyOne(from, to, file);
    }

    static void CopyOne(string from, string to, string file)
    {
        var target = Path.Combine(to, Path.GetRelativePath(from, file));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file, target);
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
