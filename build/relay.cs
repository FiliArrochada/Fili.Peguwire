#!/usr/bin/env dotnet
// Builds Peguwire's relay (ADR-0019, docs/relay.md) as self-contained binaries for the release, one
// archive per system in artifacts/relay: peguwire-relay-<version>-win-x64.zip and
// peguwire-relay-<version>-linux-x64.tar.gz / -linux-arm64.tar.gz, each holding the single-file
// executable and the licence. The container image is built from the relay's Dockerfile instead.
//
//   dotnet run build/relay.cs
//   dotnet run build/relay.cs -- --version 0.2.0
//
// Options:
//   --version <version>   default: <Version> in Directory.Build.props
#:property PublishAot=false

using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

var options = Args.Parse(args, ["version"]);
var build = Path.GetDirectoryName(Here())!;
var repo = Path.GetDirectoryName(build)!;
var version = options.GetValueOrDefault("version")
    ?? XDocument.Load(Path.Combine(repo, "Directory.Build.props")).Descendants("Version").Select(v => v.Value).First(v => v != "");
var output = Path.Combine(repo, "artifacts", "relay");
if (Directory.Exists(output)) Directory.Delete(output, recursive: true);
Directory.CreateDirectory(output);
const string project = "src/Fili.Peguwire.Transport.Relay.Server/Fili.Peguwire.Transport.Relay.Server.csproj";
const string program = "Fili.Peguwire.Transport.Relay.Server";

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
    }
    else
    {
        // Written entry by entry: the executable bit must be set, which a Windows file does not carry.
        await using var file = File.Create(Path.Combine(output, name + ".tar.gz"));
        await using var gzip = new GZipStream(file, CompressionLevel.Optimal);
        await using var tar = new TarWriter(gzip, TarEntryFormat.Pax);
        await AddAsync(tar, Path.Combine(publish, exe), exe, (UnixFileMode)Convert.ToInt32("755", 8));
        await AddAsync(tar, licence, "LICENSE.txt", (UnixFileMode)Convert.ToInt32("644", 8));
    }

    Console.WriteLine($"{name}: done");
}

Directory.Delete(Path.Combine(output, "publish"), recursive: true);
Console.WriteLine($"Relay {version} in {output}");
return 0;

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
