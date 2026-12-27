using Fili.Peguwire.Pasture;

namespace Fili.Peguwire.UnitTests;

/// <summary>The Linux bleat's file (PR-19): the user's own folder, a name no one can know in advance, gone on close.</summary>
public sealed class BleatFileTests : IDisposable
{
    readonly TempFolder _temp = new("peguwire-bleat-");

    /// <summary>The runtime folder, not made yet: a test makes it, or writing does.</summary>
    string _root => Path.Combine(_temp.Path, "run");

    public void Dispose() => _temp.Dispose();

    [Theory]
    [InlineData("/run/user/1000", "/home/ana", "/run/user/1000")]
    [InlineData(null, "/home/ana", "/home/ana/.cache/peguwire")]
    [InlineData("", "/home/ana", "/home/ana/.cache/peguwire")]
    [InlineData("run/user", "/home/ana", "/home/ana/.cache/peguwire")] // a relative runtime folder is not trusted
    public void The_file_lives_in_the_users_own_folder_never_the_shared_temp(string? runtime, string home, string expected) =>
        Assert.Equal(expected.Replace('/', Path.DirectorySeparatorChar), BleatFile.Folder(runtime, home.Replace('/', Path.DirectorySeparatorChar)).Replace('/', Path.DirectorySeparatorChar));

    [Fact]
    public void Each_run_writes_a_new_name_and_deletes_it_on_close()
    {
        byte[] wav = [1, 2, 3];
        var folder = Path.Combine(_root, "cache");

        using var first = BleatFile.Write(folder, wav);
        var second = BleatFile.Write(folder, wav);

        Assert.Equal(wav, File.ReadAllBytes(first.Path));
        Assert.NotEqual(first.Path, second.Path); // nothing to plant in advance
        Assert.StartsWith(folder, first.Path, StringComparison.Ordinal);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(first.Path));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
        }
        second.Dispose();
        Assert.False(File.Exists(second.Path));
        Assert.True(File.Exists(first.Path));
    }

    [Fact]
    public void A_file_a_player_still_holds_open_closes_without_an_error()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to delete a file held open.");
        var bleat = BleatFile.Write(Path.Combine(_root, "cache"), [1, 2, 3]);

        using (new FileStream(bleat.Path, FileMode.Open, FileAccess.Read, FileShare.Read))
            bleat.Dispose(); // no throw: the player has it

        Assert.True(File.Exists(bleat.Path));
    }
}
