using System.Text.RegularExpressions;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The desktop's Main runs on an STA thread: Windows' clipboard and drag and drop are OLE, which an MTA
/// thread cannot use. A method once added between the attribute and Main took it, and every copy
/// failed (CO_E_NOTINITIALIZED). The desktop head is not referenced here, so its source is read.
/// </summary>
public class DesktopStartTests
{
    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    [Fact]
    public void Main_is_marked_STAThread()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Fili.Peguwire.Desktop", "Program.cs"));
        // The attribute, then only comments or blank lines, then Main.
        Assert.Matches(new Regex(@"\[STAThread\]\s*(?://[^\n]*\s*)*public static int Main\("), source);
        Assert.Single(Regex.Matches(source, @"\[STAThread\]"));
    }
}
