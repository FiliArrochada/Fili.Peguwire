using Fili.Peguwire.Agents;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.Command.Layout;

/// <summary>
/// <c>again</c> (design 36, D88–D93): ended terminals started again in their own place, as the app's
/// <i>Start again</i> does, on an agent's call. Only what Peguwire recorded is started, never a command the
/// caller gives (D90); an agent only when the session that ended can be resumed; always as the terminal's
/// own program, never typed (D93); on this core only. Once the new terminal runs, the ended record it
/// replaced is removed (D88, ADR-0009's second amendment): rm only, and a start that fails leaves it.
/// </summary>
internal sealed partial class LayoutVerbs
{
    /// <summary>Why a core says a terminal ended when a restart ended it (Herdr Core's <c>reason</c>).</summary>
    internal static readonly string[] RestartReasons = ["stopped_by_restart", "host_shutdown"];

    /// <summary>How many of the three ways to choose terminals were given: names, <c>--workspace</c>, <c>--restarted</c>.</summary>
    static int Choice(Parsed o) =>
        (o.Positional.Count > 0 ? 1 : 0) + (o.Values.ContainsKey("--workspace") ? 1 : 0) + (o.Flags.Contains("--restarted") ? 1 : 0);

    async Task<int> AgainAsync(IReadOnlyList<string> specs, string? workspace, bool restarted, CancellationToken cancel)
    {
        var (terminals, document) = await ReadAsync(cancel).ConfigureAwait(false);
        List<Terminal> chosen = [];
        if (specs.Count > 0)
        {
            foreach (var spec in specs)
            {
                if (Terminal(terminals, document, spec) is not { } t)
                    return NotDone;
                if (!chosen.Contains(t))
                    chosen.Add(t);
            }
        }
        else if (workspace is not null)
        {
            if (Workspace(document, workspace) is not { } ws)
                return NotDone;
            chosen = terminals.Where(t => !t.IsLive && t.Labels.GetValueOrDefault(WorkspaceDocument.WorkspaceLabel) == ws.Id).ToList();
        }
        else
            chosen = terminals.Where(t => !t.IsLive && RestartReasons.Contains(t.Reason)).ToList();

        if (chosen.Count == 0)
        {
            output.WriteLine(restarted ? "No terminal here ended in a restart." : "No ended terminal there.");
            return Done;
        }

        var refused = 0;
        foreach (var ended in chosen)
            if (!await AgainOneAsync(ended, terminals, document, cancel).ConfigureAwait(false))
                refused++;
        return refused == 0 ? Done : NotDone;
    }

    /// <summary>One terminal, by the app's rules; says what happened, on stdout when started, on stderr when not.</summary>
    async Task<bool> AgainOneAsync(Terminal ended, IReadOnlyList<Terminal> terminals, WorkspaceDocument document, CancellationToken cancel)
    {
        var name = DisplayName(ended, document) ?? ended.Address;
        if (ended.IsLive)
            return Refuse(ended, $"{name} is still running; only an ended terminal starts again.");
        if (ended.Address.Contains('/'))
            return Refuse(ended, $"{name} is another computer's terminal; start it again from that computer's own terminals.");
        var program = document.Programs?.GetValueOrDefault(ended.Address);
        if (AgentSessions.ResumesNothing(program?.Argv, ended.Reported))
            return Refuse(ended, $"no session of {name}'s agent was recorded that it can resume; started again it would begin a new one. Start it in Peguwire (New terminal) instead.");

        var argv = program is { Argv.Count: > 0 } ? program.Argv : ended.Argv;
        if (argv.Count > 0)
        {
            if ((findProgram ?? ProgramPath.Find)(argv[0]) is not { } found)
                return Refuse(ended, $"{AgentSessions.ProgramName(argv[0])}, which {name} ran, is not found from here; start it in Peguwire instead.");
            argv = new[] { found }.Concat(argv.Skip(1)).ToList();
        }

        // As the app's AgainOptions: labels but the read mark and the last report; a name a live terminal took is left off.
        var labels = ended.Labels.Where(l => l.Key != SeenLabel && l.Key != AgentRecord.Label).ToDictionary();
        var nameTaken = ended.Name is { Length: > 0 } own && terminals.Any(t => t.IsLive && t.Name == own);
        // A role is unique among live terminals (D86): one given to another terminal meanwhile stays there.
        if (TerminalRoles.Of(ended.Labels) is { } role && terminals.Any(t => t.IsLive && TerminalRoles.Of(t.Labels) == role))
            labels.Remove(TerminalRoles.Label);
        var options = new TerminalRunOptions
        {
            Argv = argv.Count > 0 ? argv : null,
            Name = !nameTaken && ended.Name is { Length: > 0 } keep ? keep : null,
            Cwd = program?.Cwd is { Length: > 0 } where ? where : ended.Cwd is { Length: > 0 } cwd ? cwd : null,
            Labels = labels.Count > 0 ? labels : null,
            Keep = ended.Keep ? true : null,
            // Never the caller's child: a lead brought back must not end when the agent that asked quits.
            NoParent = true,
        };
        var (started, why) = await core.RunAsync(options, cancel).ConfigureAwait(false);
        if (started is null)
            return Refuse(ended, $"{name} did not start: {why ?? "the core gave no reason"}. It is left as it was.");

        // Its place in every layout that showed it, then the ended record goes (D88) and its notes with it.
        if (!await UpdateLayoutAsync(d => d.Replacing(ended.Address, started), cancel).ConfigureAwait(false))
            error.WriteLine($"peguwire: {started} started, but its place could not be written; peguwire place {started}.");
        if (await core.RemoveAsync(ended.Address, cancel).ConfigureAwait(false) is { } kept)
        {
            output.WriteLine($"{name} ({ended.Address}) started again as {started}; the ended record was not removed ({kept}).");
            return true;
        }
        await UpdateLayoutAsync(d => d.ForgetTerminal(ended.Address), cancel).ConfigureAwait(false);
        output.WriteLine($"{name} ({ended.Address}) started again as {started}; the ended record {ended.Address} was removed.");
        return true;
    }

    bool Refuse(Terminal ended, string why)
    {
        error.WriteLine($"peguwire: {ended.Address}: {why}");
        return false;
    }
}
