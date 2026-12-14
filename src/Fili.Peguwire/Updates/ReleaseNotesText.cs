using System.Text;
using System.Text.RegularExpressions;

namespace Fili.Peguwire.Updates;

/// <summary>What a block of release notes is: a heading (its level 1–6), an item of a list, or a paragraph.</summary>
public enum NoteKind
{
    Heading,
    Item,
    Text,
}

/// <summary>One block of release notes as shown: plain words, with what was bold as its own part.</summary>
/// <param name="Bold">The item's bold headline (docs/versions/README.md: each item starts with one); empty when none.</param>
public sealed record NoteBlock(NoteKind Kind, string Bold, string Text, int Level = 0);

/// <summary>
/// Reads the Markdown a version's notes are written in (docs/versions/README.md: headings, items with a bold
/// headline, paragraphs, links; never HTML), for the app to show without a Markdown renderer. What it does
/// not know stays as its words: nothing is lost, only shown plainer.
/// </summary>
public static partial class ReleaseNotesText
{
    public static IReadOnlyList<NoteBlock> Read(string markdown)
    {
        var blocks = new List<NoteBlock>();
        var text = Comment().Replace(markdown.ReplaceLineEndings("\n"), "");
        NoteKind? kind = null;
        var words = new StringBuilder();

        void Close()
        {
            if (kind is { } k && words.Length > 0)
                blocks.Add(Block(k, words.ToString()));
            kind = null;
            words.Clear();
        }

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Trim().Length == 0)
            {
                Close();
                continue;
            }
            if (Heading().Match(line) is { Success: true } heading)
            {
                Close();
                blocks.Add(new NoteBlock(NoteKind.Heading, "", Plain(heading.Groups[2].Value), heading.Groups[1].Length));
                continue;
            }
            if (Item().Match(line) is { Success: true } item)
            {
                Close();
                kind = NoteKind.Item;
                words.Append(item.Groups[1].Value.Trim());
                continue;
            }
            // A continuation of the item or paragraph above, or a paragraph's first line.
            kind ??= NoteKind.Text;
            words.Append(words.Length > 0 ? " " : "").Append(line.Trim());
        }
        Close();
        return blocks;
    }

    /// <summary>An item or paragraph: its leading bold part apart (the item's headline), the rest as words.</summary>
    static NoteBlock Block(NoteKind kind, string markdown) =>
        Lead().Match(markdown) is { Success: true } lead
            ? new NoteBlock(kind, Plain(lead.Groups[1].Value), Plain(lead.Groups[2].Value))
            : new NoteBlock(kind, "", Plain(markdown));

    /// <summary>Words without Markdown's marks: a link is its text, emphasis and code their words.</summary>
    static string Plain(string markdown) => Marks().Replace(Link().Replace(markdown, "$1"), "").Trim();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"^(#{1,6})\s+(.*)$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\s*[-*+]\s+(.*)$")]
    private static partial Regex Item();

    [GeneratedRegex(@"^\*\*(.+?)\*\*\s*(.*)$", RegexOptions.Singleline)]
    private static partial Regex Lead();

    [GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"\*\*|__|`")]
    private static partial Regex Marks();
}
