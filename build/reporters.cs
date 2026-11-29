#!/usr/bin/env dotnet
// Builds the peguwire reporter (src/Fili.Peguwire.Command, docs/design/22) as a NativeAOT program for
// this computer's system into artifacts/reporters/<runtime>/, where the desktop app's build picks it
// up: Set up reporting copies it to each computer through that computer's Herdr Core (D18). NativeAOT
// builds only for the system it runs on (Linux on Linux, Windows on Windows), so the release builds
// each on its own runner and gathers them before packing.
//
//   dotnet run build/reporters.cs
//   dotnet run build/reporters.cs -- --runtime linux-arm64
//
// Options:
//   --runtime <rid>   default: this computer's (win-x64, linux-x64, linux-arm64, ...)
//   --version <ver>   default: <Version> in Directory.Build.props
#:property PublishAot=false

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Xml.Linq;

var options = Args.Parse(args, ["runtime", "version"]);
var repo = Path.GetDirectoryName(Path.GetDirectoryName(Here())!)!;
var runtime = options.GetValueOrDefault("runtime") ?? RuntimeInformation.RuntimeIdentifier;
var version = options.GetValueOrDefault("version")
    ?? XDocument.Load(Path.Combine(repo, "Directory.Build.props")).Descendants("Version").Select(v => v.Value).First(v => v != "");
var output = Path.Combine(repo, "artifacts", "reporters", runtime);
if (Directory.Exists(output)) Directory.Delete(output, recursive: true);

var code = Run("dotnet", ["publish", "src/Fili.Peguwire.Command/Fili.Peguwire.Command.csproj", "-c", "Release", "-r", runtime,
    "-p:DebugType=none", "-p:StripSymbols=true", $"-p:Version={version}", "-o", output, "-v", "q", "-nologo"], repo);
if (code != 0)
    return Fail($"publish failed for {runtime} (NativeAOT builds only for the system it runs on)");

// The program alone: the core takes files of up to 8 MB, and nothing else is copied.
var exe = runtime.StartsWith("win", StringComparison.Ordinal) ? "peguwire.exe" : "peguwire";
foreach (var other in Directory.GetFiles(output).Where(f => Path.GetFileName(f) != exe))
    File.Delete(other);
var size = new FileInfo(Path.Combine(output, exe)).Length;
if (size > 8 * 1024 * 1024)
    return Fail($"{exe} is {size / 1024} KiB: over the 8 MB a core's file.write takes");
Console.WriteLine($"reporter {version} {runtime}: {size / 1024} KiB in {output}");
return 0;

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
