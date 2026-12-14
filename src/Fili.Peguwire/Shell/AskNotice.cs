using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// An agent asking the person to look (<c>peguwire flag</c>, design 21 §5): which terminal, and the agent's
/// note shown as written. <see cref="Show"/> opens it by the usual rules; either button clears the ask for
/// every viewer. Never moves focus or switches anything by itself.
/// </summary>
public sealed class AskNotice
{
    internal AskNotice(string key, string terminal, Ask ask, Func<Task> show, Func<Task> dismiss)
    {
        Key = key;
        Terminal = terminal;
        At = ask.At;
        Note = ask.Note;
        Show = new AsyncRelayCommand(show);
        Dismiss = new AsyncRelayCommand(dismiss);
    }

    /// <summary>Its computer and address, and when it was asked: a new flag on the same terminal is a new notice.</summary>
    internal string Key { get; }

    /// <summary>The terminal's name as the sidebar shows it.</summary>
    public string Terminal { get; }

    /// <summary>When it was asked, Unix milliseconds.</summary>
    public long At { get; }

    /// <summary>The agent's note, plain text, untranslated; null when it left none.</summary>
    public string? Note { get; }

    public bool HasNote => Note is not null;

    /// <summary>"lead asks you to look".</summary>
    public string Title => Fmt(Tr.Ask_Title, Terminal);

    /// <summary>What a screen reader says of it: the title, then the note.</summary>
    public string Spoken => Note is null ? Title : $"{Title}: {Note}";

    public IAsyncRelayCommand Show { get; }

    public IAsyncRelayCommand Dismiss { get; }
}
