namespace Fili.Peguwire.Connection;

/// <summary>
/// This computer's core when it runs where this app cannot reach it (ADR-0022): started by an elevated
/// program (an administrator's SSH login, an elevated terminal), Herdr Core labels its pipe High
/// integrity, and an ordinary window is turned away until it stops. Registered only by a head that can
/// see and fix that (the desktop, on Windows); elsewhere there is none.
/// </summary>
public interface ICoreLockout
{
    /// <summary>Whether <paramref name="session"/>'s core exists and turns this app away. Quick, never throws.</summary>
    bool IsLockedOut(string? session);

    /// <summary>
    /// Stops that core from an elevated step (Windows asks; the person's to accept), then starts it again
    /// as this user. Only behind a confirmed request (ADR-0009): its programs end. Throws
    /// <see cref="InvalidOperationException"/> with a message in words when refused or failed.
    /// </summary>
    Task RestartHereAsync(string? session);
}
