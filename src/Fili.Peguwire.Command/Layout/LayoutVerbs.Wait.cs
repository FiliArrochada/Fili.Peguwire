using System.Globalization;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.Command.Layout;

internal sealed partial class LayoutVerbs
{
    // ── inbox --wait (design 37 §2.1): an idle agent wakes when its background wait ends ────────────────────────────

    /// <summary>How long a wait lasts when <c>--timeout</c> is not given.</summary>
    internal static readonly TimeSpan WaitDefault = TimeSpan.FromHours(1);

    /// <summary>The longest wait taken.</summary>
    internal static readonly TimeSpan WaitLongest = TimeSpan.FromHours(24);

    /// <summary>
    /// Blocks until mail waits for the caller (its address, or the role it holds when the mail comes) or for
    /// <paramref name="role"/>, then prints only how many messages wait, never a word of them, and takes none out:
    /// the agent reads them with <c>inbox</c>. At the timeout it reads the mail once more and prints what waits,
    /// <c>0 messages</c> when none, so a change it never heard costs at most the timeout; both exit 0. It hears the
    /// core's events and reads the mail again on each, never polling. A connection that ends throws
    /// <see cref="IOException"/>, for <see cref="LayoutRun"/> to connect again; the caller's own terminal ending ends
    /// the wait (1), so a wait an agent left behind never outlives it.
    /// <para>For the lead (the caller holds role <c>lead</c>, or <c>--role lead</c>) a check on the board's schedule
    /// falling due ends it too (D114), with the count of checks due beside the messages: the check's words reach the
    /// lead only through its own <c>board</c> read. A due check stays due until the lead marks it done.</para>
    /// </summary>
    async Task<int> InboxWaitAsync(string? role, string? timeoutText, CancellationToken cancel)
    {
        if (ParseWait(timeoutText) is not { } timeout)
        {
            error.WriteLine($"peguwire: --timeout is a duration such as 90s, 30m or 2h, at most {WaitLongest.TotalHours:0}h.");
            return Usage;
        }
        var named = role is null ? null : TerminalRoles.Normalize(role);
        if (role is not null && named is not { Length: > 0 })
        {
            error.WriteLine($"peguwire: {role} is not a role; see peguwire ls.");
            return Usage;
        }
        if (caller is null && named is null)
        {
            error.WriteLine("peguwire: inbox --wait waits for a terminal's own mail; outside a Herdr Core terminal, name a role with --role.");
            return NotDone;
        }

        // Heard from before the first read, so mail written between the read and the wait is not missed.
        await using var changes = await core.WatchAsync([MailDocument.Name, BoardDocument.Name], caller, cancel).ConfigureAwait(false);
        using var timed = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timed.CancelAfter(timeout);
        var timedOut = false;
        while (true)
        {
            var terminals = await core.TerminalsAsync(cancel).ConfigureAwait(false);
            var self = caller is null ? null : terminals.FirstOrDefault(t => t.Address == caller);
            if (caller is not null && self is not { IsLive: true })
            {
                error.WriteLine($"peguwire: {caller} ended; the wait ended with it.");
                return NotDone;
            }
            var held = self is null ? null : TerminalRoles.Of(self.Labels);
            var (value, _) = await core.GetAsync(MailDocument.Name, cancel).ConfigureAwait(false);
            var count = MailDocument.Parse(value)
                .For(m => (caller is not null && m.To == caller) || (held is not null && m.To == held) || (named is not null && m.To == named), now())
                .Count;
            var lead = held == LeadRole || named == LeadRole;
            var board = lead ? BoardDocument.Parse((await core.GetAsync(BoardDocument.Name, cancel).ConfigureAwait(false)).Value) : null;
            var due = board?.Due(now()) ?? 0;
            if (count > 0 || due > 0 || timedOut)
                return Counted(count, lead ? due : null);
            // Until the next change, or until the lead's next check falls due, whichever is first.
            using var until = CancellationTokenSource.CreateLinkedTokenSource(timed.Token);
            if (board?.NextDue(now()) is { } next)
                until.CancelAfter(TimeSpan.FromMilliseconds(Math.Max(1, next - now())));
            try
            {
                if (!await changes.NextAsync(until.Token).ConfigureAwait(false))
                    throw new IOException("The core's connection ended during the wait.");
            }
            catch (OperationCanceledException) when (timed.IsCancellationRequested && !cancel.IsCancellationRequested)
            {
                timedOut = true;
            }
            catch (OperationCanceledException) when (until.IsCancellationRequested && !cancel.IsCancellationRequested)
            {
                // A check fell due: read again.
            }
        }
    }

    /// <summary>
    /// The counts alone: an agent is woken by this, so it carries nothing another agent wrote. <paramref name="due"/>,
    /// the lead's checks due, is given only to the lead.
    /// </summary>
    int Counted(int count, int? due)
    {
        var messages = count.ToString(CultureInfo.InvariantCulture);
        if (json)
            output.WriteLine(due is { } d ? $"{{\"messages\": {messages}, \"due\": {d.ToString(CultureInfo.InvariantCulture)}}}" : $"{{\"messages\": {messages}}}");
        else
            output.WriteLine((count == 1 ? "1 message" : $"{messages} messages")
                + (due is > 0 and var c ? c == 1 ? ", 1 check due" : $", {c.ToString(CultureInfo.InvariantCulture)} checks due" : ""));
        return Done;
    }

    /// <summary>
    /// <c>--timeout</c>: a whole number of seconds, minutes or hours (<c>90s</c>, <c>30m</c>, <c>2h</c>; bare is
    /// seconds), more than none and at most <see cref="WaitLongest"/>; none given is <see cref="WaitDefault"/>.
    /// Null when it is none of those.
    /// </summary>
    internal static TimeSpan? ParseWait(string? text)
    {
        if (text is null)
            return WaitDefault;
        var unit = text.Length > 0 && char.IsAsciiLetter(text[^1]) ? char.ToLowerInvariant(text[^1]) : 's';
        var digits = char.IsAsciiLetter(text.Length > 0 ? text[^1] : '0') ? text[..^1] : text;
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit) || !long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            return null;
        TimeSpan span;
        switch (unit)
        {
            case 's': span = TimeSpan.FromSeconds(Math.Min(n, (long)WaitLongest.TotalSeconds + 1)); break;
            case 'm': span = TimeSpan.FromMinutes(Math.Min(n, (long)WaitLongest.TotalMinutes + 1)); break;
            case 'h': span = TimeSpan.FromHours(Math.Min(n, (long)WaitLongest.TotalHours + 1)); break;
            default: return null;
        }
        return span > TimeSpan.Zero && span <= WaitLongest ? span : null;
    }
}
