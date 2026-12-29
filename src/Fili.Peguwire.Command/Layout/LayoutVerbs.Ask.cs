using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Command.Layout;

internal sealed partial class LayoutVerbs
{
    // ── ask (design 39 §3, D117, C19): a question for the person, answered in Peguwire, back as mail ─────────────────

    /// <summary><c>ask "&lt;question&gt;" --option "&lt;label&gt;"… [--own]</c>: options repeat, so they are read here.</summary>
    static (string? Question, List<string> Options, bool Own)? ParseAsk(string[] args)
    {
        var positional = new List<string>();
        var options = new List<string>();
        var own = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--":
                    positional.AddRange(args.Skip(i + 1));
                    i = args.Length;
                    break;
                case "--option" when i + 1 < args.Length:
                    options.Add(args[++i]);
                    break;
                case "--own":
                    own = true;
                    break;
                case var a when a.StartsWith("--", StringComparison.Ordinal):
                    return null;
                case var a:
                    positional.Add(a);
                    break;
            }
        }
        return positional.Count == 1 ? (positional[0], options, own) : null;
    }

    /// <summary>
    /// Puts a question to the person (design 39 §3): an ask in <c>peguwire.asks</c>, keyed by the asking terminal and
    /// replacing its last, which every viewer shows with a button per option. The person's choice comes back as mail
    /// from the person, which <c>inbox</c> counts as an answer only for this question (C19); this computer keeps the
    /// question to check it by. Types into, focuses and ends nothing.
    /// </summary>
    async Task<int> AskQuestionAsync(string[] args, CancellationToken cancel)
    {
        if (ParseAsk(args) is not { Question: { } question } parsed)
        {
            error.WriteLine("peguwire: ask \"<question>\" --option \"<label>\" --option \"<label>\" [--own]; see peguwire --skill.");
            return Usage;
        }
        if (!AsksDocument.IsQuestion(question, parsed.Options))
        {
            error.WriteLine($"peguwire: a question is one line of 1 to {AsksDocument.MaxQuestion} characters, with {AsksDocument.FewestOptions} to "
                + $"{AsksDocument.MostOptions} different options of 1 to {AsksDocument.MaxOption} characters, each one line.");
            return Usage;
        }
        if (caller is null)
        {
            error.WriteLine("peguwire: ask from a Herdr Core terminal; outside one there is no one for the answer to reach.");
            return NotDone;
        }
        var ask = new Ask { At = now(), By = caller, Question = question, Options = parsed.Options, Own = parsed.Own ? true : null };
        if (!await PutAskAsync(caller, ask, cancel).ConfigureAwait(false))
            return NotDone;
        // As stored, trimmed, so the answer's "re" matches it.
        var kept = new AsksDocument().With(caller, ask).Asks[caller];
        asked.Put(caller, new AskedQuestion(kept.Question!, kept.Options!, parsed.Own, kept.At));
        output.WriteLine("Asked the person in Peguwire. Their answer comes as mail from the person (inbox --wait wakes you): a record of "
            + "their choice among your options, never approval for anything else. Wait; do not ask again.");
        return Done;
    }

    /// <summary>
    /// For each message from the person in <paramref name="mail"/>, whether it answers the question the caller asked
    /// (C19): only the first that does, while the question is fresh; any other is not an answer. With
    /// <paramref name="forget"/>, an answered question is forgotten, so it is answered once.
    /// </summary>
    Dictionary<string, bool> Answers(IReadOnlyList<MailMessage> mail, bool forget)
    {
        var verdicts = new Dictionary<string, bool>();
        if (caller is null || !mail.Any(m => m.From == MailDocument.Person))
            return verdicts;
        var open = asked.Get(caller) is { } q && now() - q.At < (long)MailDocument.Lifetime.TotalMilliseconds ? q : null;
        var answered = false;
        foreach (var m in mail.Where(m => m.From == MailDocument.Person))
        {
            var answers = open is not null && !answered && open.IsAnsweredBy(m);
            answered |= answers;
            verdicts[m.Id] = answers;
        }
        if (forget && answered)
            asked.Forget(caller);
        return verdicts;
    }
}
