namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>
/// Where the hc connect helper (<c>Fili.Peguwire.HcConnect</c>, a console program beside the app) is, at
/// a path that stays put across updates, for an administrator's key lines to run (ADR-0022). The
/// desktop head knows where that is: a fixed file under local app data when installed, the build otherwise.
/// </summary>
public sealed record HcConnectHelper(string Executable);
