using Fili.Peguwire.Terminals;
using Fili.Peguwire.Workspaces;
using HerdrNet;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Connection;

/// <summary>
/// One computer's core and everything that follows it: how it is reached, its connection, its
/// terminals, its layout document, the machines it joined and the actions on its terminals
/// (docs/design/16).
/// </summary>
public sealed class Machine
{
    public Machine(string key, ActiveConnection active, ConnectionSupervisor supervisor, ConnectionViewModel connection,
        TerminalListViewModel terminals, WorkspaceStore store, MachinesViewModel joined, ITerminalActions actions,
        Pasture.FlockStore? flock = null)
    {
        (Key, Active, Supervisor, Connection, Terminals, Store, Joined, Actions, Flock) = (key, active, supervisor, connection, terminals, store, joined, actions, flock);
        // Its rows and groups know whose they are: actions on a terminal go to its own core.
        terminals.Owner = this;
        Tree = new WorkspaceTreeViewModel(this);
        Badge = new MachineBadge(BadgeText(key, active.Profile?.Name), MachineBadge.AccentOf(key));
    }

    public string Key { get; }
    public ActiveConnection Active { get; }
    public ConnectionSupervisor Supervisor { get; }
    public ConnectionViewModel Connection { get; }
    public TerminalListViewModel Terminals { get; }
    public WorkspaceStore Store { get; }
    public MachinesViewModel Joined { get; }
    public ITerminalActions Actions { get; }

    /// <summary>The removals Peguwire asked of its core, to tell them from those it did not (<see cref="RemovalWatch"/>).</summary>
    public RemovalWatch Removals { get; } = new();

    /// <summary>Its core's flock (<c>peguwire.flock</c>, kept in step with its terminals); null where none is kept (tests).</summary>
    public Pasture.FlockStore? Flock { get; }

    /// <summary>Its workspaces and terminals in the sidebar (each computer keeps its own groups and their state).</summary>
    public WorkspaceTreeViewModel Tree { get; }

    /// <summary>The mark beside its terminals when the window shows more than one computer.</summary>
    public MachineBadge Badge { get; }

    /// <summary>
    /// The person's own badge for it (Settings): <paramref name="text"/> (blank: its initials) on colour
    /// <paramref name="accent"/> (null: its own by default).
    /// </summary>
    public void SetBadge(string? text, int? accent)
    {
        Badge.Text = text?.Trim() is { Length: > 0 } t ? t.ToUpperInvariant() : BadgeText(Key, Active.Profile?.Name);
        Badge.Accent = accent is >= 0 and < MachineBadge.Accents ? accent.Value : MachineBadge.AccentOf(Key);
    }

    /// <summary>The key of this computer's own core.</summary>
    public const string LocalKey = "local";

    /// <summary>The key of a saved connection's computer (never <see cref="LocalKey"/>, whatever it is called).</summary>
    public static string ProfileKey(string name) => "profile:" + name;

    /// <summary>
    /// What the person calls it: the saved connection's name, the paired computer's on a phone or a
    /// page, or "This computer".
    /// </summary>
    public string Name => Active.Profile?.Name ?? Connection.PairedName ?? Tr.Main_ThisComputer;

    /// <summary>The person disconnected it (<see cref="ConnectionProfile.Off"/>): never started, none of its terminals shown.</summary>
    public bool IsOff => Active.Profile?.Off == true;

    /// <summary>The core's id once connected (stable across devices, unlike the profile's name); null before.</summary>
    public string? CoreId => Supervisor.Current?.Hello.Core.Id;

    /// <summary>
    /// Its core id now, or as last seen (settings <c>CoreIds</c>): a pane showing one of its terminals
    /// still finds it while it is away (docs/design/16, phase D).
    /// </summary>
    public string? KnownCoreId
    {
        get => CoreId ?? _lastCoreId;
        set => _lastCoreId = value;
    }

    string? _lastCoreId;

    /// <summary>
    /// Two or three letters: "PC" for this computer, else the profile name's initials ("scratch-b" → SB),
    /// or its first letters when it is one word ("away" → AW).
    /// </summary>
    internal static string BadgeText(string key, string? name)
    {
        if (key == LocalKey || name is null)
            return "PC";
        var words = name.Split([.. name.Where(c => !char.IsLetterOrDigit(c)).Distinct()], StringSplitOptions.RemoveEmptyEntries).ToList();
        var text = words.Count > 1 ? string.Concat(words.Take(3).Select(w => w[0])) : new string([.. name.Where(char.IsLetterOrDigit).Take(2)]);
        return text.Length > 0 ? text.ToUpperInvariant() : "?";
    }
}

