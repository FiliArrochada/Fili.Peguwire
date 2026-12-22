using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Connection;
using static Fili.Peguwire.Localization.Texts;
using static Fili.Peguwire.Shell.DialogParts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The main view's dialogs built in code: a question with its safe answer the default, a message, a prompt, a card
/// with OK, release notes, an agent's details, an agent-setup change, ssh's question. How each looks lives here;
/// what is asked and what follows a yes stays with the view (<see cref="MainView"/>).
/// </summary>
/// <param name="owner">The view the dialogs belong to: its theme's resources and tokens.</param>
/// <param name="dialogs">Where they open (<see cref="MainView.Dialogs"/>), read each time: the desktop replaces it.</param>
internal sealed class ShellDialogs(Control owner, Func<IDialogHost> dialogs)
{
    IDialogHost Dialogs => dialogs();

    internal Control SshQuestionContent(string title, SshQuestion question, bool hostKey, Action<object?> close)
    {
        var body = Body(12, 560);
        AddHeading(body, Dialogs, title);
        body.Children.Add(new TextBlock { Text = hostKey ? Tr.Ssh_HostKeyNote : Tr.Ssh_AskNote, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap });
        // ssh's words, never translated: they carry the host, the key type and the fingerprint.
        body.Children.Add(new SelectableTextBlock
        {
            Text = question.Prompt.Trim(),
            FontFamily = TokenOf.TerminalFont,
            FontSize = TokenOf.CaptionFontSize(owner),
            TextWrapping = TextWrapping.Wrap,
        });
        // Trusting is never the default: Enter and Esc both cancel.
        var cancel = Cancel(() => close(null), isDefault: hostKey);
        Button go;
        if (hostKey)
        {
            go = new Button { Classes = { "filled", "primary" } }.WithIcon(Material.Icons.MaterialIconKind.ShieldCheck, Tr.Ssh_Trust);
            go.Click += (_, _) => close(SshQuestion.Yes);
            FocusWhenShown(cancel);
        }
        else
        {
            var box = new TextBox { PasswordChar = '•', MinWidth = 300 };
            AutomationProperties.SetName(box, Tr.Ssh_Answer);
            body.Children.Add(box);
            go = new Button { IsDefault = true, Classes = { "filled", "primary" } }.WithIcon(Material.Icons.MaterialIconKind.LanConnect, Tr.Ssh_Connect);
            go.Click += (_, _) => close(box.Text ?? "");
            FocusWhenShown(box);
        }

        body.Children.Add(Buttons(cancel, go));
        return body;
    }

    /// <summary>
    /// A question with Cancel (the default) and <paramref name="action"/>. A window's own title bar is
    /// narrow and the heading repeats the question, so <paramref name="windowTitle"/> can name it shorter
    /// there; an overlay, whose card shows the title as its heading, always gets the question.
    /// </summary>
    internal async Task<bool> Confirm(string title, string message, string action, bool destructive = true, string? windowTitle = null,
        IReadOnlyList<(string Caption, string Text)>? literals = null, Action<Action>? closer = null,
        Material.Icons.MaterialIconKind icon = Material.Icons.MaterialIconKind.Check)
    {
        var answer = await Dialogs.ShowAsync(Dialogs.ShowsTitle ? title : windowTitle ?? title, close =>
        {
            var cancel = Cancel(() => close(false));
            var go = new Button { Classes = { "filled", destructive ? "error" : "primary" } }.WithIcon(icon, action);
            go.Click += (_, _) => close(true);
            closer?.Invoke(() => close(false));
            FocusWhenShown(cancel);
            return Message(title, message, literals, cancel, go);
        });
        return answer is true;
    }

