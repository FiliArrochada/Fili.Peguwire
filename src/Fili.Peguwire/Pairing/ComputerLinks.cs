using HerdrNet;
using HerdrNet.Model;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// Links a joined computer to this computer's core (design 21 §9.1, *Let this computer's terminals reach
/// it*): <c>hc machine add --name &lt;its machine name&gt; --via "&lt;bridge&gt; bridge &lt;computer&gt;"</c>, so every
/// terminal here can reach its terminals as <c>&lt;computer&gt;/t3</c>; unlinking forgets it (its terminals
/// run on). A dropped link needs nothing of ours: the core dials it again by itself, and the sidebar's
/// *Reconnect* asks for that at once (<c>machine.connect</c>). Callers confirm first: a link lets every
/// terminal here drive that computer.
/// </summary>
/// <param name="marks">
/// Where the person's confirmation is kept (<see cref="Connection.ConnectionProfile.Linked"/>), which the bridge checks;
/// null where nothing keeps it (tests of the core side alone).
/// </param>
public sealed class ComputerLinks(IMachineLinker linker, string bridge, string? settings = null, Settings.SettingsStore? marks = null)
{
    /// <summary>
    /// The command hc runs to reach <paramref name="computer"/>: the bridge with its name, each quoted. It
    /// is read as program and arguments on Windows and as an sh line elsewhere, so a name either would
    /// read as more than text is refused (null), never escaped by guess. A run from another settings file
    /// (<c>--settings</c>) passes it on, or the bridge would dial with the default file's computers and keys.
    /// </summary>
    public static string? ViaFor(string bridge, string computer, string? settings = null) =>
        PlainPath(bridge) && Plain(computer) && !computer.Contains('\\') && computer.Trim().Length > 0 && (settings is null || PlainPath(settings))
            ? settings is null
                ? $"\"{bridge}\" {ComputerBridge.Verb} \"{computer}\""
                : $"\"{bridge}\" {ComputerBridge.Verb} --settings \"{settings}\" \"{computer}\""
            : null;

    /// <summary>
    /// The name the link has on this core: hc takes 1-32 of <c>a-z 0-9 - _ .</c>, starting with a letter or
    /// digit and not shaped like a terminal id (<c>t7</c>; seen live, hc 0.1.21), so <c>DESKTOP-AB12</c> is
    /// <c>desktop-ab12</c> and <c>my laptop</c> is <c>my-laptop</c>. Null when nothing of the name is left.
    /// </summary>
    public static string? MachineNameFor(string computer)
    {
        var name = new System.Text.StringBuilder();
        foreach (var c in computer.ToLowerInvariant())
        {
            var kept = c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_' or '.' ? c : '-';
            if (kept == '-' && (name.Length == 0 || name[^1] == '-'))
                continue;
            if (name.Length == 0 && kept is '_' or '.')
                continue;
            name.Append(kept);
        }
        var made = name.ToString().TrimEnd('-');
        if (made.Length > 32)
            made = made[..32].TrimEnd('-');
        if (made.Length > 1 && made[0] == 't' && made[1..].All(char.IsAsciiDigit))
            made = (made.Length > 29 ? made[..29] : made) + "-pc";
        return made.Length > 0 ? made : null;
    }

    /// <summary>
    /// Whether <paramref name="machine"/> is this app's link to <paramref name="computer"/>, through the settings
    /// file this run reads (<paramref name="settings"/>; null: the default file), whatever bridge path it was
    /// made with: the bridge moves with each update, the settings file does not, and two runs on one core from
    /// different files each keep their own link. hc keeps the line split into words and joined again, its quotes
    /// gone (seen live, hc 0.1.21), so the line is compared without quotes.
    /// </summary>
    public static bool IsLinkOf(MachineView machine, string computer, string? settings = null)
    {
        // Its words joined again with one space each, so a name's own spacing ("my  laptop", " desk") is gone
        // there too: both sides are compared so.
        var line = Words(machine.Target.Replace("\"", "", StringComparison.Ordinal));
        var through = settings is null ? "" : $" --settings {Words(settings)}";
        return machine.Via && MachineNameFor(computer) is { } name && (machine.Name == name || IsNumbered(machine.Name, name))
            && line.EndsWith($" {ComputerBridge.Verb}{through} {Words(computer)}", StringComparison.Ordinal);
    }

