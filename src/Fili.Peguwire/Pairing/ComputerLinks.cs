using System.Text.Json;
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
public sealed class ComputerLinks(IMachineLinker linker, string bridge, string? settings = null)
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
    /// Whether <paramref name="machine"/> is this app's link to <paramref name="computer"/>, whatever bridge path
    /// it was made with. hc keeps the line split into words and joined again, its quotes gone (seen live, hc
    /// 0.1.21), so the line is compared without quotes.
    /// </summary>
    public static bool IsLinkOf(MachineView machine, string computer)
    {
        var line = machine.Target.Replace("\"", "", StringComparison.Ordinal);
        return machine.Via && MachineNameFor(computer) is { } name && (machine.Name == name || IsNumbered(machine.Name, name))
            && line.EndsWith($" {computer}", StringComparison.Ordinal)
            && line.Contains($" {ComputerBridge.Verb} ", StringComparison.Ordinal);
    }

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
        if (machines.Any(m => IsLinkOf(m, computer)))
            return;
        var free = new[] { name }.Concat(Enumerable.Range(2, 8).Select(n => Numbered(name, n)))
            .FirstOrDefault(candidate => machines.All(m => m.Name != candidate));
        await linker.AddAsync(free ?? name, via, cancellationToken).ConfigureAwait(false); // none free: hc says why
    }

    /// <summary>Forgets the link, under whichever name it took; the computer's terminals keep running there.</summary>
    public async Task UnlinkAsync(string computer, CancellationToken cancellationToken = default)
    {
        if (MachineNameFor(computer) is not { } name)
            throw new LinkRefusedException(HerdrErrorKinds.InvalidParams, $"\"{computer}\" cannot be a machine's name.");
        var machines = await linker.ListAsync(cancellationToken).ConfigureAwait(false) ?? [];
        await linker.RemoveAsync(machines.FirstOrDefault(m => IsLinkOf(m, computer))?.Name ?? name, cancellationToken).ConfigureAwait(false);
    }

    static string Numbered(string name, int n) => $"{(name.Length > 30 ? name[..30].TrimEnd('-') : name)}-{n}";

    static bool IsNumbered(string machine, string name) => Enumerable.Range(2, 8).Any(n => machine == Numbered(name, n));

    /// <summary>Which of <paramref name="computers"/> this app has linked; null when the core cannot say (not connected).</summary>
    public async Task<IReadOnlySet<string>?> LinkedAsync(IEnumerable<string> computers, CancellationToken cancellationToken = default)
    {
        if (await linker.ListAsync(cancellationToken).ConfigureAwait(false) is not { } machines)
            return null;
        return computers.Where(c => machines.Any(m => IsLinkOf(m, c))).ToHashSet(StringComparer.Ordinal);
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
/// Adds and forgets machines with hc's own command (<c>hc machine add --json</c>), run by the core through
/// <c>machine.exec</c>, until the client library carries <c>machine.add</c> and <c>machine.rm</c> itself.
/// </summary>
public sealed class HcCommandLinker(Func<HerdrConnection?> core, string hc, string? session) : IMachineLinker
{
    /// <inheritdoc />
    public Task AddAsync(string name, string via, CancellationToken cancellationToken = default) =>
        RunAsync(["machine", "add", "--json", "--name", name, "--via", via], TimeSpan.FromSeconds(60), cancellationToken);

    /// <inheritdoc />
    public Task RemoveAsync(string name, CancellationToken cancellationToken = default) =>
        RunAsync(["machine", "rm", "--json", name], TimeSpan.FromSeconds(15), cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default) =>
        core() is { } connection ? (await connection.Machines.ListAsync(cancellationToken).ConfigureAwait(false)).Machines : null;

    async Task RunAsync(string[] arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var connection = core() ?? throw new HerdrConnectionException("Not connected.");
        var result = await connection.Machines.ExecAsync(new ExecOptions
        {
            Argv = new[] { hc }.Concat(arguments).ToArray(),
            Env = session is null ? null : new Dictionary<string, string> { ["HC_SESSION"] = session },
            Timeout = timeout,
        }, cancellationToken).ConfigureAwait(false);
        if (Refusal(result) is { } refused)
            throw refused;
    }

    /// <summary>hc's refusal in what it printed (<c>{"error":{"kind","message"}}</c>), or a plain one for a failure it did not explain; null when it succeeded.</summary>
    internal static LinkRefusedException? Refusal(ExecResult result)
    {
        if (result.Code == 0 && !result.TimedOut)
            return null;
        // hc 0.1.21 writes a --json refusal to stderr (seen live); stdout is read too, in case that changes.
        foreach (var stream in new[] { result.Stderr, result.Stdout })
        {
            try
            {
                using var printed = JsonDocument.Parse(stream);
                if (printed.RootElement.TryGetProperty("error", out var error))
                    return new LinkRefusedException(
                        error.TryGetProperty("kind", out var kind) ? kind.GetString() ?? HerdrErrorKinds.Internal : HerdrErrorKinds.Internal,
                        error.TryGetProperty("message", out var message) ? message.GetString() ?? "" : "");
            }
            catch (JsonException)
            {
            }
        }
        return new LinkRefusedException(HerdrErrorKinds.Internal, result.TimedOut ? "hc did not answer in time." : $"hc ended with {result.Code?.ToString() ?? "a signal"}.");
    }
}
