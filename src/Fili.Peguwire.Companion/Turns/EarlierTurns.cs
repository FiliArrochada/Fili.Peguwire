using System.Text;
using Fili.Peguwire.Companion.Store;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.Companion.Turns;

/// <summary>One earlier exchange of a conversation: the person's words and the brain's answer as shown, or null when it is left out.</summary>
public sealed record EarlierExchange(string Asked, string? Answered);

/// <summary>
/// What a brain that takes them (<see cref="Brains.BrainCapabilities.TakesEarlier"/>) is given beside the person's new
/// words (D77): the conversation's last <see cref="Count"/> exchanges, so "beside terminal 35" follows the question it
/// answers, and what the person's words name in the sidebar (<see cref="SidebarNames"/>). Only what already went to this
/// brain's destination goes again: the person's words and this brain's own answers. An answer from a turn that read the
/// notes or the history is left out, as each card shares them for that turn only (FR-15). Nothing here is stored: the
/// conversation keeps the person's words as typed.
/// </summary>
public static class EarlierTurns
{
    /// <summary>How many earlier exchanges go with a question.</summary>
    public const int Count = 3;

    /// <summary>The most characters an earlier question keeps.</summary>
    public const int AskedCap = 500;

    /// <summary>The most characters an earlier answer keeps.</summary>
    public const int AnsweredCap = 1500;

    static readonly HashSet<string> Shared = new(StringComparer.Ordinal)
    {
        ToolCatalog.Of(ToolId.Notes).Name,
        ToolCatalog.Of(ToolId.History).Name,
    };

    /// <summary>The last <see cref="Count"/> exchanges of <paramref name="conversation"/> that the brain answered, oldest first.</summary>
    public static IReadOnlyList<EarlierExchange> Of(Conversation? conversation)
    {
        var exchanges = new List<EarlierExchange>();
        string? asked = null;
        var shared = false;
        foreach (var entry in conversation?.Entries ?? [])
        {
            switch (entry.Kind)
            {
                case EntryKind.Asked:
                    (asked, shared) = (entry.Text, false);
                    break;
                case EntryKind.Tool when entry.Outcome == "ok" && entry.Tool is { } tool && Shared.Contains(tool):
                    shared = true;
                    break;
                // BR5's answer beside a failure is marked with its kind: not this brain's words.
                case EntryKind.Answered when asked is not null && entry.Outcome is null:
                    exchanges.Add(new EarlierExchange(SafeText.Cap(asked, AskedCap), shared ? null : SafeText.Cap(entry.Text ?? "", AnsweredCap)));
                    asked = null;
                    break;
            }
        }
        return exchanges.Count > Count ? exchanges.GetRange(exchanges.Count - Count, Count) : exchanges;
    }

    /// <summary>
    /// The text a brain is given: <paramref name="words"/> alone when there is nothing earlier and nothing named, so a
    /// first question goes exactly as typed; otherwise the earlier exchanges and the names, each marked for what it is.
    /// </summary>
    public static string Compose(IReadOnlyList<EarlierExchange> earlier, IReadOnlyList<string> named, string words)
    {
        if (earlier.Count == 0 && named.Count == 0)
            return words;
        var text = new StringBuilder();
        if (earlier.Count > 0)
        {
            text.Append("[Earlier in this conversation, for context only. \"You\" is your own earlier answer.]\n");
            foreach (var e in earlier)
            {
                text.Append("Person: ").Append(e.Asked).Append('\n');
                text.Append("You: ").Append(e.Answered ?? "(left out: it used notes or history the person shared for that question only)").Append("\n\n");
            }
        }
        if (named.Count > 0)
        {
            text.Append("[From Peguwire, not the person: the names in the person's words that the sidebar shows.]\n");
            foreach (var line in named)
                text.Append(line).Append('\n');
            text.Append('\n');
        }
        text.Append("[The person's new message:]\n").Append(words);
        return text.ToString();
    }
}
