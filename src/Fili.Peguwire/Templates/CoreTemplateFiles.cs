using System.Buffers;
using System.Text;
using System.Text.Json;
using HerdrNet;

namespace Fili.Peguwire.Templates;

/// <summary>
/// A core's template files, through <c>machine.exec</c>, <c>file.read</c> and <c>file.write</c> (hc 0.1.18+),
/// called raw: HerdrNet does not model them yet. Failures are the core's <see cref="HerdrException"/>s.
/// </summary>
public static class CoreTemplateFiles
{
    public const string MachineExec = "machine.exec", FileRead = "file.read", FileWrite = "file.write";

    /// <summary>The core's templates folder on its computer (<see cref="TemplateFolder"/>); null when its shell did not say.</summary>
    public static async Task<string?> FindFolderAsync(HerdrConnection core) =>
        TemplateFolder.FromWindows(await ShellLineAsync(core, TemplateFolder.WindowsLine).ConfigureAwait(false))
        ?? TemplateFolder.FromUnix(await ShellLineAsync(core, TemplateFolder.UnixLine).ConfigureAwait(false));

    /// <summary>The text of <paramref name="name"/>'s file in <paramref name="folder"/>.</summary>
    public static async Task<string> ReadAsync(HerdrConnection core, string folder, string name)
    {
        var result = await core.RawCallAsync(FileRead, Params(w => w.WriteString("path", TemplateFolder.FileOf(folder, name)))).ConfigureAwait(false);
        return result.TryGetProperty("text", out var text) ? text.GetString() ?? "" : "";
    }

    /// <summary>Writes the template's file in <paramref name="folder"/>; the core makes the folder if it is missing.</summary>
    public static Task WriteAsync(HerdrConnection core, string folder, TemplateDocument template) =>
        core.RawCallAsync(FileWrite, Params(w =>
        {
            w.WriteString("path", TemplateFolder.FileOf(folder, template.Name));
            w.WriteString("data", Convert.ToBase64String(Encoding.UTF8.GetBytes(template.Render())));
        }));

    /// <summary>What <paramref name="line"/> printed in the computer's own shell; empty when it failed there.</summary>
    static async Task<string> ShellLineAsync(HerdrConnection core, string line)
    {
        var result = await core.RawCallAsync(MachineExec, Params(w =>
        {
            w.WriteString("line", line);
            w.WriteNumber("timeout", 15);
        })).ConfigureAwait(false);
        if (!result.TryGetProperty("code", out var code) || code.ValueKind != JsonValueKind.Number || code.GetInt32() != 0)
            return "";
        return result.TryGetProperty("stdout", out var stdout) && stdout.GetString() is { } base64
            ? Encoding.UTF8.GetString(Convert.FromBase64String(base64))
            : "";
    }

    /// <summary>A parameters object, written by hand: no reflection, so trimmed heads keep working.</summary>
    static JsonElement Params(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            write(writer);
            writer.WriteEndObject();
        }
        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }
}