/// <summary>A computer's mark: its short name on its colour. Shown only while there is more than one computer.</summary>
public sealed partial class MachineBadge(string text, int accent) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    /// <summary>How many colours a badge may take.</summary>
    public const int Accents = 6;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private string _text = text;

    /// <summary>The colour, 0–5, as workspace tiles have (<c>ShellConverters.AccentBrush</c>).</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private int _accent = accent;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private bool _isVisible;

    /// <summary>A stable colour per computer (FNV-1a of the key, as workspace tiles).</summary>
    internal static int AccentOf(string key)
    {
        var h = 2166136261u;
        foreach (var ch in key)
            h = (h ^ ch) * 16777619u;
        return (int)(h % Accents);
    }
}

/// <summary>
/// The computers one window shows (docs/design/16): the primary (this computer's core, or the one a
/// one-computer run asked for) and, on a desktop showing every computer, one per saved connection.
/// Changes and <see cref="Changed"/> happen on the UI thread.
/// </summary>
public sealed class MachineRegistry : IDisposable
{
    readonly List<Machine> _all;
    readonly Func<IReadOnlyList<ConnectionProfile>>? _profiles;
    readonly Func<ConnectionProfile, Machine>? _create;
    readonly Action<ConnectionProfile, bool>? _turn;

    /// <summary>A fixed set: a one-computer run, a phone, the browser, tests.</summary>
    public MachineRegistry(params IReadOnlyList<Machine> machines)
    {
        if (machines.Count == 0)
            throw new ArgumentException("A window shows at least one computer.", nameof(machines));
        _all = [.. machines];
        ShowBadges();
    }

    /// <summary>
    /// Every computer: <paramref name="primary"/>, then one per saved connection from
    /// <paramref name="profiles"/>, made by <paramref name="create"/> on <see cref="Reconcile"/>. <paramref name="turn"/>
    /// keeps a saved connection disconnected by the person, or connected again (<see cref="Turn"/>); without it none is.
    /// </summary>
    public MachineRegistry(Machine primary, Func<IReadOnlyList<ConnectionProfile>> profiles, Func<ConnectionProfile, Machine> create,
        Action<ConnectionProfile, bool>? turn = null)
        : this(primary)
    {
        _profiles = profiles;
        _create = create;
        _turn = turn;
    }

    /// <summary>Whether the person can disconnect <paramref name="machine"/> here: a saved connection's, never the primary.</summary>
    public bool CanTurnOff(Machine machine) => _turn is not null && machine != Primary && machine.Active.Profile is not null && !machine.IsOff;

    /// <summary>
    /// Disconnects <paramref name="machine"/> as the person asked (<paramref name="off"/>: CLOSE only, its core and
    /// programs keep running), or connects it again; kept with its connection, so a restart keeps it so (D124).
    /// UI thread.
    /// </summary>
    public void Turn(Machine machine, bool off)
    {
        if (_turn is null || machine.Active.Profile is not { } profile || machine == Primary || machine.IsOff == off)
            return;
        _turn(profile, off);
        Reconcile();
    }

    /// <summary>
    /// Whether <paramref name="address"/>, a terminal of <paramref name="owner"/>'s core reached through one of its
    /// machines (<c>hc machine add</c>, <c>machine/tN</c>), is that of another computer of this window: listed
    /// there while it is connected, and nowhere while the person has it disconnected (D124).
    /// </summary>
    public bool ListedElsewhere(Machine owner, string address) =>
        Reached(owner, address) is { } other && (other.Connection.IsConnected || other.IsOff);

    /// <summary>
    /// The other computer of this window that <paramref name="address"/> of <paramref name="owner"/>'s core reaches
    /// through one of its machines (<c>machine/tN</c>); null for one of its own, or a machine no computer here is.
    /// A connected one first, as <see cref="FindByCore"/>.
    /// </summary>
    public Machine? Reached(Machine owner, string address)
    {
        var slash = address.IndexOf('/');
        if (slash <= 0)
            return null;
        var name = address[..slash];
        if (owner.Joined.Items.FirstOrDefault(m => m.Name == name)?.CoreId is not { Length: > 0 } core)
            return null;
        var others = _all.Where(m => m != owner && m.KnownCoreId == core).ToList();
        return others.FirstOrDefault(m => m.Connection.IsConnected) ?? others.FirstOrDefault();
    }

