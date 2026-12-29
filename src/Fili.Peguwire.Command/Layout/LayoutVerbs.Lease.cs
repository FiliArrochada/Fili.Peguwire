using System.Globalization;
using System.Text;
using System.Text.Json;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Command.Layout;

internal sealed partial class LayoutVerbs
{
    // ── lease (design 39 §2, D116, C18): one-at-a-time things shared by agents, first come first served ─────────────

    /// <summary>How often a wait looks at free memory again while it is short: memory raises no event.</summary>
    internal static readonly TimeSpan MemoryRecheck = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How often a wait looks again while someone waits ahead of it: the wait hears its own terminal and the leases, not
    /// every terminal, so a waiter ahead that ended is noticed by this look, or by the next change, whichever is first.
    /// </summary>
    internal static readonly TimeSpan AheadRecheck = TimeSpan.FromMinutes(1);

    /// <summary><see cref="MemoryRecheck"/> for this run; tests make it short.</summary>
    internal TimeSpan MemoryRecheckEvery { get; init; } = MemoryRecheck;

    /// <summary><see cref="AheadRecheck"/> for this run; tests make it short.</summary>
    internal TimeSpan AheadRecheckEvery { get; init; } = AheadRecheck;

    /// <summary>
    /// <c>lease take|give|ls</c>. A lease belongs to the calling terminal and records agreement only: it enforces nothing
    /// and never ends or pauses a program. <c>take</c> without <c>--wait</c> refuses and says why; with it, it joins the
    /// queue and waits its turn.
    /// </summary>
    async Task<int> LeaseAsync(string[] args, CancellationToken cancel)
    {
        switch (args)
        {
            case [] or ["ls"]:
                return await ShowLeasesAsync(cancel).ConfigureAwait(false);
            case ["take", var name, .. var rest] when Options(rest, ["--ttl", "--min-free", "--timeout"], ["--wait"]) is { Positional.Count: 0 } o
                && o.Values.GetValueOrDefault("--ttl") is { } ttlText:
                if (!LeasesDocument.IsName(name))
                {
                    error.WriteLine($"peguwire: a lease's name is 1 to {LeasesDocument.MaxName} letters, digits, '.', '-' or '_'.");
                    return Usage;
                }
                if (ParseWait(ttlText) is not { } ttl || ttl < LeasesDocument.ShortestTtl)
                {
                    error.WriteLine($"peguwire: --ttl is a duration such as 30m or 2h, from {LeasesDocument.ShortestTtl.TotalMinutes:0} minute to {LeasesDocument.LongestTtl.TotalHours:0} hours.");
                    return Usage;
                }
                var minFree = 0.0;
                if (o.Values.GetValueOrDefault("--min-free") is { } freeText
                    && (!double.TryParse(freeText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out minFree)
                        || minFree > LeasesDocument.MaxMinFree))
                {
                    error.WriteLine($"peguwire: --min-free is a number of GB from 0 to {LeasesDocument.MaxMinFree:0}, such as 6 or 2.5.");
                    return Usage;
                }
                if (!o.Flags.Contains("--wait"))
                    return await LeaseTakeAsync(name, (long)ttl.TotalMilliseconds, minFree, cancel).ConfigureAwait(false);
                if (ParseWait(o.Values.GetValueOrDefault("--timeout") ?? "24h") is not { } timeout)
                {
                    error.WriteLine($"peguwire: --timeout is a duration such as 30m or 2h, at most {WaitLongest.TotalHours:0}h.");
                    return Usage;
                }
                return await LeaseWaitAsync(name, (long)ttl.TotalMilliseconds, minFree, timeout, cancel).ConfigureAwait(false);
            case ["give", var name]:
                return await LeaseGiveAsync(name, cancel).ConfigureAwait(false);
            default:
                error.WriteLine("peguwire: unknown or incomplete lease command; see peguwire --skill.");
                return Usage;
        }
    }

    /// <summary>The caller, or null with why said: a lease is a terminal's.</summary>
    string? LeaseHolder()
    {
        if (caller is null)
            error.WriteLine("peguwire: a lease belongs to a terminal; outside a Herdr Core terminal there is no one to hold it.");
        return caller;
    }

