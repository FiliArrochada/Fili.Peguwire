using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Connection;

/// <summary>
/// What a core says about outliving its user's logout (hc 0.1.21: <c>keeps_running_after_logout</c>,
/// <c>logout_linger_user</c>), in words. Only a core that knows its programs stop gets a note; true,
/// unknown and cores before 0.1.21 say nothing.
/// </summary>
public static class LogoutNotes
{
    /// <summary>The note, or empty when there is nothing to warn about.</summary>
    public static string For(bool? keepsRunningAfterLogout, string? lingerUser) =>
        keepsRunningAfterLogout is false
            ? lingerUser is { Length: > 0 } user ? Fmt(Tr.Machines_StopsAtLogout, user) : Tr.Machines_StopsAtLogoutAnyone
            : "";
}
