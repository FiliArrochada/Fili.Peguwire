using System.IO.Pipes;
using System.Text;
using HerdrNet;
using HerdrNet.Transport;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Transport.Rdp;

/// <summary>
/// The protocol through an open Remote Desktop session: the local pipe Peguwire's plug-in in mstsc
/// offers for the computer (<see cref="RdpWire.PipeName"/>, this Windows user's only), which carries it
/// over the session's channel to Peguwire there. The device sends its token; the computer answers one
/// byte, yes or no, and the protocol follows. A refused token is remembered: no attempt dials again
/// until <see cref="AllowAgain"/>.
/// </summary>
/// <param name="computerId">The computer's id, from the code.</param>
/// <param name="token">The device's token.</param>
/// <param name="name">The computer's name, for messages.</param>
/// <param name="plugin">Whether mstsc has Peguwire's plug-in (worded into the message when no session is open).</param>
/// <param name="windowWithoutPlugin">
/// Whether a Remote Desktop window is open here without the plug-in loaded (<see cref="RdpPlugin.WindowWithoutPlugin"/>):
/// then the message says to open Remote Desktop again, rather than to open it.
/// </param>
public sealed class RdpCarrier(string computerId, string token, string name, Func<bool>? plugin = null, Func<bool>? windowWithoutPlugin = null)
    : IHerdrTransport, IRefusingCarrier, IReachableCarrier
{
    /// <summary>Whether a Remote Desktop session to the computer offers its channel now (its pipe is there).</summary>
    public bool Reachable => RdpWire.PipeExists(RdpWire.PipeName(computerId));

    /// <summary>The computer's answer to a token.</summary>
    internal const byte Accepted = 1, Refused = 0;

    /// <summary>How long a pipe from an open session may take to appear (the plug-in offers the next one as the last is taken).</summary>
    internal static TimeSpan PipeTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How long the token's answer may take.</summary>
    internal static TimeSpan HandshakeTimeout { get; set; } = TimeSpan.FromSeconds(30);

    volatile Func<string>? _refused;

    /// <summary>The computer, never the token.</summary>
    public string Description => "rdp:" + name;

    public void AllowAgain() => _refused = null;

    public bool Refusing => _refused is not null;

    public async ValueTask<Stream> OpenAsync(CancellationToken cancellationToken = default)
    {
        if (_refused is { } why)
            throw new PairingRefusedException(why());
        var pipe = new NamedPipeClientStream(".", RdpWire.PipeName(computerId), PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(PipeTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException e)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            // No Remote Desktop window is open to it, or mstsc started before the plug-in was set up.
            throw new HerdrConnectionException(NoPipe(), e);
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        using var handshake = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        handshake.CancelAfter(HandshakeTimeout);
        try
        {
            await pipe.WriteAsync(Encoding.UTF8.GetBytes(token + "\n"), handshake.Token).ConfigureAwait(false);
            await pipe.FlushAsync(handshake.Token).ConfigureAwait(false);
            var answer = new byte[1];
            if (await pipe.ReadAsync(answer, handshake.Token).ConfigureAwait(false) == 0)
                throw new IOException("The computer closed the connection before answering.");
            if (answer[0] != Accepted)
            {
                _refused = () => Fmt(Tr.Pair_KeyRefused, name);
                throw new PairingRefusedException(_refused());
            }

            return pipe;
        }
        catch (PairingRefusedException)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }
        catch (Exception e) when (e is IOException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            // The session or its Peguwire went away mid-way: not there for now.
            throw new HerdrConnectionException(Fmt(Tr.Pair_RdpNotOpen, name), e);
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Why no pipe came: no plug-in in this copy, a window that started before it was set up, or no window open.</summary>
    string NoPipe() =>
        plugin?.Invoke() == false ? Tr.Pair_RdpNoPlugin
        : windowWithoutPlugin?.Invoke() == true ? Fmt(Tr.Pair_RdpReopen, name)
        : Fmt(Tr.Pair_RdpNotOpen, name);
}
