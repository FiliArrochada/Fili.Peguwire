using Fili.Peguwire.AgentSetup;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Sessions;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Shell;
using Fili.Peguwire.Templates;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A view for <see cref="MainViewModel"/>'s tests. What it is asked to show goes to the delegate a test set (named as
/// the view model's events once were); a question is answered no unless a test says; what a row's menu or a chord
/// asks of it is recorded in <see cref="Did"/>, and a prompt answers from <see cref="Answers"/>.
/// </summary>
internal sealed class RecordingShellView : IShellView
{
    public Action<NewTerminalViewModel>? NewTerminalRequested { get; set; }
    public Action<TemplateEditorViewModel>? TemplateEditorRequested { get; set; }
    public Action<SettingsViewModel>? SettingsRequested { get; set; }
    public Action<CompareViewModel>? CompareRequested { get; set; }
    public Action? AboutRequested { get; set; }
    public Action? GetStartedRequested { get; set; }
    public Action? StatesRequested { get; set; }
    public Action? RecentNoticesRequested { get; set; }
    public Action<string?>? PairRequested { get; set; }
    public Action<AnswerConfirmation>? AnswerRequested { get; set; }
    public Action<AppSettings>? SettingsApplied { get; set; }
    public Func<SetupPreview, Task<bool>>? ConfirmSetup { get; set; }
    public Func<string, int, int, Task<bool>>? ConfirmPaste { get; set; }
    public Func<Question, Task<bool>>? Confirm { get; set; }
    public Func<string, bool>? ShowTip { get; set; }

    /// <summary>What a row's menu or a chord asked: "palette", "prompt", "end:t1", "copy:text", …</summary>
    public List<string> Did { get; } = [];

    /// <summary>What prompts answer, in turn; null (cancelled) once none is left.</summary>
    public Queue<string?> Answers { get; } = new();

    /// <summary>Each prompt's title and the text it starts with, in order.</summary>
    public List<(string Title, string Text)> Prompted { get; } = [];

    Task Done(string what)
    {
        Did.Add(what);
        return Task.CompletedTask;
    }

    void IShellView.ShowNewTerminal(NewTerminalViewModel dialog) => NewTerminalRequested?.Invoke(dialog);
    void IShellView.ShowTemplateEditor(TemplateEditorViewModel editor) => TemplateEditorRequested?.Invoke(editor);
    void IShellView.ShowSettings(SettingsViewModel dialog) => SettingsRequested?.Invoke(dialog);
    void IShellView.ShowCompare(CompareViewModel compare) => CompareRequested?.Invoke(compare);

    /// <summary>Each Board page shown, with what to call once it closes.</summary>
    public List<(Fili.Peguwire.Workspaces.BoardViewModel Board, Action Closed)> Boards { get; } = [];

    void IShellView.ShowBoard(Fili.Peguwire.Workspaces.BoardViewModel board, Action closed) => Boards.Add((board, closed));
    void IShellView.ShowAbout() => AboutRequested?.Invoke();
    void IShellView.ShowGetStarted() => GetStartedRequested?.Invoke();
    void IShellView.ShowStates() => StatesRequested?.Invoke();
    void IShellView.ShowRecentNotices() => RecentNoticesRequested?.Invoke();
    void IShellView.ShowPair(string? link) => PairRequested?.Invoke(link);
    Task IShellView.ShowLinkAsync(string computer) => Done($"link:{computer}");
    void IShellView.ConfirmAnswer(AnswerConfirmation answer) => AnswerRequested?.Invoke(answer);
    Task<bool> IShellView.ConfirmSetupAsync(SetupPreview preview) => ConfirmSetup?.Invoke(preview) ?? Task.FromResult(false);
    Task<bool> IShellView.ConfirmAsync(Question question, string action) => Confirm?.Invoke(question) ?? Task.FromResult(false);
    Task<bool> IShellView.ConfirmPasteAsync(string address, int lines, int characters) =>
        ConfirmPaste?.Invoke(address, lines, characters) ?? Task.FromResult(false);
    bool IShellView.ShowTip(string tip) => ShowTip?.Invoke(tip) ?? false;
    void IShellView.ApplySettings(AppSettings settings) => SettingsApplied?.Invoke(settings);
    void IShellView.OpenPalette() => Did.Add("palette");
    void IShellView.FocusSidebar() => Did.Add("sidebar");
    void IShellView.ToggleCompanion() => Did.Add("companion");

    Task<string?> IShellView.Prompt(string title, string text, string? hint)
    {
        Did.Add("prompt");
        Prompted.Add((title, text));
        return Task.FromResult(Answers.Count > 0 ? Answers.Dequeue() : null);
    }

    Task IShellView.AgentDetails(TerminalItemViewModel terminal) => Done("details:" + terminal.Address);
    Task IShellView.ConfirmStartFresh(TerminalItemViewModel terminal) => Done("fresh:" + terminal.Address);
    Task IShellView.ConfirmEnd(TerminalItemViewModel terminal) => Done("end:" + terminal.Address);
    Task IShellView.ConfirmRemove(TerminalItemViewModel terminal) => Done("remove:" + terminal.Address);
    Task IShellView.CopyText(string text) => Done("copy:" + text);
}
