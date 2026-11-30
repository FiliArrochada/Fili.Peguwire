using Fili.Peguwire.Connection;
using HerdrNet;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.Terminals;

/// <summary>
/// Alerts while a phone's app is out of sight (docs/design/22 step 4): its UI thread does no work then,
/// so the sidebar's rows and the window's alert check stand still. This follows every computer's own
/// list of terminals (the mirror, updated on the connection's thread) and, while <see cref="AlertDesk.Hidden"/>,
/// shows <see cref="AlertDesk"/> its terminals at each change, and every half minute for a usage limit's
/// reset, which comes with no change. It needs the connection alive: the person keeps the app running in
/// the background for that (<c>KeepRunning</c>).
/// </summary>
public sealed class HiddenAlerts(MachineRegistry computers, AlertDesk desk, ILogger? logger = null) : IDisposable
{
    readonly ILogger _logger = logger ?? NullLogger.Instance;

    /// <summary>How often a reset time is looked at again with nothing else changing.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(30);

    /// <summary>A burst of changes (a status line reports often) is looked at once.</summary>
    static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(200);

    readonly HashSet<Machine> _followed = [];
    readonly HashSet<TerminalMirror> _watched = new(ReferenceEqualityComparer.Instance);
    Timer? _timer;
    int _pending;

    /// <summary>Follows every computer in the window, and those added later. UI thread.</summary>
    public void Start()
    {
        computers.Changed += FollowAll;
        FollowAll();
        _timer = new Timer(_ => Look(), null, Every, Every);
    }

    void FollowAll()
    {
        foreach (var machine in computers.All)
            if (_followed.Add(machine))
            {
                machine.Supervisor.StateChanged += s =>
                {
                    if (s.State == HerdrConnectionState.Connected)
                        Watch(machine);
                };
                Watch(machine);
            }
    }

    void Watch(Machine machine)
    {
        if (machine.Supervisor.Mirror is not { } mirror)
            return;
        lock (_watched)
            if (!_watched.Add(mirror))
                return;
        mirror.Changed += _ => Poke();
    }

    /// <summary>Something changed on a computer: looked at shortly, once for a burst, only while hidden.</summary>
    void Poke()
    {
        if (!desk.Hidden || Interlocked.Exchange(ref _pending, 1) == 1)
            return;
        _ = Task.Delay(Settle).ContinueWith(_ =>
        {
            Volatile.Write(ref _pending, 0);
            Look();
        }, TaskScheduler.Default);
    }

    void Look()
    {
        if (!desk.Hidden)
            return;
        try
        {
            var subjects = Subjects().ToList();
            _logger.LogDebug("Hidden look: {Terminals} terminals", subjects.Count);
            desk.FromHidden(subjects);
        }
        catch (Exception e)
        {
            // On a timer's or the connection's thread: nothing else would ever say it failed.
            _logger.LogWarning("Hidden look failed: {Kind}: {Message}", e.GetType().Name, e.Message);
        }
    }

    /// <summary>Every live terminal of every computer, as the sidebar would name it (the layout's names).</summary>
    internal IEnumerable<AlertSubject> Subjects()
    {
        Machine[] all;
        try
        {
            all = [.. computers.All];
        }
        catch (InvalidOperationException)
        {
            return []; // the list changed meanwhile: the next look sees it
        }
        return all.SelectMany(machine => Subjects(machine, machine.Supervisor.Mirror?.Terminals, machine.Store.Document.Names)).ToList();
    }

    /// <summary><paramref name="terminals"/> of <paramref name="machine"/> as the watch sees them: rows made as the list makes them.</summary>
    internal static IEnumerable<AlertSubject> Subjects(Machine? machine, IReadOnlyDictionary<string, HerdrNet.Model.Terminal>? terminals,
        IReadOnlyDictionary<string, string>? names)
    {
        foreach (var terminal in terminals?.Values ?? [])
        {
            var row = new TerminalItemViewModel(terminal) { Owner = machine };
            row.SetDisplayName(names?.GetValueOrDefault(terminal.Address));
            if (!row.IsEnded)
                yield return AlertDesk.Of(row);
        }
    }

    public void Dispose()
    {
        computers.Changed -= FollowAll;
        _timer?.Dispose();
    }
}
