using HerdrNet.Transport;

namespace Fili.Peguwire.Transport;

/// <summary>
/// A carrier made only when it first dials, off the UI thread: its secret is read then, not when the
/// window lists the computer (owner, 2026-12-14; a secret store can wait on an unlock prompt, up to its
/// timeout, which on the UI thread froze the window). Until then <paramref name="shape"/>, the same kind
/// of carrier made without the secret, answers what it can do (<see cref="Carriers.Find{T}"/>): those
/// answers never need the secret. Once made, the real carrier answers, and <see cref="Made"/> says so.
/// A dial that finds no secret fails through <paramref name="missing"/> and keeps nothing: a keyring left
/// locked (its prompt unanswered) gives no secret, and once unlocked, *Reconnect* reads it again.
/// </summary>
/// <param name="shape">The transport's carrier made with no secret: never dialled.</param>
/// <param name="make">Reads the secret and makes the real carrier; null without a secret.</param>
/// <param name="missing">The carrier a dial without a secret fails through (a <see cref="NoCarrier"/>).</param>
public sealed class DeferredCarrier(IHerdrTransport shape, Func<IHerdrTransport?> make, Func<IHerdrTransport> missing) : IHerdrTransport, IWrappedCarrier
{
    readonly Lock _gate = new();
    IHerdrTransport? _real;

    /// <summary>The real carrier once made, the shape before.</summary>
    public IHerdrTransport Inner => Volatile.Read(ref _real) ?? shape;

    /// <summary>Whether the real carrier was made (its secret read).</summary>
    public bool IsMade => Volatile.Read(ref _real) is not null;

    public string Description => shape.Description;

    /// <summary>The real carrier was just made, on the thread that dialled.</summary>
    public event Action<IHerdrTransport>? Made;

    public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
    {
        var real = Volatile.Read(ref _real) ?? await Task.Run(Make, cancellationToken).ConfigureAwait(false);
        return await real.OpenAsync(cancellationToken).ConfigureAwait(false);
    }

    IHerdrTransport Make()
    {
        IHerdrTransport made;
        lock (_gate)
        {
            if (_real is { } existing)
                return existing;
            if (make() is not { } real)
                return missing();
            made = real;
            Volatile.Write(ref _real, made);
        }

        Made?.Invoke(made);
        return made;
    }
}
