using System.Diagnostics;

namespace Fili.Peguwire.Common;

/// <summary>Starts another Peguwire process, the way this one was started (apphost, or <c>dotnet app.dll</c>).</summary>
public static class SelfStart
{
    /// <summary>A start info for a new Peguwire; add the arguments.</summary>
    public static ProcessStartInfo Info()
    {
        var host = Environment.ProcessPath ?? throw new InvalidOperationException("This process has no executable path.");
        var start = new ProcessStartInfo(host) { UseShellExecute = false };
        // Run as `dotnet Fili.Peguwire.dll`: the host needs the app's assembly first.
        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(SelfStart).Assembly.Location);
        return start;
    }
}
