using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Fili.Peguwire.Connection;
using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Shell;

/// <summary>
/// Agents asking the person to look (<c>peguwire flag</c>, design 21 §5), from each computer's core document
/// <c>peguwire.asks</c>: one per terminal, oldest first, shown with the terminal's name and only on a terminal
/// this window lists (one not listed waits until it is). Shown and cleared here. UI thread.
/// </summary>
/// <param name="open">Shows a terminal, as opening it from the sidebar does.</param>
/// <param name="showError">Says that an ask could not be cleared.</param>
/// <param name="reach">Whether this window can link a computer for an ask on that computer's core; none: it never can.</param>
/// <param name="review">Opens the link option for a computer, behind its confirmation; done once closed.</param>
/// <param name="copy">Puts a handed command on the clipboard; none: no copy button.</param>
/// <param name="now">The time an answer is sent at, Unix milliseconds; none: the system's.</param>
public sealed partial class AskList(Func<TerminalItemViewModel, Task> open, Action<string> showError,
    Func<Machine, string, LinkReach>? reach = null, Func<string, Task>? review = null, Func<string, Task>? copy = null, Func<long>? now = null) : ObservableObject
{
    readonly Dictionary<Machine, AsksStore> _stores = [];
    readonly Dictionary<Machine, MailStore> _mail = [];

    /// <summary>The asks shown, oldest first.</summary>
    public ObservableCollection<AskNotice> Items { get; } = [];

    /// <summary>At least one ask is shown.</summary>
    [ObservableProperty] private bool _hasAsks;

    /// <summary>
    /// Shows <paramref name="machine"/>'s asks from <paramref name="store"/>, again as they or its terminals change. With
    /// <paramref name="mail"/>, its questions can be answered (design 39 §3); without, they are shown as asks to look.
    /// </summary>
    public void Follow(Machine machine, AsksStore store, MailStore? mail = null)
    {
        _stores[machine] = store;
        if (mail is not null)
            _mail[machine] = mail;
        store.Changed += Refresh;
        machine.Terminals.Synced += Refresh;
    }

    /// <summary>Drops the asks of computers no longer in <paramref name="computers"/>.</summary>
    public void Keep(IReadOnlyCollection<Machine> computers)
    {
        foreach (var gone in _stores.Keys.Where(m => !computers.Contains(m)).ToList())
        {
            _stores.Remove(gone);
            _mail.Remove(gone);
        }
        Refresh();
    }

    /// <summary>Shows the asks as the stores and the terminals lists have them now; nothing changes when they are the same.</summary>
    public void Refresh()
    {
        var now = new List<(string Key, Machine Machine, TerminalItemViewModel Item, Ask Ask)>();
        foreach (var (machine, store) in _stores)
            foreach (var (address, ask) in store.Document.Asks)
                if (machine.Terminals.Find(address) is { } item)
                    now.Add(($"{machine.Key}|{address}|{ask.At}|{ask.Computer}", machine, item, ask));
        now.Sort((a, b) => a.Ask.At.CompareTo(b.Ask.At));
        if (now.Select(n => n.Key).SequenceEqual(Items.Select(a => a.Key))
            && now.Select(n => n.Item.Title).SequenceEqual(Items.Select(a => a.Terminal)))
            return;
        Items.Clear();
        foreach (var (key, machine, item, ask) in now)
        {
            var (address, at, computer) = (item.Address, ask.At, ask.Computer);
            var mail = _mail.GetValueOrDefault(machine);
            var question = ask.Wants == "question" && mail is not null ? ask.Question!.Trim() : null;
            Items.Add(new AskNotice(key, item.Title, ask,
                async () =>
                {
                    if (machine.Terminals.Find(address) is { } shown)
                        await open(shown);
                    // A question stays until answered or dismissed: looking at its terminal answers nothing.
                    if (question is null)
                        await ClearAsync(machine, address, at);
                },
                () => ClearAsync(machine, address, at),
                computer is not null && reach is not null ? reach(machine, computer) : LinkReach.Elsewhere,
                computer is not null && review is not null
                    ? async () =>
                    {
                        await review(computer);
                        await ClearAsync(machine, address, at);
                    }
                    : null,
                copy,
                question is not null ? text => AnswerAsync(machine, mail!, address, at, question, text) : null));
        }
        HasAsks = Items.Count > 0;
    }

    /// <summary>
    /// The person's answer (D117): one message to the asking terminal, then the ask cleared for every viewer. When the
    /// message is not stored, says so and keeps the question, so nothing is cleared unanswered.
    /// </summary>
    async Task AnswerAsync(Machine machine, MailStore mail, string address, long at, string question, string text)
    {
        if (!await mail.AnswerAsync(address, question, text, now?.Invoke() ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))
        {
            showError(Tr.Ask_AnswerNotSent);
            return;
        }
        await ClearAsync(machine, address, at);
    }

    async Task ClearAsync(Machine machine, string address, long at)
    {
        if (_stores.GetValueOrDefault(machine) is { } store && !await store.ClearAsync(address, at))
            showError(Tr.Core_NotConnected);
        Refresh();
    }
}