    /// <summary>
    /// Every fact the agent's hooks reported (docs/design/22 §J), label beside value, as it was when
    /// opened. Numbers and ids only, as the report carries; selectable, so a session id can be copied.
    /// </summary>
    internal Task ShowAgentDetailsAsync(TerminalItemViewModel terminal)
    {
        if (terminal.Agent is not { } report)
            return Task.CompletedTask;
        var title = $"{Tr.Agent_Details} · {terminal.Title}";
        return Dialogs.ShowAsync(title, close =>
        {
            var rows = AgentTexts.DetailRows(report, terminal.Clock);
            // Label, a usage window's bar (as the sidebar's limits line draws it), value; other facts span the bar's column.
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"), ColumnSpacing = 16, RowSpacing = 6 };
            for (var i = 0; i < rows.Count; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var label = new TextBlock { Text = rows[i].Label, Classes = { "body2" }, Foreground = owner.FindResource("FiliTextSecondaryBrush") as IBrush };
                // Heard in reading order, label then value ("Model", "opus"): a text is heard as its text, whatever name it is given.
                var value = new SelectableTextBlock { Text = rows[i].Value, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap };
                Grid.SetRow(label, i);
                Grid.SetRow(value, i);
                grid.Children.Add(label);
                if (rows[i].Bar is { } share)
                {
                    // Drawn only: the value beside it says the share in words, so a screen reader skips it.
                    var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
                    var band = AgentTexts.Band(share);
                    foreach (var filled in AgentTexts.QuotaCells(share))
                    {
                        var cell = new Border { Classes = { "quotaCell" } };
                        cell.Classes.Set("filled", filled);
                        cell.Classes.Set("mid", band == QuotaBand.Mid);
                        cell.Classes.Set("high", band == QuotaBand.High);
                        bar.Children.Add(cell);
                    }
                    AutomationProperties.SetAccessibilityView(bar, AccessibilityView.Raw);
                    Grid.SetRow(bar, i);
                    Grid.SetColumn(bar, 1);
                    Grid.SetColumn(value, 2);
                    grid.Children.Add(value);
                    grid.Children.Add(bar);
                }
                else
                {
                    Grid.SetColumn(value, 1);
                    Grid.SetColumnSpan(value, 2);
                    grid.Children.Add(value);
                }
            }
            var ok = Ok(close);
            var body = Body(16, 480);
            body.MinWidth = 320;
            AddHeading(body, Dialogs, title);
            body.Children.Add(grid);
            body.Children.Add(Buttons(ok));
            return body;
        });
    }

    /// <summary>
    /// Settings › Agents asks before it changes an agent's settings (D9): what Peguwire copies where,
    /// the change itself line by line (added lines marked +, taken out -), and what follows. Cancel is
    /// the default; the change is made only on Set up.
    /// </summary>
    internal async Task<bool> ConfirmSetupAsync(AgentSetup.SetupPreview preview)
    {
        var answer = await Dialogs.ShowAsync(preview.Title, close =>
        {
            var body = Body(12, 720);
            AddHeading(body, Dialogs, preview.Title);
            body.Children.Add(new SelectableTextBlock { Text = preview.Body, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap });
            var diff = new SelectableTextBlock { FontFamily = TokenOf.TerminalFont, FontSize = TokenOf.CaptionFontSize(owner) };
            var added = owner.FindResource("FiliSuccessTextBrush") as IBrush;
            var removed = owner.FindResource("FiliErrorTextBrush") as IBrush;
            var quiet = owner.FindResource("FiliTextSecondaryBrush") as IBrush;
            diff.Inlines = [];
            foreach (var line in preview.Diff)
            {
                // The mark says it as well as the colour: + added, - taken out.
                var (mark, brush) = line.Kind switch { '+' => ("+ ", added), '-' => ("- ", removed), '…' => ("  …", quiet), _ => ("  ", quiet) };
                diff.Inlines.Add(new Avalonia.Controls.Documents.Run(mark + line.Text + "\n") { Foreground = brush });
            }
            body.Children.Add(new Border
            {
                BorderThickness = new Thickness(1), BorderBrush = owner.FindResource("FiliDividerBrush") as IBrush,
                CornerRadius = TokenOf.Radius(owner), Padding = new Thickness(8),
                Child = new ScrollViewer { MaxHeight = 320, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = diff },
            });
            foreach (var note in preview.Notes)
                body.Children.Add(new TextBlock { Text = note, Classes = { "caption" }, TextWrapping = TextWrapping.Wrap, Foreground = quiet });
            var cancel = Cancel(() => close(false));
            var go = new Button { Classes = { "filled", "primary" } }.WithIcon(Material.Icons.MaterialIconKind.Wrench, preview.Action ?? Tr.Setup_Action);
            go.Click += (_, _) => close(true);
            FocusWhenShown(cancel);
            body.Children.Add(Buttons(cancel, go));
            return body;
        }, DialogSize.Form);
        return answer is true;
    }

    /// <summary>A dialog's content with *OK* under it, which closes it (and Escape, Enter).</summary>
    internal Control WithOk(Control content, Action<object?> close)
    {
        var ok = Ok(close);
        var body = Body(12, 560);
        body.Children.Add(content);
        body.Children.Add(Buttons(ok));
        return body;
    }

