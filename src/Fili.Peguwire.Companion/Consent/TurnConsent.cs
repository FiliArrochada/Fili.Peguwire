using System.Security.Cryptography;
using System.Text;
using Fili.Peguwire.Companion.Turns;

namespace Fili.Peguwire.Companion.Consent;

/// <summary>The kinds of data a path may carry (09 § Consent matrix). The person's own words (C1) always go.</summary>
[Flags]
public enum DataClasses
{
    None = 0,

    /// <summary>C2: what the app shows of terminals and agents; covered by the path's own consent (D30).</summary>
    AppState = 1,

    /// <summary>C3: the person's notes; asked by a card each time (D28, FR-15).</summary>
    Notes = 2,

    /// <summary>C4: agent history; asked by a card each time (D28, FR-15).</summary>
    History = 4,
}

/// <summary>What the person did with a consent card.</summary>
public enum CardAnswer
{
    Release,
    Refuse,

    /// <summary>No answer within the card's time (FR-15: "not shared").</summary>
    Silent,
}

/// <summary>
/// One consent card: the exact items a tool would return (each the item's JSON, byte for byte as the
/// result will carry it), the class, and where they would go. <see cref="FreshAfter"/> says the brain's
/// next turn starts afresh if they are released (D32: BR1 keeps them in its session).
/// </summary>
public sealed record ConsentRequest(DataClasses Class, string Destination, IReadOnlyList<string> Items, bool FreshAfter);

/// <summary>Shows a consent card in the conversation and waits for the person (the view is the app's, ADR-0025).</summary>
public interface IConsentCard
{
    Task<CardAnswer> AskAsync(ConsentRequest request, CancellationToken cancel);
}

/// <summary>Whether notes or history may go to this turn's brain: the tool layer asks before it returns any (FR-15).</summary>
public interface IReleaseGate
{
    /// <summary>
    /// True when <paramref name="items"/> (the exact items the result will carry) may be returned. While a card
    /// waits, <paramref name="clock"/> is paused.
    /// </summary>
    ValueTask<bool> MayReleaseAsync(DataClasses kind, IReadOnlyList<string> items, TurnClock clock, CancellationToken cancel);

    /// <summary>Something was released this turn (D32: a BR1 brain's next turn starts a new session).</summary>
    bool Released { get; }
}

/// <summary>The gates that never ask.</summary>
public static class ReleaseGates
{
    /// <summary>A brain whose data never leaves the device (BR5, a loopback BR3): nothing is asked (D28).</summary>
    public static IReleaseGate StaysOnDevice { get; } = new Fixed(true);

    /// <summary>Nothing leaves: every notes or history call is "not shared". The default where no card can be shown.</summary>
    public static IReleaseGate NothingLeaves { get; } = new Fixed(false);

    sealed class Fixed(bool allows) : IReleaseGate
    {
        public bool Released => false;

        public ValueTask<bool> MayReleaseAsync(DataClasses kind, IReadOnlyList<string> items, TurnClock clock, CancellationToken cancel) => new(allows);
    }
}

/// <summary>
/// Consent inside one turn for a brain whose data leaves the device (06 § Consent inside a turn, FR-15):
/// <list type="bullet">
/// <item>a class the path's consent does not carry is never asked: "not shared";</item>
/// <item>a "yes" covers only the items its card showed; a call returning only those reuses it, anything else asks again;</item>
/// <item>a "no", or silence for <see cref="CardLimit"/>, holds for that class for the rest of the turn;</item>
/// <item>at most <see cref="MaxCards"/> cards a turn: a further call that needs one is "not shared", so a brain cannot wear the person down;</item>
/// <item>the turn's clock is paused while a card waits.</item>
/// </list>
/// An empty result needs no card: nothing would leave.
/// </summary>
public sealed class TurnConsent(IConsentCard card, string destination, DataClasses allowed, bool freshAfter) : IReleaseGate
{
    public const int MaxCards = 2;

    /// <summary>How long a card waits (FR-15, provisional). Claude Code 2.1.337 waited 240 s for a held call (15 § The held call).</summary>
    public static readonly TimeSpan CardLimit = TimeSpan.FromSeconds(60);

    readonly HashSet<string> _released = new(StringComparer.Ordinal);
    readonly SemaphoreSlim _one = new(1, 1);
    DataClasses _refused;
    int _cards;

    public bool Released { get; private set; }

    /// <summary>Cards shown this turn.</summary>
    public int Cards => Volatile.Read(ref _cards);

    public TimeSpan Limit { get; init; } = CardLimit;

    public async ValueTask<bool> MayReleaseAsync(DataClasses kind, IReadOnlyList<string> items, TurnClock clock, CancellationToken cancel)
    {
        if (kind is not (DataClasses.Notes or DataClasses.History))
            throw new ArgumentOutOfRangeException(nameof(kind), "Only notes and history are asked by a card.");
        if (items.Count == 0)
            return true;
        // One card at a time: a second call waits for the first's answer, which may cover it.
        await _one.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            if ((allowed & kind) == 0 || (_refused & kind) != 0)
                return false;
            var keys = items.Select(Key).ToList();
            if (keys.All(_released.Contains))
                return true;
            if (_cards >= MaxCards)
                return false;
            Interlocked.Increment(ref _cards);

            CardAnswer answer;
            using (clock.Pause())
            using (var wait = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                wait.CancelAfter(Limit);
                try
                {
                    answer = await card.AskAsync(new ConsentRequest(kind, destination, [.. items], freshAfter), wait.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
                {
                    answer = CardAnswer.Silent;
                }
            }
            if (answer != CardAnswer.Release)
            {
                _refused |= kind;
                return false;
            }
            _released.UnionWith(keys);
            Released = true;
            return true;
        }
        finally
        {
            _one.Release();
        }
    }

    /// <summary>An item's identity across calls: its bytes' hash, so a "yes" is matched to exactly what it showed.</summary>
    static string Key(string item) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(item)));
}
