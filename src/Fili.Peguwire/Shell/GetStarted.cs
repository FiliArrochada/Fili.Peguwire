using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Settings;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// The *Get started* card (design 19 §4 A): a few steps, each one action, each ticked by doing it, never by a
/// click on the step. Kept per device in <c>AppSettings.GetStartedDone</c> (this class's words, frozen); shown in
/// the empty pane area until every step is done or *Don't show again* is pressed, and from the palette always.
/// </summary>
public sealed partial class GetStartedViewModel : ObservableObject
{
    /// <summary>Step words kept in settings: frozen once published.</summary>
    public const string Terminal = "terminal", Reopen = "reopen", Agent = "agent", Phone = "phone";

    readonly SettingsStore _settings;

    /// <summary>How many terminals step 2 remembers: the newest kept.</summary>
    internal const int Remembered = 32;

    // Terminals first remembered this run: seeing them again proves nothing until a restart.
    readonly HashSet<string> _rememberedThisRun = new(StringComparer.Ordinal);

    /// <param name="newTerminal">Step 1's button.</param>
    /// <param name="showStates">Step 3's *Show me*, for someone without an agent (owner, 2026-12-14).</param>
    /// <param name="pair">Step 4's button; null where this device cannot let another in (a phone, a page): no step 4.</param>
    public GetStartedViewModel(SettingsStore settings, Func<Task> newTerminal, Action showStates, Action? pair)
    {
        _settings = settings;
        var steps = new List<GetStartedStep>
        {
            new(Terminal, () => Tr.GetStarted_Terminal, () => Tr.Main_NewTerminal, new AsyncRelayCommand(newTerminal)),
            new(Reopen, () => Tr.GetStarted_Reopen, null, null),
            new(Agent, () => Tr.GetStarted_Agent, () => Tr.GetStarted_ShowMe, new RelayCommand(showStates)),
        };
        if (pair is not null)
            steps.Add(new(Phone, () => Tr.GetStarted_Phone, () => Tr.Pair_LetIn, new RelayCommand(pair)));
        Steps = steps;
        Sync();
    }

    public IReadOnlyList<GetStartedStep> Steps { get; }

    /// <summary>Whether the card stands in the empty pane area: a step left, and not put away.</summary>
    [ObservableProperty] private bool _shows;

    /// <summary>
    /// What the window lists now: every terminal by its own key (address and start time, so a new terminal at an
    /// old address is another), whether it runs, and whether its program has reported a state.
    /// </summary>
    public void Seen(IEnumerable<(string Key, bool Live, bool Reported)> terminals)
    {
        var current = _settings.Current;
        var done = current.GetStartedDone ?? [];
        if (done.Contains(Terminal) && done.Contains(Reopen) && done.Contains(Agent))
            return;
        var list = terminals.ToList();
        var live = list.Where(t => t.Live).Select(t => t.Key).ToList();
        var add = new List<string>();
        var remembered = current.GetStartedTerminals ?? [];
        var fresh = new List<string>();
        if (live.Count > 0 && !done.Contains(Terminal))
            add.Add(Terminal);
        if (!done.Contains(Reopen))
        {
            // Any terminal running before this start, still running: never one chosen now and replaced too soon
            // (a computer still connecting lists its terminals after this one's).
            if (live.Any(k => remembered.Contains(k) && !_rememberedThisRun.Contains(k)))
                add.Add(Reopen);
            else
                fresh.AddRange(live.Where(k => !remembered.Contains(k)));
        }
        if (!done.Contains(Agent) && list.Any(t => t.Reported))
            add.Add(Agent);
        if (add.Count == 0 && fresh.Count == 0)
            return;
        _rememberedThisRun.UnionWith(fresh);
        _settings.Update(s => s with
        {
            GetStartedDone = (s.GetStartedDone ?? []).Union(add).ToList(),
            GetStartedTerminals = add.Contains(Reopen) ? null
                : (s.GetStartedTerminals ?? []).Concat(fresh).Distinct().TakeLast(Remembered).ToList(),
        });
        Sync();
    }

    /// <summary>A device is paired with this computer, in any way: step 4.</summary>
    public void Paired()
    {
        if (_settings.Current.GetStartedDone?.Contains(Phone) == true)
            return;
        _settings.Update(s => s with { GetStartedDone = (s.GetStartedDone ?? []).Append(Phone).ToList() });
        Sync();
    }

    /// <summary>*Don't show again*: off the empty pane area on this device; the palette still opens it.</summary>
    [RelayCommand]
    void Hide()
    {
        _settings.Update(s => s with { GetStartedHidden = true });
        Sync();
    }

    /// <summary>Opened from the palette: back in the empty pane area too, if a step is left.</summary>
    public void Bring()
    {
        if (_settings.Current.GetStartedHidden is not null)
            _settings.Update(s => s with { GetStartedHidden = null });
        Sync();
    }

    /// <summary>The steps' words again, after the language changed.</summary>
    public void RefreshLanguage()
    {
        foreach (var step in Steps)
            step.RefreshLanguage();
    }

    void Sync()
    {
        var done = _settings.Current.GetStartedDone ?? [];
        foreach (var step in Steps)
            step.Done = done.Contains(step.Word);
        Shows = _settings.Current.GetStartedHidden != true && Steps.Any(s => !s.Done);
    }
}

/// <summary>One step of <see cref="GetStartedViewModel"/>: its words, whether done, and the button that does it.</summary>
public sealed partial class GetStartedStep(string word, Func<string> text, Func<string>? action, System.Windows.Input.ICommand? command) : ObservableObject
{
    public string Word { get; } = word;
    public string Text => text();
    public string Action => action?.Invoke() ?? "";
    /// <summary>Its button, until the step is done: a done step asks nothing more.</summary>
    public bool HasAction => Command is not null && !Done;
    public System.Windows.Input.ICommand? Command { get; } = command;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Spoken), nameof(Glyph), nameof(HasAction))]
    private bool _done;

    /// <summary>A tick once done, an empty circle before; the words say the same (<see cref="Spoken"/>).</summary>
    public Material.Icons.MaterialIconKind Glyph => Done ? Material.Icons.MaterialIconKind.CheckCircle : Material.Icons.MaterialIconKind.CheckboxBlankCircleOutline;

    /// <summary>What a screen reader hears: the step, and whether it is done.</summary>
    public string Spoken => Done ? Fmt(Tr.GetStarted_StepDone, Text) : Text;

    internal void RefreshLanguage()
    {
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Action));
        OnPropertyChanged(nameof(Spoken));
    }
}