    /// <summary>
    /// A ready update's release notes (<see cref="Updates.ReleaseNotesText"/>): its headings, each item with its bold
    /// headline, and the words, selectable, in a scroll; one button closes it. The version heading the notes open
    /// with is left out: the dialog's title says it.
    /// </summary>
    internal Control NotesContent(string title, string markdown, Action<object?> close)
    {
        var body = Body(12, 640);
        AddHeading(body, Dialogs, title);
        var notes = new StackPanel { Spacing = 8 };
        foreach (var block in Updates.ReleaseNotesText.Read(markdown).SkipWhile(b => b is { Kind: Updates.NoteKind.Heading, Level: 1 }))
        {
            if (block.Kind == Updates.NoteKind.Heading)
            {
                notes.Children.Add(new TextBlock { Text = block.Text, Classes = { block.Level <= 2 ? "subtitle1" : "subtitle2" }, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
                continue;
            }
            var words = new SelectableTextBlock { Classes = { "body2" }, TextWrapping = TextWrapping.Wrap, Inlines = [] };
            if (block.Kind == Updates.NoteKind.Item)
                words.Inlines.Add(new Avalonia.Controls.Documents.Run("• "));
            if (block.Bold.Length > 0)
                words.Inlines.Add(new Avalonia.Controls.Documents.Run(block.Bold + " ") { FontWeight = FontWeight.SemiBold });
            words.Inlines.Add(new Avalonia.Controls.Documents.Run(block.Text));
            notes.Children.Add(words);
        }
        body.Children.Add(new ScrollViewer { MaxHeight = 420, Content = notes });
        var ok = Ok(close);
        body.Children.Add(Buttons(ok));
        return body;
    }

    /// <summary>A message with one OK button.</summary>
    internal Task Inform(string title, string message) => Dialogs.ShowAsync(title, close =>
    {
        var ok = Ok(close);
        return Message(title, message, ok);
    });

    /// <summary>A dialog's body: the title as a heading where the host does not show it, the text, the buttons at the right.</summary>
    internal Control Message(string title, string message, params Button[] buttons) => Message(title, message, null, buttons);

    /// <summary>
    /// As <see cref="Message(string, string, Button[])"/>, then each of <paramref name="literals"/>: its
    /// caption, and below it the text itself in the terminal's font, framed and selectable, so what will be
    /// typed or run stands apart from the dialog's own words.
    /// </summary>
    internal Control Message(string title, string message, IReadOnlyList<(string Caption, string Text)>? literals, params Button[] buttons)
    {
        var body = Body(16, literals is { Count: > 0 } ? 520 : 420);
        AddHeading(body, Dialogs, title);
        body.Children.Add(new TextBlock { Text = message, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap });
        foreach (var (caption, text) in literals ?? [])
            body.Children.Add(new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = caption, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap, Foreground = owner.FindResource("FiliTextSecondaryBrush") as IBrush },
                    new Border
                    {
                        BorderThickness = new Thickness(1), BorderBrush = owner.FindResource("FiliDividerBrush") as IBrush,
                        CornerRadius = TokenOf.Radius(owner), Padding = new Thickness(8),
                        Child = new SelectableTextBlock { Text = text, FontFamily = TokenOf.TerminalFont, FontSize = TokenOf.CaptionFontSize(owner), TextWrapping = TextWrapping.Wrap },
                    },
                },
            });
        body.Children.Add(Buttons(buttons));
        return body;
    }

    /// <summary>A one-line text prompt; null when cancelled.</summary>
    internal async Task<string?> Prompt(string title, string text, string? hint = null) =>
        await Dialogs.ShowAsync(title, close =>
        {
            var box = new TextBox { Text = text, MinWidth = 280 };
            var hintText = new TextBlock { Text = hint ?? "", Classes = { "caption" }, IsVisible = hint is not null, TextWrapping = TextWrapping.Wrap, MaxWidth = 280 };
            var ok = new Button { IsDefault = true, Classes = { "filled", "primary" } }.WithIcon(Material.Icons.MaterialIconKind.Check, Tr.Common_Ok);
            // OK is not Cancel here: Escape must not take what was typed.
            var cancel = Cancel(() => close(null), isDefault: false);
            ok.Click += (_, _) => close(box.Text);
            FocusWhenShown(box, box.SelectAll);
            var body = Body(12);
            // Like every other dialog: a heading where the host shows no title (a window shows it only in its bar).
            AddHeading(body, Dialogs, title, 280);
            body.Children.Add(box);
            body.Children.Add(hintText);
            body.Children.Add(Buttons(cancel, ok));
            return body;
        }) as string;
}
