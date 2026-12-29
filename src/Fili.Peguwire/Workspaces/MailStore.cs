using Fili.Peguwire.Common;
using HerdrNet;
using HerdrNet.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// One core's mail between agents (core document <c>peguwire.mail</c>, design 35 §4 item 3), which
/// <c>peguwire mail</c> writes and <c>peguwire inbox</c> takes out: read when the core connects and whenever it
/// changes, only to count what waits for each terminal. The app never shows or logs a message's words (D84), and
/// writes only one message: the person's answer to a question (<see cref="AnswerAsync"/>, D117).
/// </summary>
public sealed class MailStore
{
    readonly IWorkspaceDocuments _documents;
    readonly IUiDispatcher _ui;
    readonly ILogger _logger;
    readonly SemaphoreSlim _gate = new(1, 1);
    sealed record Snapshot(MailDocument Document, ulong Version);

    Snapshot _snapshot = new(MailDocument.Empty, 0);
    TerminalMirror? _mirror;

    /// <summary>The store over <paramref name="supervisor"/>'s core, following its connection.</summary>
    public MailStore(ConnectionSupervisor supervisor, IUiDispatcher ui, ILogger? logger = null)
        : this(new CoreWorkspaceDocuments(supervisor, MailDocument.Name), ui, logger)
    {
        supervisor.StateChanged += s =>
        {
            if (s.State == HerdrConnectionState.Connected)
                Follow(supervisor.Mirror);
            else if (s.State != HerdrConnectionState.Connecting)
                Set(MailDocument.Empty, 0); // gone with its core until read again
        };
        if (supervisor.Mirror is { } mirror)
            Follow(mirror);
    }

    internal MailStore(IWorkspaceDocuments documents, IUiDispatcher ui, ILogger? logger = null)
    {
        _documents = documents;
        _ui = ui;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>The mail as last read.</summary>
    public MailDocument Document => Volatile.Read(ref _snapshot).Document;

    /// <summary>Raised on the UI thread after <see cref="Document"/> changed.</summary>
    public event Action? Changed;

    void Follow(TerminalMirror? mirror)
    {
        if (_mirror is not null)
            _mirror.Changed -= OnMirrorChanged;
        _mirror = mirror;
        if (mirror is null)
            return;
        mirror.Changed += OnMirrorChanged;
        _ = RefreshAsync();
    }

    void OnMirrorChanged(MirrorChange change)
    {
        if (change.Kind == MirrorChangeKind.DocumentChanged
            && change.Event?.AsDoc() is { Name: MailDocument.Name } doc && doc.Version > Volatile.Read(ref _snapshot).Version)
            _ = RefreshAsync();
    }

    /// <summary>Reads the mail again.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (value, version) = await _documents.GetAsync(cancellationToken).ConfigureAwait(false);
            Set(MailDocument.Parse(value), version);
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogDebug("Mail not read: {Message}", e.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// The one message the app writes (design 39 §3, D117): the person's answer to the question <paramref name="to"/>
    /// asked, from <see cref="MailDocument.Person"/>, kind <see cref="MailDocument.Answer"/>, naming the question in
    /// <c>re</c>. A record of their choice, never approval: <c>inbox</c> calls it an answer only for that terminal's own
    /// question (C19). False when not stored: not connected, written by a newer build, or still changing after its
    /// retries. Its words are never logged.
    /// </summary>
    public async Task<bool> AnswerAsync(string to, string question, string text, long now, CancellationToken cancellationToken = default)
    {
        var answer = new MailMessage
        {
            Id = WorkspaceDocument.NewId("m-"), To = to, From = MailDocument.Person, At = now, Kind = MailDocument.Answer, Text = text.Trim(), Re = question,
        };
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; attempt <= CoreDocument.ConflictRetries; attempt++)
            {
                var (value, version) = await _documents.GetAsync(cancellationToken).ConfigureAwait(false);
                var mail = MailDocument.Parse(value);
                if (!mail.Writable)
                    return false;
                var next = mail.With(answer, now);
                if (await _documents.TrySetAsync(next.ToJson(), version, cancellationToken).ConfigureAwait(false) is { } stored)
                {
                    Set(next, stored);
                    return true;
                }
            }
            _logger.LogWarning("An answer was not sent: the mail kept changing ({Retries} conflicts)", CoreDocument.ConflictRetries + 1);
            return false;
        }
        catch (Exception e) when (e is HerdrException or InvalidOperationException)
        {
            _logger.LogInformation("An answer was not sent: {Message}", e.Message);
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    void Set(MailDocument document, ulong version)
    {
        var before = Volatile.Read(ref _snapshot);
        Volatile.Write(ref _snapshot, new Snapshot(document, version));
        if (before.Version != version)
            _ui.Post(() => Changed?.Invoke());
    }

    /// <summary>
    /// How many unexpired messages wait for each live terminal: those left for its address, and those left for
    /// the role it holds (<see cref="TerminalRoles.Holder{T}"/>, as <c>inbox</c> resolves it). A role nobody holds
    /// counts on no row; it waits for the terminal the person gives it.
    /// </summary>
    public static IReadOnlyDictionary<string, int> Waiting(MailDocument mail, IReadOnlyCollection<Terminal> terminals, long now)
    {
        var counts = new Dictionary<string, int>();
        foreach (var message in mail.For(_ => true, now))
        {
            var to = terminals.Any(t => t.Address == message.To) ? message.To
                : TerminalRoles.Holder(terminals, message.To, t => t.Labels, t => t.IsLive, t => t.Address)?.Address;
            if (to is not null)
                counts[to] = counts.GetValueOrDefault(to) + 1;
        }
        return counts;
    }
}
