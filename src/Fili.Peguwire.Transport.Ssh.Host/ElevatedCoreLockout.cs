using System.Diagnostics;
using System.IO.Pipes;
using Fili.Peguwire.Connection;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Transport.Ssh.Host;

/// <summary>
/// Windows: this computer's Herdr Core started elevated (an administrator's SSH login, an elevated
/// terminal) labels its pipe High integrity, and this window is turned away (ADR-0022). Seen by
/// opening the pipe: "access denied" from a pipe that exists says exactly that. Fixed, on request, by
/// one elevated step that stops it (and gives older device keys the <see cref="HcConnectHelper"/>,
/// so it does not happen again), then <c>hc server start</c> as this user.
/// </summary>
public sealed class ElevatedCoreLockout(IOptions<HerdrOptions> options, SshPairingMethod ssh, ILogger<ElevatedCoreLockout> logger) : ICoreLockout
{
    readonly HerdrOptions _options = options.Value;

    public bool IsLockedOut(string? session)
    {
        if (!OperatingSystem.IsWindows())
            return false;
        try
        {
            using var pipe = new NamedPipeClientStream(".", HerdrEndpoint.Resolve(session).PipeName, PipeDirection.InOut);
            pipe.Connect(0);
            return false; // it let us in: whatever failed, it was not this
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
        catch (Exception e) when (e is TimeoutException or IOException or InvalidOperationException)
        {
            return false; // no pipe, or every instance busy
        }
    }

    public Task RestartHereAsync(string? session) => Task.Run(() =>
    {
        var hc = HcLocator.Find(_options.HcPath) ?? throw new InvalidOperationException(Tr.Restart_Failed);
        // hc server stop refuses nothing it can reach, and elevated it can reach the elevated core.
        var stop = AdminKeysScript.Script(
            session is null ? "" : $"$env:HC_SESSION = {AdminKeysScript.Quote(session)}",
            $"& {AdminKeysScript.Quote(hc)} server stop | Out-Null",
            "if ($LASTEXITCODE -ne 0) { exit 4 }");
        // Then, under the same prompt, older device keys get the helper. Last, and never failing the step:
        // the core is already stopped, and those keys can be changed again next time.
        var upgrade = ssh.AdminKeysUpgrade() is { } keys ? $"try {{\n{keys}}} catch {{ }}\n" : "";
        Elevated.Run(stop + upgrade, logger, Tr.Restart_Declined, Tr.Restart_Failed, TimeSpan.FromMinutes(2));
        logger.LogInformation("Stopped the elevated core of session {Session}", session ?? "default");

        // This process is the person's own, unelevated: the core it starts is one this window can reach.
        // The core runs on for days, its terminals' holders with it: never in the app's folder.
        var start = new ProcessStartInfo(hc) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Common.ChildFolder.Path };
        start.ArgumentList.Add("server");
        start.ArgumentList.Add("start");
        if (session is not null)
            start.Environment["HC_SESSION"] = session;
        using var started = Process.Start(start) ?? throw new InvalidOperationException(Tr.Restart_Failed);
        _ = started.StandardOutput.ReadToEndAsync();
        _ = started.StandardError.ReadToEndAsync();
        if (!started.WaitForExit(TimeSpan.FromSeconds(30)) || started.ExitCode != 0)
        {
            logger.LogWarning("hc server start did not succeed after stopping the elevated core");
            throw new InvalidOperationException(Tr.Restart_Failed);
        }
    });
}
