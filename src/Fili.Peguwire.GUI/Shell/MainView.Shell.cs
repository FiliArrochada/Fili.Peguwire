using Avalonia.Input.Platform;
using Avalonia.Controls;
using Fili.Peguwire.NewTerminal;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Templates;
using Fili.Peguwire.Terminals;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>What only the view can do for its view model (<see cref="IShellView"/>), attached once it has one.</summary>
public partial class MainView : IShellView
{
    MainViewModel Vm => ViewModel ?? throw new InvalidOperationException("The view has no view model yet");

    void IShellView.ShowNewTerminal(NewTerminalViewModel dialog) => _ = Dialogs.ShowAsync(Tr.Main_NewTerminal, close =>
    {
        dialog.Closed += _ => close(null);
        return new NewTerminalView { DataContext = dialog };
    });

    // Over the new-terminal dialog: an overlay stacks it, a window opens it over the main one.
    void IShellView.ShowTemplateEditor(TemplateEditorViewModel editor) => Fire(ShowTemplateEditorAsync(editor), nameof(IShellView.ShowTemplateEditor));

    async Task ShowTemplateEditorAsync(TemplateEditorViewModel editor)
    {
        await Dialogs.ShowAsync(editor.Title, close =>
        {
            editor.Closed += _ => close(null);
            return new TemplateEditorView { DataContext = editor };
        });
        // Escape or the window's close button: cancelled (nothing once it was saved).
        editor.CancelCommand.Execute(null);
    }

    void IShellView.ShowSettings(SettingsViewModel dialog) => _ = Dialogs.ShowAsync(Tr.Main_Settings, close =>
    {
        dialog.Closed += () => close(null);
        return new SettingsView { DataContext = dialog };
    }, DialogSize.Form);

    void IShellView.ShowCompare(Sessions.CompareViewModel compare) => _ = Dialogs.ShowAsync(Tr.Compare_Title, close =>
    {
        var view = new Sessions.CompareView { DataContext = compare };
        view.Closed += () => close(null);
        view.RenameRequested += async row =>
        {
            if (await _ask.Prompt(Tr.Compare_RenameTitle, row.Name) is { } name)
                compare.Rename(row, name);
        };
        return view;
    }, DialogSize.Large);

    void IShellView.ShowBoard(Workspaces.BoardViewModel board, Action closed) => _ = ShowBoardAsync(board, closed);

    async Task ShowBoardAsync(Workspaces.BoardViewModel board, Action closed)
    {
        try
        {
            await Dialogs.ShowAsync(board.Title, close =>
            {
                var view = new Workspaces.BoardView { DataContext = board };
                view.Closed += () => close(null);
                return view;
            }, DialogSize.Large);
        }
        finally
        {
            closed();   // however it closed: no longer followed
        }
    }

    void IShellView.ShowAbout() =>
        _ = Dialogs.ShowAsync(Tr.Palette_About, close => new AboutView(Vm.Updates.Version, () => close(null)), DialogSize.Large);

    void IShellView.ShowGetStarted() => _ = Dialogs.ShowAsync(Tr.GetStarted_Title, close =>
    {
        var card = new GetStartedView { DataContext = Vm.GetStarted };
        // An overlay titles the card itself; a window's small title bar does not.
        card.Get<TextBlock>("Heading").IsVisible = !Dialogs.ShowsTitle;
        return _ask.WithOk(card, close);
    });

    void IShellView.ShowStates() =>
        _ = Dialogs.ShowAsync(Tr.GetStarted_StatesTitle, close => _ask.WithOk(new AgentStatesView { MaxWidth = 520 }, close));

    void IShellView.ShowRecentNotices() => _ = Dialogs.ShowAsync(Tr.Notice_Recent, close => RecentNotices(Vm, close));

    // A Task, never async void: a failure building the dialog stays in it rather than ending the app.
    void IShellView.ShowPair(string? link) => _ = PairAsync(Vm, link);

    async Task IShellView.ShowLinkAsync(string computer)
    {
        if (Vm.Links is { } links)
            await Dialogs.ShowAsync(Tr.Pair_Link, close => Pairing.PairingDialogs.LinkAsked(links, computer, () => close(null)));
    }

    void IShellView.ConfirmAnswer(AnswerConfirmation answer) => _ = ConfirmAnswerAsync(Vm, answer);

    Task<bool> IShellView.ConfirmSetupAsync(AgentSetup.SetupPreview preview) => _ask.ConfirmSetupAsync(preview);

    Task<bool> IShellView.ConfirmAsync(Question question, string action) => _ask.Confirm(question.Title, question.Body, action, destructive: false);

    Task<bool> IShellView.ConfirmPasteAsync(string address, int lines, int characters) => ConfirmPasteAsync(address, lines, characters);

    bool IShellView.ShowTip(string tip) => ShowTip(tip);

    void IShellView.ApplySettings(AppSettings settings)
    {
        App.ApplyTheme(settings.Theme);
        App.ApplyMotion(settings);
    }

    void IShellView.OpenPalette() => OpenPalette();

    void IShellView.FocusSidebar() => FocusSidebar();

    void IShellView.ToggleCompanion()
    {
        if (ViewModel?.Companion is { } companion)
            ToggleCompanion(companion);
    }

    Task<string?> IShellView.Prompt(string title, string text, string? hint) => _ask.Prompt(title, text, hint);

    Task IShellView.AgentDetails(TerminalItemViewModel terminal) => _ask.ShowAgentDetailsAsync(terminal);

    Task IShellView.ConfirmStartFresh(TerminalItemViewModel terminal) => ConfirmStartFreshAsync(Vm, terminal);

    Task IShellView.ConfirmEnd(TerminalItemViewModel terminal) => ConfirmEndAsync(Vm, terminal);

    Task IShellView.ConfirmRemove(TerminalItemViewModel terminal) => ConfirmRemoveAsync(Vm, terminal);

    Task IShellView.CopyText(string text) => TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(text) ?? Task.CompletedTask;
}
