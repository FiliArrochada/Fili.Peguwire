using System.Text.Json;
using Fili.Peguwire.Command.Reporting;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Command.Layout;

/// <summary>A question a terminal put to the person with <c>peguwire ask</c> (design 39 §3), as it was asked.</summary>
internal sealed record AskedQuestion(string Question, IReadOnlyList<string> Options, bool Own, long At)
{
    /// <summary>
    /// Whether <paramref name="message"/> answers this question (C19): it names this question in <c>re</c>, and its text is
    /// one of the options offered, or any words where the person was let answer in their own. Anyone with the core can
    /// write a message from the person, so this is all an answer is: a choice among what was asked.
    /// </summary>
    public bool IsAnsweredBy(MailMessage message) =>
        message.Re == Question && (Options.Contains(message.Text, StringComparer.Ordinal) || (Own && !string.IsNullOrWhiteSpace(message.Text)));
}

/// <summary>Each terminal's open question, kept on its own computer, never in the core, where anyone could rewrite it.</summary>
internal interface IAskedQuestions
{
    AskedQuestion? Get(string terminal);
    void Put(string terminal, AskedQuestion question);
    void Forget(string terminal);
}

/// <summary>
/// The open questions as files beside the reporter's records (<see cref="RecordStore.Folder"/>, the user's own), one per
/// session and terminal, written whole to a temporary file and moved over the last. Unreadable is none.
/// </summary>
internal sealed class AskedQuestionsFiles(string folder, string session) : IAskedQuestions
{
    /// <summary>The user's own folder, for <paramref name="session"/> (null: the default core).</summary>
    public static AskedQuestionsFiles For(string? session) => new(RecordStore.Folder(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR"),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()), session ?? "");

    public AskedQuestion? Get(string terminal)
    {
        try
        {
            using var read = JsonDocument.Parse(File.ReadAllBytes(FileOf(terminal)));
            var r = read.RootElement;
            return new AskedQuestion(r.GetProperty("question").GetString()!,
                r.GetProperty("options").EnumerateArray().Select(o => o.GetString()!).ToList(),
                r.GetProperty("own").GetBoolean(), r.GetProperty("at").GetInt64());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException
            or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    public void Put(string terminal, AskedQuestion question)
    {
        var file = FileOf(terminal);
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
        {
            w.WriteStartObject();
            w.WriteString("question", question.Question);
            w.WriteStartArray("options");
            foreach (var o in question.Options)
                w.WriteStringValue(o);
            w.WriteEndArray();
            w.WriteBoolean("own", question.Own);
            w.WriteNumber("at", question.At);
            w.WriteEndObject();
        }
        var temporary = file + ".tmp";
        File.WriteAllBytes(temporary, stream.ToArray());
        File.Move(temporary, file, overwrite: true);
    }

    public void Forget(string terminal)
    {
        try
        {
            File.Delete(FileOf(terminal));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    string FileOf(string terminal)
    {
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return Path.Combine(folder, $"asked-{Safe(session)}-{Safe(terminal)}.json");
    }

    static string Safe(string text) => string.Concat(text.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
}

/// <summary>Open questions for this process alone: what tests and a verbs object given no store use.</summary>
internal sealed class MemoryAskedQuestions : IAskedQuestions
{
    readonly Dictionary<string, AskedQuestion> _open = [];

    public AskedQuestion? Get(string terminal) => _open.GetValueOrDefault(terminal);
    public void Put(string terminal, AskedQuestion question) => _open[terminal] = question;
    public void Forget(string terminal) => _open.Remove(terminal);
}
