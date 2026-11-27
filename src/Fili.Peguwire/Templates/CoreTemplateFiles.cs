using System.Text;
using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.Templates;

/// <summary>
/// A core's template files, through <c>machine.exec</c>, <c>file.read</c> and <c>file.write</c> (hc 0.1.18+).
/// Failures are the core's <see cref="HerdrException"/>s.
/// </summary>
public static class CoreTemplateFiles
{
    /// <summary>The core's templates folder on its computer (<see cref="TemplateFolder"/>); null when its shell did not say.</summary>
    public static async Task<string?> FindFolderAsync(HerdrConnection core) =>
        TemplateFolder.FromWindows(await ShellLineAsync(core, TemplateFolder.WindowsLine).ConfigureAwait(false))
        ?? TemplateFolder.FromUnix(await ShellLineAsync(core, TemplateFolder.UnixLine).ConfigureAwait(false));

    /// <summary>The text of <paramref name="name"/>'s file in <paramref name="folder"/>.</summary>
    public static async Task<string> ReadAsync(HerdrConnection core, string folder, string name) =>
        (await core.Files.ReadAsync(TemplateFolder.FileOf(folder, name)).ConfigureAwait(false)).Text;

    /// <summary>Writes the template's file in <paramref name="folder"/>; the core makes the folder if it is missing.</summary>
    public static Task WriteAsync(HerdrConnection core, string folder, TemplateDocument template) =>
        core.Files.WriteAsync(TemplateFolder.FileOf(folder, template.Name), Encoding.UTF8.GetBytes(template.Render()));

    /// <summary>What <paramref name="line"/> printed in the computer's own shell; empty when it failed there.</summary>
    static async Task<string> ShellLineAsync(HerdrConnection core, string line)
    {
        var result = await core.Machines.ExecAsync(new ExecOptions { Line = line, Timeout = TimeSpan.FromSeconds(15) }).ConfigureAwait(false);
        return result.Code == 0 ? Encoding.UTF8.GetString(result.Stdout) : "";
    }
}