    async Task<int> LeaseTakeAsync(string name, long ttl, double minFree, CancellationToken cancel)
    {
        if (LeaseHolder() is not { } who)
            return NotDone;
        if (await UpdateLeasesAsync((d, live) => d.Take(name, who, ttl, minFree, freeMemory(), live, now(), queue: false), cancel).ConfigureAwait(false) is not { } change)
            return NotDone;
        if (change.Until is { } until)
            return Taken(name, until);
        error.WriteLine($"peguwire: {change.Refused}. Do not use it anyway: wait your turn with --wait.");
        return NotDone;
    }

    /// <summary>
    /// Joins <paramref name="name"/>'s queue and waits until the lease is the caller's, then prints it and exits 0. It
    /// re-reads on the core's events, never polling the core; a holder's end and, while memory is short, every
    /// <see cref="MemoryRecheck"/> are the only timers. The caller's own terminal ending ends the wait (1), as does the
    /// timeout, and both take the caller off the queue.
    /// </summary>
    async Task<int> LeaseWaitAsync(string name, long ttl, double minFree, TimeSpan timeout, CancellationToken cancel)
    {
        if (LeaseHolder() is not { } who)
            return NotDone;
        // Heard from before the first read, so a lease given back between the read and the wait is not missed.
        await using var changes = await core.WatchAsync([LeasesDocument.Name], caller, cancel).ConfigureAwait(false);
        using var timed = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timed.CancelAfter(timeout);
        while (true)
        {
            var terminals = await core.TerminalsAsync(cancel).ConfigureAwait(false);
            if (terminals.FirstOrDefault(t => t.Address == who) is not { IsLive: true })
            {
                error.WriteLine($"peguwire: {who} ended; the wait ended with it.");
                return NotDone;
            }
            if (await UpdateLeasesAsync((d, live) => d.Take(name, who, ttl, minFree, freeMemory(), live, now(), queue: true), cancel).ConfigureAwait(false) is not { } change)
                return NotDone;
            if (change.Until is { } until)
                return Taken(name, until);
            if (change.Next is null)
            {
                error.WriteLine($"peguwire: {change.Refused}.");
                return NotDone;
            }

            // Until the next change, the holder's time running out, or a look at memory again, whichever is first.
            using var next = CancellationTokenSource.CreateLinkedTokenSource(timed.Token);
            if (change.Next.HolderOf(name, now()) is not null && change.Next.Leases[name].Until is var end)
                next.CancelAfter(TimeSpan.FromMilliseconds(Math.Max(1, end - now())));
            var queue = change.Next.Leases[name].Queue;
            if (queue.Any(e => e.MinFree > 0))
                next.CancelAfter(MemoryRecheckEvery);
            else if (queue.TakeWhile(e => e.Who != who).Any())
                next.CancelAfter(AheadRecheckEvery); // a waiter ahead that ended raises no event this wait hears

            try
            {
                if (!await changes.NextAsync(next.Token).ConfigureAwait(false))
                    throw new IOException("The core's connection ended during the wait.");
            }
            catch (OperationCanceledException) when (timed.IsCancellationRequested && !cancel.IsCancellationRequested)
            {
                await UpdateLeasesAsync((d, _) => LeaseChange.To(d.Leave(who)), cancel).ConfigureAwait(false);
                error.WriteLine($"peguwire: {name} did not come free within {timeout.TotalMinutes:0} minutes; you are off its queue.");
                return NotDone;
            }
            catch (OperationCanceledException) when (next.IsCancellationRequested && !cancel.IsCancellationRequested)
            {
                // A holder's time ran out, or memory is worth a look again: read again.
            }
        }
    }

    async Task<int> LeaseGiveAsync(string name, CancellationToken cancel)
    {
        if (LeaseHolder() is not { } who)
            return NotDone;
        if (await UpdateLeasesAsync((d, _) => d.Give(name, who, now()), cancel).ConfigureAwait(false) is not { } change)
            return NotDone;
        if (change.Next is null)
        {
            error.WriteLine($"peguwire: {change.Refused}.");
            return NotDone;
        }
        output.WriteLine($"You hold no lease on {name} now, and wait in no queue.");
        return Done;
    }

