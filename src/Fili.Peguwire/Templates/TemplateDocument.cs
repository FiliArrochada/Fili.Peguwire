using System.Text;
using System.Text.RegularExpressions;

namespace Fili.Peguwire.Templates;

/// <summary>
/// A Herdr Core template as the file holds it (<c>&lt;name&gt;.md</c> in the core's templates folder):
/// frontmatter with <c>name</c>, <c>description</c> and <c>command</c>, then the instructions the core
/// sends, with the task, as the agent's first message. Other frontmatter lines (the core's overrides,
/// such as the submit key) are kept as they are.
/// </summary>
public sealed record TemplateDocument(string Name, string Description, string Command, string Instructions)
{
    static readonly Regex NamePattern = new("^[a-z0-9][a-z0-9._-]{0,31}$", RegexOptions.CultureInvariant);

    /// <summary>Frontmatter lines besides the three edited here, kept in their order.</summary>
    public IReadOnlyList<string> OtherLines { get; init; } = [];

    /// <summary>
    /// A name the file and <c>hc run &lt;name&gt;</c> can both carry: 1-32 of <c>a-z 0-9 . _ -</c>, starting
    /// with a letter or digit (no hidden file, no path).
    /// </summary>
    public static bool IsValidName(string name) => NamePattern.IsMatch(name);

    /// <summary>The file's text: frontmatter, then the instructions, with Unix line ends.</summary>
    public string Render()
    {
        var text = new StringBuilder("---\n")
            .Append("name: ").Append(Name).Append('\n')
            .Append("description: ").Append(Description).Append('\n')
            .Append("command: ").Append(Command).Append('\n');
        foreach (var line in OtherLines)
            text.Append(line).Append('\n');
        text.Append("---\n");
        var body = Instructions.Replace("\r\n", "\n").Trim('\n');
        if (body.Length > 0)
            text.Append(body).Append('\n');
        return text.ToString();
    }

    /// <summary>
    /// Reads a template file; null when it has no frontmatter the core could read either (it must start
    /// with <c>---</c> and close it). A missing name is <paramref name="fileName"/>'s, as the core runs it by
    /// that.
    /// </summary>
    public static TemplateDocument? Parse(string text, string fileName)
    {
        var lines = text.Replace("\r\n", "\n").TrimStart('﻿').Split('\n');
        if (lines.Length == 0 || lines[0].TrimEnd() != "---")
            return null;
        var close = Array.FindIndex(lines, 1, l => l.TrimEnd() == "---");
        if (close < 0)
            return null;

        string? name = null, description = null, command = null;
        var other = new List<string>();
        foreach (var line in lines[1..close])
        {
            var colon = line.IndexOf(':');
            var key = colon > 0 ? line[..colon].Trim() : "";
            var value = colon > 0 ? line[(colon + 1)..].Trim() : "";
            switch (key)
            {
                case "name": name = value; break;
                case "description": description = value; break;
                case "command": command = value; break;
                default:
                    if (line.Trim().Length > 0)
                        other.Add(line);
                    break;
            }
        }
        var body = string.Join('\n', lines[(close + 1)..]).Trim('\n');
        return new TemplateDocument(name is { Length: > 0 } ? name : fileName, description ?? "", command ?? "", body) { OtherLines = other };
    }
}