    /// <summary>Every computer, the primary first, then saved connections in the person's order.</summary>
    public IReadOnlyList<Machine> All => _all;

    /// <summary>
    /// The computer this window started with (its title, the banner that can install or choose hc):
    /// this computer's core, or the profile a one-computer run asked for.
    /// </summary>
    public Machine Primary => _all[0];

    /// <summary>
    /// This computer's own core; null in a run that shows only a saved connection (<c>--profile</c>), whose
    /// <see cref="Primary"/> is another computer.
    /// </summary>
    public Machine? Local => Find(Machine.LocalKey);

    /// <summary>True when this window shows every saved computer (a desktop not asked for one computer).</summary>
    public bool ShowsComputers => _create is not null;

    /// <summary>Computers came or went (on the UI thread).</summary>
    public event Action? Changed;

    /// <summary>
    /// The computer whose core has id <paramref name="coreId"/>: a connected one first, else one last
    /// seen with it (away now).
    /// </summary>
    public Machine? FindByCore(string? coreId) =>
        coreId is null ? null : _all.FirstOrDefault(m => m.CoreId == coreId) ?? _all.FirstOrDefault(m => m.KnownCoreId == coreId);

    /// <summary>The computer called <paramref name="key"/>.</summary>
    public Machine? Find(string key) => _all.FirstOrDefault(m => m.Key == key);

    /// <summary>
    /// The computer listed earlier that reaches the same core as <paramref name="machine"/> (two saved
    /// connections to one place, or one to this computer's own core); null when it is the only one.
    /// </summary>
    public Machine? DuplicateOf(Machine machine) =>
        machine.CoreId is { } id ? _all.TakeWhile(m => m != machine).FirstOrDefault(m => m.CoreId == id) : null;

    /// <summary>
    /// Makes the computers match the saved connections (UI thread): a new one is made and starts
    /// connecting; a removed or changed one leaves (CLOSE on its streams; its core and programs keep
    /// running). The primary never goes.
    /// </summary>
    public void Reconcile()
    {
        if (_profiles is null || _create is null)
            return;
        // A usable command, or a computer joined by a code (docs/design/17), which has none.
        var wanted = _profiles().Where(p => p.Arguments is not null || p.Paired is not null).GroupBy(p => p.Name).Select(g => g.First()).ToList();
        var changed = false;
        foreach (var machine in _all.Skip(1).ToList())
        {
            // Disconnected by the person, or connected again: made anew, as a changed connection is.
            if (wanted.Any(p => Machine.ProfileKey(p.Name) == machine.Key && p.SameReach(machine.Active.Profile) && (p.Off == true) == machine.IsOff))
                continue;
            _all.Remove(machine);
            _ = machine.Supervisor.DisposeAsync().AsTask();
            changed = true;
        }

        foreach (var profile in wanted)
        {
            if (Find(Machine.ProfileKey(profile.Name)) is not null)
                continue;
            var machine = _create(profile);
            _all.Add(machine);
            // One the person disconnected waits, never dialled, until they connect it (D124).
            if (machine.IsOff)
                machine.Connection.ConnectRequested += () => Turn(machine, off: false);
            else
                machine.Supervisor.Start();
            changed = true;
        }

        // The person's order, the primary first.
        var order = wanted.Select((p, i) => (Machine.ProfileKey(p.Name), i)).ToDictionary(x => x.Item1, x => x.i);
        var rest = _all.Skip(1).OrderBy(m => order.GetValueOrDefault(m.Key, int.MaxValue)).ToList();
        _all.RemoveRange(1, _all.Count - 1);
        _all.AddRange(rest);
        if (changed)
        {
            ShowBadges();
            Changed?.Invoke();
        }
    }

    /// <summary>Badges mark terminals only while there is more than one computer to tell apart.</summary>
    void ShowBadges()
    {
        foreach (var m in _all)
            m.Badge.IsVisible = _all.Count > 1;
    }

    /// <summary>Leaves every other computer (CLOSE only); the primary is the host's to stop.</summary>
    public void Dispose()
    {
        var leaving = _all.Skip(1).Select(m => m.Supervisor.DisposeAsync().AsTask()).ToArray();
        _all.RemoveRange(1, _all.Count - 1);
        Task.WaitAll(leaving, TimeSpan.FromSeconds(5));
    }
}
