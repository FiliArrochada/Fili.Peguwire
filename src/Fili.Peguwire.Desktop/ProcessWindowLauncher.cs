using System.Diagnostics;
using System.Reflection;
using Fili.Peguwire.Common;
using Fili.Peguwire.Connection;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// Opens another core as a new Peguwire process with <c>--profile</c> (or <c>--local</c>), started the
/// way this one was (apphost, or <c>dotnet app.dll</c>).
/// </summary>
public sealed class ProcessWindowLauncher : IWindowLauncher
{
    public bool CanOpen => true;

    public void Open(ConnectionProfile? profile)
    {
        var host = Environment.ProcessPath ?? throw new InvalidOperationException("This process has no executable path.");
        var start = new ProcessStartInfo(host) { UseShellExecute = false }.Outside();
        // Run as `dotnet Fili.Peguwire.Desktop.dll`: the host needs the app's assembly first.
        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add((Assembly.GetEntryAssembly() ?? typeof(ProcessWindowLauncher).Assembly).Location);
        if (profile is null)
            start.ArgumentList.Add("--local");
        else
        {
            start.ArgumentList.Add("--profile");
            start.ArgumentList.Add(profile.Name);
        }

        Process.Start(start)?.Dispose();
    }
}
