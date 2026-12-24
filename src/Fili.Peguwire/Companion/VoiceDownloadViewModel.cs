using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fili.Peguwire.Common;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Voice;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Companion;

/// <summary>
/// Getting the voice the microphone needs: offered only when a press found the app's language missing and it can be
/// had, never done unasked (owner, 2026-12-09). Peguwire downloads its own speech model where the head has one (D75:
/// its size said first, progress shown, cancellable, kept only if its hash matches, removable); otherwise the system
/// is asked for the language. How it ends is said in the conversation through <paramref name="say"/>; a removal
/// through <paramref name="message"/>, the panel's one line.
/// </summary>
/// <param name="listener">The microphone, or null where the head has none; read each time, as the head may set it late.</param>
public sealed partial class VoiceDownloadViewModel(Func<Listener?> listener, Action<string> say, Action<string> message) : ObservableObject
{
    internal static string Mb(long bytes) => (bytes / 1e6).ToString("0", CultureInfo.CurrentCulture);

    static string Gb(long bytes) => (bytes / 1e9).ToString("0.0", CultureInfo.CurrentCulture);

    /// <summary>The device's system, or Peguwire, can get the app's language for its recogniser: the panel offers it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DownloadText))]
    private bool _offered;

    /// <summary>The offer's button: a model Peguwire itself downloads says its size.</summary>
    public string DownloadText => listener()?.Model is { Info: var m } ? Fmt(Tr.Voice_ModelDownload, Mb(m.Bytes)) : Tr.Voice_Download;

    /// <summary>Peguwire itself is downloading the speech model (D75): the panel shows how far, and can cancel.</summary>
    [ObservableProperty] private bool _modelDownloading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModelProgressText))]
    private double _modelProgress;

    public string ModelProgressText => Fmt(Tr.Companion_LocalDownloading, (int)(ModelProgress * 100));

    /// <summary>The speech model is on this device: the companion's settings offer to remove it.</summary>
    public bool ModelDownloaded => listener()?.Model is { Downloaded: true };

    /// <summary>A download is under way, Peguwire's or the system's.</summary>
    [ObservableProperty] private bool _downloading;

    /// <summary>The language the offer was made in: the one downloaded, whatever the app's language is by then.</summary>
    string? _language;

    CancellationTokenSource? _modelCancel;

    /// <summary>A press found <paramref name="language"/> missing and it can be had: the panel offers it.</summary>
    public void Offer(string language)
    {
        _language = language;
        Offered = true;
    }

    /// <summary>The microphone was set or changed: what it offers may differ.</summary>
    public void ListenerChanged()
    {
        OnPropertyChanged(nameof(ModelDownloaded));
        OnPropertyChanged(nameof(DownloadText));
    }

    [RelayCommand]
    public void CancelModel() => _modelCancel?.Cancel();

    /// <summary>The person removes the speech model; a press listening with it ends first.</summary>
    [RelayCommand]
    public void RemoveModel()
    {
        if (listener() is not { Model: { Downloaded: true } model } current)
            return;
        current.CancelPress();
        model.Remove();
        OnPropertyChanged(nameof(ModelDownloaded));
        message(model.Downloaded ? Tr.Voice_ModelNotRemoved : Tr.Voice_ModelRemoved);
    }

    /// <summary>
    /// The person took the offer: Peguwire downloads its speech model where the head has one (D75), otherwise the
    /// system is asked to download the language for its own recogniser. Said when it is ready, put off or refused.
    /// </summary>
    [RelayCommand]
    public async Task DownloadAsync()
    {
        if (listener() is not { } current || _language is not { } language || Downloading)
            return;
        if (current.Model is { } model)
        {
            await DownloadModelAsync(model);
            return;
        }
        Offered = false;
        Downloading = true;
        say(Tr.Voice_Downloading);
        SpeechDownload result;
        try
        {
            result = await current.DownloadAsync(language, CancellationToken.None);
        }
        finally
        {
            Downloading = false;
        }
        say(result switch
        {
            SpeechDownload.Done => Tr.Voice_Downloaded,
            SpeechDownload.Scheduled => Tr.Voice_DownloadScheduled,
            _ => Tr.Voice_DownloadFailed,
        });
    }

    /// <summary>Peguwire's own download (D75): only on the person's button, kept only if its hash matches. Said as it ends.</summary>
    async Task DownloadModelAsync(ISpeechModel model)
    {
        using var cancel = new CancellationTokenSource();
        _modelCancel = cancel;
        Offered = false;
        ModelProgress = 0;
        Downloading = ModelDownloading = true;
        LocalDownload outcome;
        try
        {
            outcome = await model.DownloadAsync(new Progress<double>(p => ModelProgress = p), cancel.Token).ConfigureAwait(true);
        }
        finally
        {
            _modelCancel = null;
            Downloading = ModelDownloading = false;
            OnPropertyChanged(nameof(ModelDownloaded));
        }
        say(outcome switch
        {
            LocalDownload.Done => Tr.Voice_Downloaded,
            LocalDownload.HashMismatch => Tr.Companion_LocalHashMismatch,
            LocalDownload.Cancelled => Tr.Companion_LocalCancelled,
            LocalDownload.NoRoom => Fmt(Tr.Companion_LocalNoRoom, Gb(model.Info.Bytes)),
            _ => Tr.Companion_LocalFailed,
        });
    }
}
