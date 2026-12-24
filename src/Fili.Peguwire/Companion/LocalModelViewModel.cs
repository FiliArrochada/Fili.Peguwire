using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Companion.Brains;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Companion;

/// <summary>
/// BR6's model on this device (ADR-0032): its name, size, licence and source before anything is downloaded
/// (D53, D61–D63), why this device cannot run it, the download only on the person's button and kept only if its
/// SHA-256 matches, and removal. What it tells the person goes through <paramref name="message"/>, the panel's one
/// line; <paramref name="changed"/> is called whenever the model arrives or goes, so the panel offers its brains again.
/// </summary>
/// <param name="busy">A turn is running: the model is not removed under it.</param>
public sealed partial class LocalModelViewModel(ILocalBrainSetup local, Func<bool> busy, Action<string> message, Action changed) : ObservableObject
{
    static string Gb(long bytes) => (bytes / 1e9).ToString("0.0", CultureInfo.CurrentCulture);

    /// <summary>The model, its size, licence and source (D61–D63), shown before anything is downloaded.</summary>
    public string About => Fmt(Tr.Companion_LocalAbout, local.Model.Name, Gb(local.Model.Bytes), local.Model.Licence, local.Model.Publisher);

    public string DownloadText => Fmt(Tr.Companion_LocalDownload, Gb(local.Model.Bytes));

    /// <summary>Why this device cannot run BR6, or null when it can.</summary>
    public string? UnavailableText => local.Why switch
    {
        LocalUnavailable.TooLittleMemory => Tr.Companion_LocalNoMemory,
        LocalUnavailable.NoEngine => Tr.Companion_LocalNoEngine,
        _ => null,
    };

    public bool UnavailableShown => UnavailableText is not null;

    public bool CanDownload => local is { Why: LocalUnavailable.None, Downloaded: false } && !Downloading;

    public bool Downloaded => local.Downloaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownload), nameof(ProgressText))]
    private bool _downloading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    private double _progress;

    public string ProgressText => Fmt(Tr.Companion_LocalDownloading, (int)(Progress * 100));

    CancellationTokenSource? _cancel;

    /// <summary>The person downloads the model (D53: only on their button). Kept only if its SHA-256 matches (D61).</summary>
    [RelayCommand]
    public async Task DownloadAsync()
    {
        if (local.Why != LocalUnavailable.None || Downloading)
            return;
        using var cancel = new CancellationTokenSource();
        _cancel = cancel;
        Progress = 0;
        Downloading = true;
        try
        {
            var outcome = await local.DownloadAsync(new Progress<double>(p => Progress = p), cancel.Token).ConfigureAwait(true);
            message(outcome switch
            {
                LocalDownload.Done => Tr.Companion_LocalReady,
                LocalDownload.HashMismatch => Tr.Companion_LocalHashMismatch,
                LocalDownload.Cancelled => Tr.Companion_LocalCancelled,
                LocalDownload.NoRoom => Fmt(Tr.Companion_LocalNoRoom, Gb(local.Model.Bytes)),
                _ => Tr.Companion_LocalFailed,
            });
        }
        finally
        {
            _cancel = null;
            Downloading = false;
            Changed();
        }
    }

    [RelayCommand]
    public void Cancel() => _cancel?.Cancel();

    /// <summary>The person removes the model (D53): the file is deleted and the engine ended. Refused while a turn runs.</summary>
    [RelayCommand]
    public void Remove()
    {
        if (busy())
        {
            message(Tr.Companion_Busy);
            return;
        }
        local.Remove();
        Changed();
        message(Tr.Companion_LocalRemoved);
    }

    void Changed()
    {
        changed();
        OnPropertyChanged(nameof(CanDownload));
        OnPropertyChanged(nameof(Downloaded));
    }
}
