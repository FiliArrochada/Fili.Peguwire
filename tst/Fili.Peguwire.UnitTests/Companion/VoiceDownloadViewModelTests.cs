using Fili.Peguwire.Common;
using Fili.Peguwire.Companion;
using Fili.Peguwire.Voice;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>Getting the microphone's voice on its own, without the panel.</summary>
public sealed class VoiceDownloadViewModelTests
{
    [Fact]
    public async Task The_language_downloaded_is_the_one_offered_and_nothing_is_asked_before_an_offer()
    {
        var ear = new VoiceTests.FakeEar("xx-XX") { Downloadable = ["pt-PT", "fr-FR"], Download = SpeechDownload.Done };
        var said = new List<string>();
        var voice = new VoiceDownloadViewModel(() => new Listener(() => ear, new Speaker(() => null)), said.Add, _ => { });

        await voice.DownloadAsync(); // nothing offered: nothing asked
        Assert.Empty(ear.Asked);
        Assert.Empty(said);

        voice.Offer("pt-PT");
        Assert.True(voice.Offered);
        await voice.DownloadAsync();
        Assert.Equal(new[] { "pt-PT" }, ear.Asked);
        Assert.Equal(new[] { Tr.Voice_Downloading, Tr.Voice_Downloaded }, said);
        Assert.False(voice.Offered);
        Assert.False(voice.Downloading);
    }

    [Fact]
    public void A_microphone_set_late_says_again_what_it_offers()
    {
        Listener? listener = null;
        var voice = new VoiceDownloadViewModel(() => listener, _ => { }, _ => { });
        var changed = new List<string?>();
        voice.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        listener = new Listener(() => new VoiceTests.FakeEar("xx-XX"), new Speaker(() => null));
        voice.ListenerChanged();
        Assert.Contains(nameof(VoiceDownloadViewModel.ModelDownloaded), changed);
        Assert.Contains(nameof(VoiceDownloadViewModel.DownloadText), changed);
    }
}