    static string Words(string text) => string.Join(' ', text.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Links <paramref name="computer"/>; why not when it cannot (<see cref="LinkRefusedException"/>). Already
    /// linked, nothing changes. A machine of the same name that is not this app's link (one the person added)
    /// keeps its name, and the link takes the next free one: <c>desk-2</c>, up to <c>desk-9</c>.
    /// </summary>
    public async Task LinkAsync(string computer, CancellationToken cancellationToken = default)
    {
        if (ViaFor(bridge, computer, settings) is not { } via || MachineNameFor(computer) is not { } name)
            throw new LinkRefusedException(HerdrErrorKinds.InvalidParams, $"\"{computer}\" cannot be named in a command line.");
        var machines = await linker.ListAsync(cancellationToken).ConfigureAwait(false) ?? [];
        // Confirmed before the add: hc dials through the bridge while adding, and the bridge carries only a
        // confirmed link (seen live between two computers, 2026-12-25: marked after, every link was refused).
        var before = marks?.Current.Connections.FirstOrDefault(c => c.Paired is not null && c.Name == computer)?.Linked;
        Mark(computer, true);
        // Already on the core (left by a computer of this name forgotten meanwhile, say): kept, now confirmed.
        if (!machines.Any(m => IsLinkOf(m, computer, settings)))
        {
            var free = new[] { name }.Concat(Enumerable.Range(2, 8).Select(n => Numbered(name, n)))
                .FirstOrDefault(candidate => machines.All(m => m.Name != candidate));
            try
            {
                await linker.AddAsync(free ?? name, via, cancellationToken).ConfigureAwait(false); // none free: hc says why
            }
            catch
            {
                Mark(computer, before); // not linked: the confirmation goes back to what it was
                throw;
            }
        }
    }

    /// <summary>Keeps (or clears) the person's confirmation on the joined computer called <paramref name="computer"/>.</summary>
    void Mark(string computer, bool? linked)
    {
        if (marks is null || !marks.Current.Connections.Any(c => c.Paired is not null && c.Name == computer && c.Linked != linked))
            return;
        marks.Update(s => s with
        {
            Connections = s.Connections.Select(c => c.Paired is not null && c.Name == computer ? c with { Linked = linked } : c).ToList(),
        });
    }

    bool Confirmed(string computer) =>
        marks is null || marks.Current.Connections.Any(c => c.Paired is not null && c.Name == computer && c.Linked == true);

    /// <summary>
    /// Forgets the link, under whichever name it took; the computer's terminals keep running there. Only a
    /// machine that is this app's link is forgotten: with none (already unlinked elsewhere), nothing is, as the
    /// bare name may be a machine the person added (the link then took <c>desk-2</c>).
    /// </summary>
    public async Task UnlinkAsync(string computer, CancellationToken cancellationToken = default)
    {
        if (MachineNameFor(computer) is null)
            throw new LinkRefusedException(HerdrErrorKinds.InvalidParams, $"\"{computer}\" cannot be a machine's name.");
        Mark(computer, null); // first: whatever the core says, the bridge no longer carries hc's dial there
        var machines = await linker.ListAsync(cancellationToken).ConfigureAwait(false) ?? throw new HerdrConnectionException("Not connected.");
        if (machines.FirstOrDefault(m => IsLinkOf(m, computer, settings)) is { } link)
            await linker.RemoveAsync(link.Name, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Forgets the link to a computer that is itself being forgotten or renamed, so no computer joined later
    /// under that name inherits it unconfirmed. Cleanup beside what the person did, so it never throws: false
    /// when the core could not be asked (not connected), and the link, if any, stays.
    /// </summary>
    public async Task<bool> ForgetLinkAsync(string computer)
    {
        try
        {
            await UnlinkAsync(computer).ConfigureAwait(false);
            return true;
        }
        catch (Exception e) when (e is HerdrException or LinkRefusedException or IOException or InvalidOperationException)
        {
            return false;
        }
    }

    static string Numbered(string name, int n) => $"{(name.Length > 30 ? name[..30].TrimEnd('-') : name)}-{n}";

    static bool IsNumbered(string machine, string name) => Enumerable.Range(2, 8).Any(n => machine == Numbered(name, n));

    /// <summary>Which of <paramref name="computers"/> this app has linked; null when the core cannot say (not connected).</summary>
    public async Task<IReadOnlySet<string>?> LinkedAsync(IEnumerable<string> computers, CancellationToken cancellationToken = default)
    {
        if (await linker.ListAsync(cancellationToken).ConfigureAwait(false) is not { } machines)
            return null;
        // On the core and confirmed: a link left there by a computer of that name forgotten meanwhile is offered again.
        return computers.Where(c => Confirmed(c) && machines.Any(m => IsLinkOf(m, c, settings))).ToHashSet(StringComparer.Ordinal);
    }

    // Inside double quotes, nothing either reader takes as more than text: no quote, no $ or ` (sh), no
    // line break.
    static bool Plain(string text) => text.IndexOfAny(['"', '$', '`', '\r', '\n', '\0']) < 0;

    // A Windows path keeps its single backslashes, read as themselves by both: sh only where one comes
    // before $ ` " \ or a line break, the Windows splitter only before a quote. So no doubled one, and
    // none last, before the closing quote.
    static bool PlainPath(string text) => Plain(text) && text.Length > 0 && !text.Contains(@"\\", StringComparison.Ordinal) && !text.EndsWith('\\');
}

/// <summary>Adds and forgets a machine on this computer's core; a seam for tests.</summary>
public interface IMachineLinker
{
    /// <summary>Adds machine <paramref name="name"/>, reached by running <paramref name="via"/>.</summary>
    Task AddAsync(string name, string via, CancellationToken cancellationToken = default);

    /// <summary>Forgets machine <paramref name="name"/>.</summary>
    Task RemoveAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>The machines added to this computer's core; null when not connected.</summary>
    Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default);
}

/// <summary>hc refused to add or forget the machine: its error kind (<see cref="HerdrErrorKinds"/>) and words.</summary>
public sealed class LinkRefusedException(string kind, string message) : Exception(message)
{
    /// <summary>hc's error kind, as <c>already_added</c> or <c>unreachable</c>.</summary>
    public string Kind { get; } = kind;
}

/// <summary>
/// Adds and forgets machines on this computer's core (<c>machine.add</c>, <c>machine.rm</c>). A refusal
/// comes back as the core's own error kind and words (<see cref="LinkRefusedException"/>).
/// </summary>
public sealed class CoreLinker(Func<HerdrConnection?> core) : IMachineLinker
{
    /// <inheritdoc />
    public async Task AddAsync(string name, string via, CancellationToken cancellationToken = default)
    {
        var connection = core() ?? throw new HerdrConnectionException("Not connected.");
        try
        {
            await connection.Machines.AddAsync(new MachineAddOptions { Name = name, Via = via }, cancellationToken).ConfigureAwait(false);
        }
        catch (HerdrRpcException refused)
        {
            throw Refused(refused);
        }
    }

    /// <inheritdoc />
    public async Task RemoveAsync(string name, CancellationToken cancellationToken = default)
    {
        var connection = core() ?? throw new HerdrConnectionException("Not connected.");
        try
        {
            await connection.Machines.RemoveAsync(name, cancellationToken).ConfigureAwait(false);
        }
        catch (HerdrRpcException refused)
        {
            throw Refused(refused);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default) =>
        core() is { } connection ? (await connection.Machines.ListAsync(cancellationToken).ConfigureAwait(false)).Machines : null;

    /// <summary>The core's refusal in its own kind and words, never the method name the exception adds.</summary>
    internal static LinkRefusedException Refused(HerdrRpcException refused) =>
        new(refused.Kind ?? HerdrErrorKinds.Internal, refused.RpcMessage);
}
