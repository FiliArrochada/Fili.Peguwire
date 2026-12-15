namespace Fili.Peguwire.Companion.Brains;

/// <summary>The one vetted model BR6 runs (D61): what the person is shown before downloading it.</summary>
/// <param name="Name">Its name as its publisher gives it.</param>
/// <param name="Bytes">The file's exact size.</param>
/// <param name="Licence">Its licence's SPDX id (D63: Apache-2.0 or MIT).</param>
/// <param name="Publisher">Where it comes from (D62), as the person reads it.</param>
public sealed record LocalModelInfo(string Name, long Bytes, string Licence, string Publisher);

/// <summary>Why BR6 cannot be offered on this device, whatever is downloaded.</summary>
public enum LocalUnavailable
{
    None,

    /// <summary>Less memory than D60's floor.</summary>
    TooLittleMemory,

    /// <summary>This build carries no engine (it ships only in builds made for it, D68).</summary>
    NoEngine,
}

/// <summary>How a download ended.</summary>
public enum LocalDownload
{
    Done,

    /// <summary>The file arrived but its SHA-256 is not the pinned one: deleted (D61).</summary>
    HashMismatch,

    /// <summary>Not reached, or the connection broke: nothing kept.</summary>
    Failed,

    /// <summary>The person cancelled: nothing kept.</summary>
    Cancelled,

    /// <summary>Not enough free space for the file.</summary>
    NoRoom,
}

/// <summary>
/// BR6's setup as the companion's settings show it (ADR-0032): the model, whether this device can run it, its
/// download and its removal. A head that can run BR6 supplies one; elsewhere there is none.
/// </summary>
public interface ILocalBrainSetup
{
    LocalModelInfo Model { get; }

    LocalUnavailable Why { get; }

    /// <summary>The model is on this device and its hash was checked.</summary>
    bool Downloaded { get; }

    /// <summary>Downloads the model from its publisher, reporting the share done (0–1); never kept unless its hash matches.</summary>
    Task<LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel);

    /// <summary>Deletes the model and ends the engine.</summary>
    void Remove();

    /// <summary>The brain, when the device can run it and the model is downloaded; null otherwise.</summary>
    IBrain? Brain { get; }
}
