using System.Security.Cryptography;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Companion.Tools;

namespace Fili.Peguwire.Companion.Brain.Local;

/// <summary>A model file BR6 can run, pinned (D61): its publisher's address, exact size and SHA-256, its licence.</summary>
public sealed record LocalModel(LocalModelInfo Info, Uri Address, string Sha256, string FileName);

/// <summary>
/// The models S1 measured (design 29's 20 § S1), each pinned by hash, and the one vetted for this release (D61).
/// Changing <see cref="Vetted"/> means running S1's question set again (D61). Only Apache-2.0 or MIT (D63),
/// within 2.5 GB (D58), from the publisher's own page or the GGUF page its model card names (D62).
/// </summary>
public static class LocalModels
{
    static LocalModel Model(string name, string licence, string publisher, string repo, string file, long bytes, string sha256) =>
        new(new LocalModelInfo(name, bytes, licence, publisher), new Uri($"https://huggingface.co/{repo}/resolve/main/{file}"), sha256, file);

    public static readonly LocalModel Qwen35_2B = Model("Qwen3.5 2B (Q4_K_M)", "Apache-2.0", "Qwen, via unsloth on Hugging Face",
        "unsloth/Qwen3.5-2B-GGUF", "Qwen3.5-2B-Q4_K_M.gguf", 1_280_835_840, "aaf42c8b7c3cab2bf3d69c355048d4a0ee9973d48f16c731c0520ee914699223");

    public static readonly LocalModel SmolLm3 = Model("SmolLM3 3B (Q4_K_M)", "Apache-2.0", "Hugging Face, via ggml-org",
        "ggml-org/SmolLM3-3B-GGUF", "SmolLM3-Q4_K_M.gguf", 1_915_305_312, "8334b850b7bd46238c16b0c550df2138f0889bf433809008cc17a8b05761863e");

    public static readonly LocalModel Granite41 = Model("Granite 4.1 3B (Q4_K_M)", "Apache-2.0", "IBM on Hugging Face",
        "ibm-granite/granite-4.1-3b-GGUF", "granite-4.1-3b-Q4_K_M.gguf", 2_099_501_664, "662b0626cd58f443baea23559b469df6576a81d349649c59413b36a9fb32eb29");

    public static readonly LocalModel Ministral3 = Model("Ministral 3 3B (Q4_K_M)", "Apache-2.0", "Mistral AI on Hugging Face",
        "mistralai/Ministral-3-3B-Instruct-2512-GGUF", "Ministral-3-3B-Instruct-2512-Q4_K_M.gguf", 2_147_023_008, "9ed150d4367e68df0ac8e1540f6ddc65b42d0ee26378329d1ecbca60f93fc5f8");

    public static readonly LocalModel Qwen35_4B = Model("Qwen3.5 4B (IQ4_XS)", "Apache-2.0", "Qwen, via unsloth on Hugging Face",
        "unsloth/Qwen3.5-4B-GGUF", "Qwen3.5-4B-IQ4_XS.gguf", 2_477_053_088, "658a9e7e406deb06d0179755e3c14f6a82915a4be4962a2f92a64d948d2e572f");

    /// <summary>The model this release offers (D61), chosen by S1.</summary>
    public static LocalModel Vetted { get; } = Qwen35_4B;
}

/// <summary>
/// The model on this device: downloaded from its publisher into the companion's folder (D62), its SHA-256 checked as it
/// arrives (D61); kept only when it matches, under its own name, so a half-written or wrong file is never run.
/// </summary>
public sealed class LocalModelStore(string folder, LocalModel model, HttpMessageHandler? handler = null)
{
    /// <summary>Spare room asked for beyond the file, so the device is not filled to the last byte.</summary>
    const long Spare = 512L * 1024 * 1024;

    public string Path => System.IO.Path.Combine(folder, model.FileName);

    string Partial => Path + ".part";

    /// <summary>Downloaded and checked: a kept file is one whose hash matched; its size is read again here.</summary>
    public bool Downloaded => File.Exists(Path) && new FileInfo(Path).Length == model.Info.Bytes;

