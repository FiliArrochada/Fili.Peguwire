using CommunityToolkit.Mvvm.ComponentModel;
using HerdrNet.Model;

namespace Fili.Peguwire.Terminals;

/// <summary>One row of the terminal list.</summary>
public sealed partial class TerminalItemViewModel : ObservableObject
{
    public TerminalItemViewModel(Terminal terminal)
    {
        Address = terminal.Address;
        Terminal = terminal;
        Update(terminal);
    }

    /// <summary><c>t7</c>, or <c>machine/t7</c>.</summary>
    public string Address { get; }

    /// <summary>The facts this row shows.</summary>
    public Terminal Terminal { get; private set; }

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _detail = "";
    [ObservableProperty] private TerminalDisplayState _state;
    [ObservableProperty] private string _stateText = "";
    [ObservableProperty] private bool _hasState;
    [ObservableProperty] private bool _isUnread;
    [ObservableProperty] private bool _isPinned;
    [ObservableProperty] private bool _isEnded;
    [ObservableProperty] private bool _isKept;

    /// <summary>
    /// What a screen reader says for the row: everything the row shows in colour or position too
    /// (state, unread, pinned), in words.
    /// </summary>
    [ObservableProperty] private string _accessibleName = "";

    /// <summary>The name given in Peguwire (layout document <c>names</c>); null when none.</summary>
    public string? DisplayName { get; private set; }

    /// <summary>The order the list sorts by: pinned, then live, then by number.</summary>
    internal (int, int, long, string) SortKey => (IsPinned ? 0 : 1, IsEnded ? 1 : 0, TerminalDisplayRules.Number(Address), Address);

    /// <summary>Shows <paramref name="name"/> instead of the core's name (null or empty: the core's again).</summary>
    public void SetDisplayName(string? name)
    {
        name = name is { Length: > 0 } ? name : null;
        if (name == DisplayName)
            return;
        DisplayName = name;
        Update(Terminal);
    }

    /// <summary>Refreshes the row from <paramref name="terminal"/>.</summary>
    public void Update(Terminal terminal)
    {
        Terminal = terminal;
        var program = terminal.Foreground?.Name is { Length: > 0 } fg ? fg : ProgramName(terminal.Argv);
        Title = DisplayName ?? (terminal.Name is { Length: > 0 } name ? name
            : terminal.Title is { Length: > 0 } title ? title
            : program);
        IsKept = terminal.Keep;
        Detail = $"{terminal.Address} · {program}{(IsKept ? " · kept" : "")}";
        State = TerminalDisplayRules.State(terminal);
        StateText = State switch
        {
            TerminalDisplayState.NeedsYou => terminal.Status?.Kind is { Length: > 0 } kind ? $"needs you · {kind}" : "needs you",
            TerminalDisplayState.Working => "working",
            TerminalDisplayState.Done => "done",
            TerminalDisplayState.Idle => "idle",
            // Killed or lost says so: an exit code after a kill is the kill's, not the program's.
            TerminalDisplayState.Ended => terminal.Reason is "killed" or "lost" ? terminal.Reason
                : terminal.ExitCode is { } code ? $"exited {code}" : terminal.Reason ?? "ended",
            _ => "",
        };
        HasState = StateText.Length > 0;
        IsUnread = TerminalDisplayRules.IsUnread(terminal);
        IsPinned = TerminalDisplayRules.IsPinned(terminal);
        IsEnded = State == TerminalDisplayState.Ended;
        AccessibleName = string.Join(", ", new[]
        {
            Title, Detail.Replace(" · ", ", "), StateText, IsUnread ? "unread" : "", IsPinned ? "pinned" : "",
        }.Where(s => s.Length > 0));
    }

    static string ProgramName(IReadOnlyList<string> argv)
    {
        if (argv.Count == 0)
            return "shell";
        var first = argv[0];
        var name = Path.GetFileNameWithoutExtension(first.Replace('\\', '/').Split('/')[^1]);
        return name.Length > 0 ? name : first;
    }
}
