namespace Fili.Peguwire.UnitTests;

/// <summary>The tests' own temp folder: made at once, gone afterwards with all it holds, and never a cleanup error.</summary>
public sealed class TempFolderTests
{
    [Fact]
    public void It_is_made_at_once_and_gone_with_everything_in_it_after()
    {
        var folder = new TempFolder("peguwire-tempfolder-");
        Assert.True(Directory.Exists(folder.Path));
        Directory.CreateDirectory(Path.Combine(folder.Path, "inner"));
        File.WriteAllText(Path.Combine(folder.Path, "inner", "a.txt"), "a");

        folder.Dispose();

        Assert.False(Directory.Exists(folder.Path));
        folder.Dispose(); // already gone: nothing to say
    }

    [Fact]
    public void A_file_still_held_open_leaves_the_folder_without_an_error()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to delete a file held open.");
        var folder = new TempFolder("peguwire-tempfolder-");
        var held = File.Open(Path.Combine(folder.Path, "held.log"), FileMode.Create, FileAccess.Write, FileShare.None);

        folder.Dispose();

        Assert.True(Directory.Exists(folder.Path));
        held.Dispose();
        folder.Dispose();
        Assert.False(Directory.Exists(folder.Path));
    }
}
