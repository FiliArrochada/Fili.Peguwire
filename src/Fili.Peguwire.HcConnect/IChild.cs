using System.Diagnostics;

namespace Fili.Peguwire.HcConnect;

/// <summary>A started <c>hc connect</c>, as the relay sees it: the streams to it and from it, and its exit.</summary>
internal interface IChild : IDisposable
{
    /// <summary>Its standard input.</summary>
    Stream Input { get; }

    /// <summary>Its standard output.</summary>
    Stream Output { get; }

    /// <summary>Its standard error.</summary>
    Stream Error { get; }

    /// <summary>Waits until it ends; its exit code.</summary>
    int WaitForExit();
}

/// <summary>An <see cref="IChild"/> started by <see cref="Process"/> with all three streams redirected.</summary>
internal sealed class ProcessChild(Process process) : IChild
{
    public Stream Input => process.StandardInput.BaseStream;

    public Stream Output => process.StandardOutput.BaseStream;

    public Stream Error => process.StandardError.BaseStream;

    public int WaitForExit()
    {
        process.WaitForExit();
        return process.ExitCode;
    }

    public void Dispose() => process.Dispose();
}