    public async Task<LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel)
    {
        Directory.CreateDirectory(folder);
        if (Downloaded)
            return LocalDownload.Done;
        try
        {
            if (new DriveInfo(System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(folder))!).AvailableFreeSpace < model.Info.Bytes + Spare)
                return LocalDownload.NoRoom;
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            // the drive cannot be asked (some phones): the write fails instead if there is no room
        }
        using var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        http.Timeout = Timeout.InfiniteTimeSpan;
        try
        {
            using var reply = await http.GetAsync(model.Address, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
            if (!reply.IsSuccessStatusCode)
                return LocalDownload.Failed;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long written = 0;
            await using (var source = await reply.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false))
            await using (var target = new FileStream(Partial, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, useAsync: true))
            {
                var buffer = new byte[1 << 20];
                int read;
                while ((read = await source.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                    written += read;
                    if (written > model.Info.Bytes)
                        break; // longer than pinned: it cannot match
                    progress.Report((double)written / model.Info.Bytes);
                }
            }
            if (written != model.Info.Bytes || !Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(model.Sha256, StringComparison.Ordinal))
            {
                DeletePartial();
                return LocalDownload.HashMismatch;
            }
            File.Move(Partial, Path, overwrite: true);
            return LocalDownload.Done;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            DeletePartial();
            return LocalDownload.Cancelled;
        }
        catch (Exception e) when (e is HttpRequestException or IOException)
        {
            DeletePartial();
            return LocalDownload.Failed;
        }
    }

    public void Remove()
    {
        DeletePartial();
        try
        {
            File.Delete(Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // held by an engine that has not ended yet: the next start finds it and the person can remove it again
        }
    }

    void DeletePartial()
    {
        try
        {
            File.Delete(Partial);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // left for the next attempt, which overwrites it
        }
    }
}

/// <summary>
/// BR6's setup for a head (ADR-0032): the vetted model, the device's memory against D60's floor, the engine the build
/// carries. The brain exists only while all three allow it.
/// </summary>
public sealed class LocalBrainSetup : ILocalBrainSetup, IDisposable
{
    /// <summary>
    /// D60's floor, "8 GB or more", as a device reports it: a phone sold with 8 GB reports about 7.3–7.6 GiB to apps,
    /// the rest held by the system, so the floor is 7 GiB of reported memory.
    /// </summary>
    public const long MemoryFloor = 7L * 1024 * 1024 * 1024;

    readonly LocalModel _model;
    readonly LocalModelStore _store;
    readonly ILocalEngine? _engine;
    readonly ICompanionData _data;
    LocalBrain? _brain;

    /// <param name="folder">The companion's user-only folder; the model and the engine's socket go in <c>local</c> under it.</param>
    /// <param name="engine">The engine this build carries; null: none (<see cref="LocalUnavailable.NoEngine"/>).</param>
    /// <param name="totalMemory">The device's memory as it reports it, in bytes.</param>
    public LocalBrainSetup(string folder, ILocalEngine? engine, long totalMemory, ICompanionData data, LocalModel? model = null, HttpMessageHandler? handler = null)
    {
        _model = model ?? LocalModels.Vetted;
        _store = new LocalModelStore(System.IO.Path.Combine(folder, "local"), _model, handler);
        _engine = engine;
        _data = data;
        Why = engine is null ? LocalUnavailable.NoEngine : totalMemory < MemoryFloor ? LocalUnavailable.TooLittleMemory : LocalUnavailable.None;
    }

    public LocalModelInfo Model => _model.Info;

    public LocalUnavailable Why { get; }

    public bool Downloaded => _store.Downloaded;

    public string ModelPath => _store.Path;

    public Task<LocalDownload> DownloadAsync(IProgress<double> progress, CancellationToken cancel) => _store.DownloadAsync(progress, cancel);

    public void Remove()
    {
        _brain?.Dispose();
        _brain = null;
        _engine?.Dispose(); // the engine holds the file open
        _store.Remove();
    }

    public IBrain? Brain
    {
        get
        {
            if (Why != LocalUnavailable.None || !Downloaded || _engine is null)
                return null;
            return _brain ??= new LocalBrain(_engine, _store.Path, _data);
        }
    }

    public void Dispose()
    {
        _brain?.Dispose();
        _engine?.Dispose();
    }
}
