using Fili.Peguwire.Connection;
using HerdrNet;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fili.Peguwire.AgentSetup;

/// <summary>
/// Keeps the reporter on every computer in the window as new as this app's (owner, 2026-12-02, D23):
/// each time a computer connects, <see cref="AgentSetupService.RefreshReporterAsync"/> replaces Peguwire's
/// own copy there when it differs, silently, where an agent was set up. A head that ships no reporters
/// (a phone, a page) does nothing, and neither does a test run (<paramref name="testRun"/>, D123: started with
/// <c>--session</c> on a scratch core, it shares the person's own Peguwire folder and must not replace the
/// reporter their agents run).
/// </summary>
public sealed class ReporterRefresh(MachineRegistry registry, IReporterBinaries binaries, ILogger? logger = null, bool testRun = false)
{
    readonly ILogger _logger = logger ?? NullLogger.Instance;
    readonly HashSet<Machine> _followed = [];

    /// <summary>Follows every computer, and those added later; nothing in a test run. UI thread.</summary>
    public void Start()
    {
        if (testRun)
            return;
        registry.Changed += FollowAll;
        FollowAll();
    }

    void FollowAll()
    {
        foreach (var machine in registry.All)
            if (_followed.Add(machine))
            {
                machine.Supervisor.StateChanged += s =>
                {
                    if (s.State == HerdrConnectionState.Connected)
                        _ = RefreshAsync(machine);
                };
                if (machine.Supervisor.Current is not null)
                    _ = RefreshAsync(machine);
            }
    }

    async Task RefreshAsync(Machine machine)
    {
        try
        {
            if (await new AgentSetupService(new CoreComputerFiles(machine.Supervisor), binaries).RefreshReporterAsync().ConfigureAwait(false))
                _logger.LogInformation("Reporter refreshed on a computer");
        }
        catch (Exception e) when (e is HerdrException or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            // In use (a hook running it), or the computer went away: the next connection tries again.
            _logger.LogDebug("Reporter not refreshed: {Message}", e.Message);
        }
    }
}
