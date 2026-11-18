#!/usr/bin/env dotnet
// Writes a GitHub release's notes: which file to download on each system, and that the rest of the
// release's files are the in-app updater's (its .nupkg packages and releases.<os>.json feeds, which
// installed copies read from the release, so they stay on it). The release workflow sets them after
// uploading.
//
//   dotnet run build/release-notes.cs -- --out <file>
//
// Options:
//   --out <file>   where to write (required)
#:property PublishAot=false

using System.Runtime.CompilerServices;
using System.Text;

var options = Args.Parse(args, ["out"]);
var outFile = options.GetValueOrDefault("out") ?? throw new ArgumentException("--out is required (--help lists the options)");

const string notes = """
    ## Download

    | System | File |
    |---|---|
    | Windows 10 or 11, x64 | **Peguwire-win-Setup.exe** installs it for you alone (no administrator needed) and keeps it up to date. **Peguwire-win-Portable.zip** runs from wherever you unpack it. |
    | Linux, x64 | **Peguwire.AppImage**: make it executable (`chmod +x Peguwire.AppImage`) and run it. It needs FUSE: `fuse3`, and `libfuse2` (`libfuse2t64` on Debian 13 and Ubuntu 24.04). |

    ### The relay

    A relay lets a device reach a computer when neither can reach the other directly: both dial out
    to a relay you run yourself, which passes only encrypted bytes. You do not need one to use
    Peguwire. To run one, see docs/relay.md in the repository:

    | Where | What |
    |---|---|
    | Docker (x64 or ARM64) | `docker pull ghcr.io/filiarrochada/peguwire-relay` |
    | Windows, x64 | **peguwire-relay-*-win-x64.zip** |
    | Linux, x64 or ARM64 | **peguwire-relay-*-linux-x64.tar.gz**, **peguwire-relay-*-linux-arm64.tar.gz** |

    Peguwire shows the terminals of Herdr Core, which is installed separately: Peguwire never installs,
    starts or updates it.

    The builds are not signed yet, so Windows may warn before the first start.

    The `.nupkg` and `releases.*.json` files are for Peguwire's own updates: installed copies fetch
    them from here. There is no need to download them.

    """;
File.WriteAllText(Path.GetFullPath(outFile), notes.ReplaceLineEndings("\n"), new UTF8Encoding(false));
Console.WriteLine($"Wrote {Path.GetFullPath(outFile)}");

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
