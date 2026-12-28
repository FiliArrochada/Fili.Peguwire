using Fili.Peguwire.Settings;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Shell;

/// <summary>
/// What only the view can do for <see cref="MainViewModel"/>: open a dialog, ask and confirm, apply what needs the UI
/// toolkit (the theme), move focus, use the clipboard. The view attaches itself once (<see cref="MainViewModel.Attach"/>);
/// until then, or in tests that attach none, nothing is shown and every question is answered no.
/// </summary>
public interface IShellView
{
    /// <summary>Opens the new-terminal dialog.</summary>
    void ShowNewTerminal(NewTerminal.NewTerminalViewModel dialog);

    /// <summary>Opens a saved template's editor, over the new-terminal dialog.</summary>
    void ShowTemplateEditor(Templates.TemplateEditorViewModel editor);

    /// <summary>Opens the settings window.</summary>
    void ShowSettings(SettingsViewModel dialog);

    /// <summary>Opens the *Agents* window: the archived sessions compared.</summary>
    void ShowCompare(Sessions.CompareViewModel compare);

    /// <summary>A computer's Board page (design 38 §5); <paramref name="closed"/> once it is closed.</summary>
    void ShowBoard(Workspaces.BoardViewModel board, Action closed);

    void ShowAbout();

    void ShowGetStarted();

    /// <summary>Shows what each terminal state looks like.</summary>
    void ShowStates();

    void ShowRecentNotices();

    /// <summary>Opens *Pair a device*, or *Join a computer* with <paramref name="link"/> filled in.</summary>
    void ShowPair(string? link);

    /// <summary>
    /// Opens *Let this computer's terminals reach it* for the joined computer <paramref name="computer"/>, with
    /// the same confirmation as under it in *Get access* (an agent asked, <c>peguwire link</c>); done once closed.
    /// </summary>
    Task ShowLinkAsync(string computer);

    /// <summary>Asks before typing a companion's proposed answer (it types only on a yes).</summary>
    void ConfirmAnswer(AnswerConfirmation answer);

    /// <summary>Shows an agent-setup change word for word; true to make it.</summary>
    Task<bool> ConfirmSetupAsync(AgentSetup.SetupPreview preview);

    /// <summary>Asks <paramref name="question"/>, with <paramref name="action"/> on the button that says yes; true on a yes.</summary>
    Task<bool> ConfirmAsync(Question question, string action);

    /// <summary>Asks before a paste the program could run line by line, or a large one; true to paste.</summary>
    Task<bool> ConfirmPasteAsync(string address, int lines, int characters);

    /// <summary>Shows a tip by <paramref name="tip"/>'s key; false when it cannot be shown now.</summary>
    bool ShowTip(string tip);

    /// <summary>Applies saved settings only the view can (the theme, motion).</summary>
    void ApplySettings(AppSettings settings);

    void OpenPalette();

    void FocusSidebar();

    void ToggleCompanion();

    /// <summary>Asks for a name: the question, the name now, a hint (or null); null when cancelled.</summary>
    Task<string?> Prompt(string title, string text, string? hint);

    /// <summary>Shows an agent's details.</summary>
    Task AgentDetails(TerminalItemViewModel terminal);

    /// <summary>Asks before *Start fresh with handoff*, and starts it on a yes.</summary>
    Task ConfirmStartFresh(TerminalItemViewModel terminal);

    /// <summary>Asks before *End*, and ends on a yes.</summary>
    Task ConfirmEnd(TerminalItemViewModel terminal);

    /// <summary>Asks before *Remove from list*, and removes on a yes.</summary>
    Task ConfirmRemove(TerminalItemViewModel terminal);

    /// <summary>Puts text on the clipboard.</summary>
    Task CopyText(string text);
}
