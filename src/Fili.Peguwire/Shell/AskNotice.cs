using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// An agent asking the person to look (<c>peguwire flag</c>, design 21 §5), or to let this computer's terminals
/// reach a computer it joined (<c>peguwire link</c>/<c>unlink</c>, §10.3): which terminal, and the agent's note
/// shown as written. <see cref="Show"/> opens it by the usual rules; <see cref="Review"/>, where this window
/// can link that computer, opens the same option and confirmation as *Get access*. Either clears the ask for
/// every viewer, as does <see cref="Dismiss"/>. A handed command (<c>peguwire hand</c>, design 35 §4 item 4, D85) is shown
/// word for word with <see cref="Copy"/>, which keeps the notice. A question (<c>peguwire ask</c>, design 39 §3, D117) has
/// a button per option and, where the agent allows it, a box for the person's own words: the choice goes back to the
/// agent as the one message the app writes, a record of it, never approval. Never moves focus, switches anything, links
/// or runs by itself.
/// </summary>
public sealed class AskNotice
{
    internal AskNotice(string key, string terminal, Ask ask, Func<Task> show, Func<Task> dismiss, LinkReach reach = LinkReach.Elsewhere, Func<Task>? review = null,
        Func<string, Task>? copy = null, Func<string, Task>? answer = null)
    {
        if (ask.Wants == "question" && answer is not null)
        {
            Question = ask.Question!.Trim();
            Options = ask.Options!.Select(o => new AskOption(o.Trim(), answer)).ToList();
            Own = ask.Own == true;
        }
        SendOwn = new AsyncRelayCommand(() => answer is not null && OwnWords is { } words ? answer(words.Trim()) : Task.CompletedTask,
            () => Own && !string.IsNullOrWhiteSpace(OwnWords) && OwnWords.Trim().Length <= MailDocument.MaxText);
        Key = key;
        Terminal = terminal;
        At = ask.At;
        Note = ask.Note;
        Computer = ask.Computer;
        Stop = ask.Link is null && ask.Unlink is not null;
        Command = Computer is null && AsksDocument.IsCommand(ask.Command) ? ask.Command!.Trim() : null;
        Copy = new AsyncRelayCommand(() => Command is { } c && copy is not null ? copy(c) : Task.CompletedTask, () => Command is not null && copy is not null);
        Show = new AsyncRelayCommand(show);
        Dismiss = new AsyncRelayCommand(dismiss);
        CanReview = Computer is not null && reach == LinkReach.Here && review is not null;
        Review = new AsyncRelayCommand(review ?? (() => Task.CompletedTask), () => CanReview);
        Where = Computer is null || CanReview ? null
            : reach == LinkReach.NotJoined ? Fmt(Tr.Ask_LinkNotJoined, Computer) : Fmt(Tr.Ask_LinkElsewhere, Tr.Pair_Join);
    }

    /// <summary>Its computer and address, and when it was asked: a new flag on the same terminal is a new notice.</summary>
    internal string Key { get; }

    /// <summary>The terminal's name as the sidebar shows it: the one to look at, or the one asking for a link.</summary>
    public string Terminal { get; }

    /// <summary>When it was asked, Unix milliseconds.</summary>
    public long At { get; }

    /// <summary>The agent's note, plain text, untranslated; null when it left none.</summary>
    public string? Note { get; }

    public bool HasNote => Note is not null;

    /// <summary>The joined computer a link request names, as the agent gave it; null for an ask to look.</summary>
    public string? Computer { get; }

    /// <summary>The command an agent handed the person, word for word; null when it handed none (or one that is not one line).</summary>
    public string? Command { get; }

    public bool HasCommand => Command is not null;

    /// <summary>The request is to stop reaching <see cref="Computer"/>.</summary>
    public bool Stop { get; }

    /// <summary>This window can link <see cref="Computer"/>: it runs on the asking terminal's computer, which joined it.</summary>
    public bool CanReview { get; }

    /// <summary>Why this window cannot (where to do it instead); null for an ask to look or one it can review.</summary>
    public string? Where { get; }

    public bool HasWhere => Where is not null;

    /// <summary>The question an agent put to the person, as written; null for any other ask (or one this window cannot answer).</summary>
    public string? Question { get; }

    public bool HasQuestion => Question is not null;

    /// <summary>The choices offered with <see cref="Question"/>, each a button that answers with it.</summary>
    public IReadOnlyList<AskOption> Options { get; } = [];

    /// <summary>The person may answer <see cref="Question"/> in their own words.</summary>
    public bool Own { get; }

    string? _ownWords;

    /// <summary>The person's own answer, as they type it.</summary>
    public string? OwnWords
    {
        get => _ownWords;
        set
        {
            _ownWords = value;
            SendOwn.NotifyCanExecuteChanged();
        }
    }

    /// <summary>Sends <see cref="OwnWords"/> as the answer, once there are some.</summary>
    public IAsyncRelayCommand SendOwn { get; }

    /// <summary>"lead asks you to look", "lead asks to reach desk", "lead hands you a command to run", "lead asks you".</summary>
    public string Title => Computer is not null ? Fmt(Stop ? Tr.Ask_UnlinkTitle : Tr.Ask_LinkTitle, Terminal, Computer)
        : Command is not null ? Fmt(Tr.Ask_CommandTitle, Terminal) : Question is not null ? Fmt(Tr.Ask_QuestionTitle, Terminal) : Fmt(Tr.Ask_Title, Terminal);

    /// <summary>
    /// What a screen reader says of it: the title, the command or question, the note, then where to do it, that Peguwire
    /// never runs it, or what an answer is.
    /// </summary>
    public string Spoken => string.Join(": ", new[]
    {
        Title, Command, Question, Note, Where, Command is null ? null : Tr.Ask_CommandNever, Question is null ? null : Tr.Ask_AnswerNote,
    }.OfType<string>());

    public IAsyncRelayCommand Show { get; }

    public IAsyncRelayCommand Dismiss { get; }

    public IAsyncRelayCommand Review { get; }

    /// <summary>Puts <see cref="Command"/> on the clipboard as it is; the notice stays until shown or dismissed.</summary>
    public IAsyncRelayCommand Copy { get; }
}

/// <summary>One option of a question: the agent's words, and the button that answers with them.</summary>
public sealed class AskOption(string label, Func<string, Task> answer)
{
    public string Label { get; } = label;

    public IAsyncRelayCommand Choose { get; } = new AsyncRelayCommand(() => answer(label));
}

/// <summary>Whether a window can act on a link request.</summary>
public enum LinkReach
{
    /// <summary>On another computer, or a phone or page: no link from here.</summary>
    Elsewhere,

    /// <summary>On the asking terminal's computer, which has not joined a computer of that name.</summary>
    NotJoined,

    /// <summary>On the asking terminal's computer, which joined it: *Review* opens the link option.</summary>
    Here,
}
