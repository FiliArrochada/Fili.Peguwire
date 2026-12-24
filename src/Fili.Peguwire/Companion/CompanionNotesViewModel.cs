using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Companion.Store;

namespace Fili.Peguwire.Companion;

/// <summary>
/// The companion's notes (FR-21, FR-31): written only by the person, searched, edited and deleted; a line copied
/// from a conversation is shown in the draft to edit first and keeps its mark. A store that cannot be used is said
/// through <paramref name="message"/>, the panel's one line for it.
/// </summary>
public sealed partial class CompanionNotesViewModel : ObservableObject
{
    readonly CompanionStore _store;
    readonly Action<string> _message;

    public CompanionNotesViewModel(CompanionStore store, Action<string> message)
    {
        (_store, _message) = (store, message);
        Load();
    }

    /// <summary>The notes shown: those matching <see cref="Search"/>, else all, newest first.</summary>
    public ObservableCollection<NoteRow> Rows { get; } = [];

    [ObservableProperty] private string _draft = "";
    [ObservableProperty] private bool _draftFromConversation;
    [ObservableProperty] private NoteRow? _editing;
    [ObservableProperty] private string _search = "";

    /// <summary>Reads the notes again, as <see cref="Search"/> asks.</summary>
    public void Load()
    {
        Rows.Clear();
        try
        {
            var notes = Search.Trim().Length > 0 ? _store.FindNotes(Search) : _store.Notes().OrderByDescending(n => n.Made).ToList();
            foreach (var note in notes)
                Rows.Add(new NoteRow(note));
        }
        catch (IOException e)
        {
            _message(CompanionViewModel.StoreMessage(e));
        }
    }

    partial void OnSearchChanged(string value) => Load();

    /// <summary>Adds the draft, or saves the note being edited; the person's own words only.</summary>
    [RelayCommand]
    public void Save()
    {
        try
        {
            if (Editing is { } editing)
                _store.EditNote(editing.Note.Id, Draft);
            else
                _store.AddNote(Draft, DraftFromConversation ? NoteSource.Conversation : NoteSource.Person);
        }
        catch (IOException e)
        {
            _message(CompanionViewModel.StoreMessage(e));
            return;
        }
        (Draft, DraftFromConversation, Editing) = ("", false, null);
        Load();
    }

    [RelayCommand]
    public void Edit(NoteRow row) => (Editing, Draft, DraftFromConversation) = (row, row.Text, row.FromConversation);

    [RelayCommand]
    public void Delete(NoteRow row)
    {
        try
        {
            _store.DeleteNote(row.Note.Id);
        }
        catch (IOException e)
        {
            _message(CompanionViewModel.StoreMessage(e));
        }
        if (Editing == row)
            (Editing, Draft) = (null, "");
        Load();
    }

    /// <summary>A line copied to a note: shown in the draft to edit first, and kept marked as from a conversation (FR-31).</summary>
    [RelayCommand]
    public void CopyFrom(CompanionLine line) => (Editing, Draft, DraftFromConversation) = (null, line.Text, true);
}
