using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Terminals;

namespace Fili.Peguwire.Shell;

/// <summary>One palette entry.</summary>
/// <param name="Title">What it does, as the person searches for it.</param>
/// <param name="Shortcut">Its chord, if it has one.</param>
/// <param name="Run">Runs it (UI thread).</param>
/// <param name="Terminal">The terminal a <i>Go to</i> entry opens: its state is drawn as the sidebar's tag.</param>
public sealed record PaletteCommand(string Title, string? Shortcut, Func<Task> Run, TerminalItemViewModel? Terminal = null)
{
    /// <summary>True when the chord is shown.</summary>
    public bool HasShortcut => Shortcut is { Length: > 0 };

    /// <summary>The terminal's computer badge, if any: a path through a null terminal would be logged.</summary>
    public Connection.MachineBadge? Badge => Terminal?.Badge;

    /// <summary>What the query matches: the title, and a terminal's state in words ("needs" finds who needs you).</summary>
    public string SearchText => Terminal is { HasState: true } t ? $"{Title} {t.StateText}" : Title;
}

/// <summary>
/// The command palette (P6, <c>Ctrl+Shift+P</c>): every app action and every terminal, filtered as the
/// person types (each word must appear in the title, any order, any case). Ending a program is never
/// in it: that stays behind the context menu's confirmation (P13).
/// </summary>
public sealed partial class CommandPaletteViewModel : ObservableObject
{
    IReadOnlyList<PaletteCommand> _all = [];

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private string _query = "";
    [ObservableProperty] private PaletteCommand? _selected;

    /// <summary>Entries matching <see cref="Query"/>.</summary>
    public ObservableCollection<PaletteCommand> Items { get; } = [];

    /// <summary>Opens with <paramref name="commands"/>, query cleared.</summary>
    public void Open(IReadOnlyList<PaletteCommand> commands)
    {
        _all = commands;
        Query = "";
        Filter();
        IsOpen = true;
    }

    /// <summary>Closes without running anything.</summary>
    public void Close() => IsOpen = false;

    partial void OnQueryChanged(string value) => Filter();

    void Filter()
    {
        var words = Query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Items.Clear();
        foreach (var c in _all.Where(c => words.All(w => c.SearchText.Contains(w, StringComparison.OrdinalIgnoreCase))))
            Items.Add(c);
        Selected = Items.FirstOrDefault();
    }

    /// <summary>Moves the selection (arrow keys), wrapping.</summary>
    public void Move(int by)
    {
        if (Items.Count == 0)
            return;
        var i = Selected is null ? -1 : Items.IndexOf(Selected);
        Selected = Items[((i + by) % Items.Count + Items.Count) % Items.Count];
    }

    /// <summary>Closes and runs the selected entry (Enter or click).</summary>
    public async Task RunSelectedAsync()
    {
        if (Selected is not { } command)
            return;
        IsOpen = false;
        await command.Run();
    }
}