    int Taken(string name, long until)
    {
        if (json)
            // A lease's name is letters, digits, '.', '-' and '_' only (LeasesDocument.IsName): nothing to escape.
            output.WriteLine($"{{\"lease\": \"{name}\", \"until\": {until.ToString(CultureInfo.InvariantCulture)}}}");
        else
            output.WriteLine($"Lease {name} is yours until {Clock(until)}. Give it back as soon as you are done: peguwire lease give {name}");
        return Done;
    }

    /// <summary>
    /// Read, edit, write with the version read; on a clash, read and edit again (the edits are pure). A write that would
    /// change nothing is skipped: every waiter re-reads on each change, so an empty write would wake them all, again and
    /// again. A document a newer build wrote is never written. Null when it could not be stored (said why).
    /// </summary>
    async Task<LeaseChange?> UpdateLeasesAsync(Func<LeasesDocument, IReadOnlySet<string>, LeaseChange> edit, CancellationToken cancel)
    {
        for (var attempt = 0; attempt <= ConflictRetries; attempt++)
        {
            var terminals = await core.TerminalsAsync(cancel).ConfigureAwait(false);
            var live = terminals.Where(t => t.IsLive).Select(t => t.Address).ToHashSet();
            var (value, version) = await core.GetAsync(LeasesDocument.Name, cancel).ConfigureAwait(false);
            var leases = LeasesDocument.Parse(value);
            if (!leases.Writable)
            {
                error.WriteLine("peguwire: the leases were written by a newer Peguwire; not changed. Update Peguwire.");
                return null;
            }
            var change = edit(leases, live);
            if (change.Next is not { } next || JsonElement.DeepEquals(next.ToJson(), value))
                return change;
            if (await core.TrySetAsync(LeasesDocument.Name, next.ToJson(), version, cancel).ConfigureAwait(false))
                return change;
        }
        error.WriteLine("peguwire: the leases kept changing; try again.");
        return null;
    }

    /// <summary>Every lease: its holder (by name, or "ended"), until when, and the queue in order. Names and times only.</summary>
    async Task<int> ShowLeasesAsync(CancellationToken cancel)
    {
        var terminals = await core.TerminalsAsync(cancel).ConfigureAwait(false);
        var document = WorkspaceDocument.Parse((await core.GetAsync(WorkspaceDocument.Name, cancel).ConfigureAwait(false)).Value);
        var leases = LeasesDocument.Parse((await core.GetAsync(LeasesDocument.Name, cancel).ConfigureAwait(false)).Value);
        var t = now();
        var live = terminals.Where(x => x.IsLive).ToDictionary(x => x.Address);
        string Who(string address) => live.TryGetValue(address, out var term) && DisplayName(term, document) is { } name ? $"{address} {name}" : address;

        if (json)
        {
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream, Printed))
            {
                w.WriteStartArray();
                foreach (var (name, lease) in leases.Leases.OrderBy(l => l.Key, StringComparer.Ordinal))
                {
                    w.WriteStartObject();
                    w.WriteString("lease", name);
                    if (leases.HolderOf(name, t) is { } holder)
                    {
                        w.WriteString("holder", holder);
                        w.WriteBoolean("holder_live", live.ContainsKey(holder));
                        w.WriteNumber("until", lease.Until);
                    }
                    else
                        w.WriteNull("holder");
                    w.WriteStartArray("queue");
                    foreach (var wait in lease.Queue.Where(e => live.ContainsKey(e.Who)))
                        w.WriteStringValue(wait.Who);
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }
            output.WriteLine(Encoding.UTF8.GetString(stream.ToArray()));
            return Done;
        }

        if (leases.Leases.Count == 0)
        {
            output.WriteLine("No leases.");
            return Done;
        }
        var text = new StringBuilder();
        foreach (var (name, lease) in leases.Leases.OrderBy(l => l.Key, StringComparer.Ordinal))
        {
            var holder = leases.HolderOf(name, t) is not { } h ? "free"
                : live.ContainsKey(h) ? $"held by {Who(h)} until {Clock(lease.Until)}"
                : $"held until {Clock(lease.Until)} by {h}, which ended: its run may still go on";
            var queue = lease.Queue.Where(e => live.ContainsKey(e.Who)).Select(e => Who(e.Who)).ToList();
            text.AppendLine($"{name}: {holder}; queue: {(queue.Count == 0 ? "empty" : string.Join(", ", queue))}");
        }
        output.Write(text.ToString());
        return Done;
    }
}
