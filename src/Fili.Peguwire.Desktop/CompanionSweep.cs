using Fili.Peguwire.Companion.Brain.Agent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// At the app's start, removes what a crashed companion run left (FR-28, F3, F4): its MCP configuration files
/// and, on Linux, any agent descendant still in its group. Off the start's path: the window does not wait.
/// </summary>
sealed class CompanionSweep(ILogger<CompanionSweep> log) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = CompanionFolders.SweepAtStartAsync(CompanionFolders.Run, log);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
