using System.Security.Cryptography;

namespace Fili.Peguwire.Companion.Proposals;

/// <summary>A plan in the book: its id, its hash, when it expires.</summary>
public sealed record Proposal(string Id, string Hash, ProposalPlan Plan, DateTimeOffset Expires);

/// <summary>Why a plan was not handed out.</summary>
public enum Taken
{
    Taken,
    Unknown,
    Expired,

    /// <summary>The hash given is not the plan's: what was confirmed is not what was planned.</summary>
    Changed,
}

/// <summary>
/// The plans waiting for the person (ADR-0030), in memory only: an app restart drops every one. At most
/// <see cref="MaxPending"/> at once, each for <see cref="Lifetime"/>, each handed out once. The id is 128
/// random bits from the platform's cryptographic generator (32 lowercase hex digits), the hash
/// <see cref="ProposalPlan.Hash"/>; both formats are frozen once published.
/// </summary>
public sealed class ProposalBook(TimeProvider? time = null)
{
    public const int MaxPending = 3;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    readonly TimeProvider _time = time ?? TimeProvider.System;
    readonly Dictionary<string, Proposal> _pending = new(StringComparer.Ordinal);
    readonly Lock _lock = new();
    ITimer? _expiry;

    /// <summary>A plan was added: the app opens its dialog. Raised outside the book's lock.</summary>
    public event Action<Proposal>? Added;

    /// <summary>Plans were withdrawn (the stop, the person, their time running out): the app closes their dialogs. Raised outside the book's lock.</summary>
    public event Action<IReadOnlyList<string>>? Withdrawn;

    public IReadOnlyList<Proposal> Pending
    {
        get
        {
            List<string> expired;
            List<Proposal> pending;
            lock (_lock)
            {
                expired = Prune();
                pending = [.. _pending.Values];
            }
            Report(expired);
            return pending;
        }
    }

    /// <summary>Puts <paramref name="plan"/> in the book; null when <see cref="MaxPending"/> are already waiting.</summary>
    public Proposal? Add(ProposalPlan plan)
    {
        Proposal? proposal = null;
        List<string> expired;
        lock (_lock)
        {
            expired = Prune();
            if (_pending.Count < MaxPending)
            {
                proposal = new Proposal(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)), plan.Hash(), plan, _time.GetUtcNow() + Lifetime);
                _pending[proposal.Id] = proposal;
                Arm();
            }
        }
        Report(expired);
        if (proposal is null)
            return null;
        Added?.Invoke(proposal);
        return proposal;
    }

    /// <summary>
    /// Hands out the plan under <paramref name="id"/> if <paramref name="hash"/> is its hash and it has not
    /// expired, and removes it: a plan is used once. A wrong hash removes it too: the plan shown was not the
    /// plan kept, and neither is trusted again.
    /// </summary>
    public (Taken, ProposalPlan?) Take(string id, string hash)
    {
        lock (_lock)
        {
            if (!_pending.Remove(id, out var p))
                return (Taken.Unknown, null);
            if (p.Expires <= _time.GetUtcNow())
                return (Taken.Expired, null);
            if (!CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(hash), System.Text.Encoding.ASCII.GetBytes(p.Hash)))
                return (Taken.Changed, null);
            // The plan is hashed again, so a plan changed in memory since it was added is not handed out.
            if (p.Plan.Hash() != p.Hash)
                return (Taken.Changed, null);
            return (Taken.Taken, p.Plan);
        }
    }

    /// <summary>The person closed the dialog without confirming.</summary>
    public bool Withdraw(string id)
    {
        bool removed;
        lock (_lock)
            removed = _pending.Remove(id);
        if (removed)
            Withdrawn?.Invoke([id]);
        return removed;
    }

    /// <summary>The stop (FR-17): every plan goes. Returns how many.</summary>
    public int WithdrawAll()
    {
        List<string> ids;
        lock (_lock)
        {
            ids = [.. _pending.Keys];
            _pending.Clear();
        }
        if (ids.Count > 0)
            Withdrawn?.Invoke(ids);
        return ids.Count;
    }

    /// <summary>Under the lock: drops expired plans and returns their ids, for <see cref="Report"/> outside it.</summary>
    List<string> Prune()
    {
        var now = _time.GetUtcNow();
        var expired = _pending.Where(p => p.Value.Expires <= now).Select(p => p.Key).ToList();
        foreach (var id in expired)
            _pending.Remove(id);
        return expired;
    }

    /// <summary>Under the lock: the timer is set for the next plan to expire, so its dialog closes then, not only when the book is next used.</summary>
    void Arm()
    {
        if (_pending.Count == 0)
        {
            _expiry?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }
        var due = _pending.Values.Min(p => p.Expires) - _time.GetUtcNow();
        _expiry ??= _time.CreateTimer(_ => Expire(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _expiry.Change(due < TimeSpan.Zero ? TimeSpan.Zero : due, Timeout.InfiniteTimeSpan);
    }

    void Expire()
    {
        List<string> expired;
        lock (_lock)
        {
            expired = Prune();
            Arm();
        }
        Report(expired);
    }

    void Report(List<string> expired)
    {
        if (expired.Count > 0)
            Withdrawn?.Invoke(expired);
    }
}
