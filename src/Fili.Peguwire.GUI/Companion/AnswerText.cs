using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Fili.Peguwire.Companion;

/// <summary>
/// Shows a brain's answer in a <see cref="SelectableTextBlock"/> with the small Markdown subset (<see cref="AnswerMarkdown"/>,
/// D97): bold, italics, inline code in the monospace font, and list items with their marker and indent. Nothing becomes a
/// link. Its spoken name is the answer without marks, so a screen reader never says "star star".
/// </summary>
public static class AnswerText
{
    public static readonly AttachedProperty<string?> MarkdownProperty =
        AvaloniaProperty.RegisterAttached<SelectableTextBlock, string?>("Markdown", typeof(AnswerText));

    public static string? GetMarkdown(SelectableTextBlock block) => block.GetValue(MarkdownProperty);

    public static void SetMarkdown(SelectableTextBlock block, string? value) => block.SetValue(MarkdownProperty, value);

    static AnswerText() => MarkdownProperty.Changed.AddClassHandler<SelectableTextBlock>((block, e) => Show(block, e.NewValue as string));

    static void Show(SelectableTextBlock block, string? markdown)
    {
        var inlines = new InlineCollection();
        var lines = AnswerMarkdown.Parse(markdown);
        var mono = block.TryFindResource("PeguMonoFontFamily", out var found) && found is FontFamily family ? family : TokenOf.TerminalFont;
        for (var i = 0; i < lines.Count; i++)
        {
            if (i > 0)
                inlines.Add(new LineBreak());
            var line = lines[i];
            if (line.Marker is { } marker)
                inlines.Add(new Run(new string(' ', line.Depth * 2) + marker + " "));
            foreach (var span in line.Spans)
            {
                var run = new Run(span.Text);
                if (span.Style.HasFlag(AnswerStyle.Bold))
                    run.FontWeight = FontWeight.Bold;
                if (span.Style.HasFlag(AnswerStyle.Italic))
                    run.FontStyle = FontStyle.Italic;
                if (span.Style.HasFlag(AnswerStyle.Code))
                    run.FontFamily = mono;
                inlines.Add(run);
            }
        }
        block.Inlines = inlines;
        AutomationProperties.SetName(block, AnswerMarkdown.Plain(markdown));
    }
}
