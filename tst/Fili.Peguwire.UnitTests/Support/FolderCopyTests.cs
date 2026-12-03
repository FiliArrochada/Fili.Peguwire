using Fili.Peguwire.Common;
using Xunit;

namespace Fili.Peguwire.UnitTests;

/// <summary>The bridge's copy of the app: made whole, and repaired when a removal left it half empty.</summary>
public sealed class FolderCopyTests : IDisposable
{
    readonly string _root = Directory.CreateTempSubdirectory("peguwire-foldercopy-").FullName;

    string App => Path.Combine(_root, "app");
    string Copy => Path.Combine(_root, "copy");

    public FolderCopyTests()
    {
        Directory.CreateDirectory(Path.Combine(App, "runtimes", "win-x64"));
        Directory.CreateDirectory(Path.Combine(App, "browser"));
        File.WriteAllText(Path.Combine(App, "App.exe"), "app");
        File.WriteAllText(Path.Combine(App, "Helper.exe"), "helper");
        File.WriteAllText(Path.Combine(App, "runtimes", "win-x64", "native.dll"), "native");
        File.WriteAllText(Path.Combine(App, "browser", "index.html"), "page");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_new_copy_has_everything_but_the_folders_left_out()
    {
        Assert.Equal(3, FolderCopy.FillMissing(App, Copy, ["browser"]));

        Assert.True(File.Exists(Path.Combine(Copy, "App.exe")));
        Assert.True(File.Exists(Path.Combine(Copy, "Helper.exe")));
        Assert.True(File.Exists(Path.Combine(Copy, "runtimes", "win-x64", "native.dll")));
        Assert.False(Directory.Exists(Path.Combine(Copy, "browser")));
    }

    [Fact]
    public void A_half_removed_copy_gets_its_executables_back_and_keeps_what_it_has()
    {
        FolderCopy.FillMissing(App, Copy, ["browser"]);
        // As RemoveOld leaves one whose folder was in use: the executables gone, the rest still there.
        File.Delete(Path.Combine(Copy, "App.exe"));
        File.Delete(Path.Combine(Copy, "Helper.exe"));
        File.WriteAllText(Path.Combine(Copy, "runtimes", "win-x64", "native.dll"), "in use");

        Assert.Equal(2, FolderCopy.FillMissing(App, Copy, ["browser"]));

        Assert.Equal("helper", File.ReadAllText(Path.Combine(Copy, "Helper.exe")));
        Assert.Equal("app", File.ReadAllText(Path.Combine(Copy, "App.exe")));
        // A file there is never overwritten: a running program may hold it.
        Assert.Equal("in use", File.ReadAllText(Path.Combine(Copy, "runtimes", "win-x64", "native.dll")));
    }
}
