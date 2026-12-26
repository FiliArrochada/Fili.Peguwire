using Fili.Peguwire.Common;
using Fili.Peguwire.Voice;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>The stand-in microphone these tests and others use, kept apart so the GUI-side tests compile it too.</summary>
public sealed partial class VoiceTests
{
    /// <summary>A stand-in microphone: answers each listen with the next word it is given, then nothing until cancelled.</summary>
    internal sealed class FakeEar(string language) : ISpeechIn
    {
        readonly Queue<string> _hears = new();
        readonly List<string> _installed = [language];

        /// <summary>The languages the system could download for it.</summary>
        public string[] Downloadable { get; init; } = [];

        /// <summary>What a download comes to; Done installs the language.</summary>
        public SpeechDownload Download { get; set; } = SpeechDownload.Done;

        /// <summary>The languages a download was asked for, in order.</summary>
        public List<string> Asked { get; } = [];

        /// <summary>The model Peguwire itself downloads for it, if any.</summary>
        public ISpeechModel? Model { get; init; }

        /// <summary>False: too heavy to run for as long as a turn does.</summary>
        public bool WatchesStop { get; init; } = true;

        public bool CanWatchStop(string l) => WatchesStop;

        public bool CanDownload(string l) => VoiceMatch.Pick(Downloadable, l) is not null;

        /// <summary>Set: a download stays in progress until it completes.</summary>
        public TaskCompletionSource? Downloading { get; set; }

        public async Task<SpeechDownload> DownloadAsync(string l, CancellationToken cancel)
        {
            Asked.Add(l);
            if (Downloading is { } holding)
                await holding.Task;
            if (Download == SpeechDownload.Done)
                _installed.Add(l);
            return Download;
        }

        public List<TimeSpan> Windows { get; } = [];
        public bool Refuse { get; init; }
        public TaskCompletionSource Drained { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IEnumerable<string> Hears { set { lock (_hears) foreach (var w in value) _hears.Enqueue(w); } }
        public void Reset(IEnumerable<string> words) { Drained = new(TaskCreationOptions.RunContinuationsAsynchronously); Hears = words; }
        public string Engine => "fake";
        public bool Refused { get; private set; }
        public bool CanListen(string l) => VoiceMatch.Pick(_installed, l) is not null;

        /// <summary>What has been said so far in a listen nothing ended yet: given when the person lets go.</summary>
        public string? SaidSoFar { get; set; }

        public async Task<string?> ListenAsync(IReadOnlyList<string> choices, string l, TimeSpan window, CancellationToken cancel, CancellationToken finish = default)
        {
            Windows.Add(window);
            Refused = Refuse;
            if (Refuse)
                return null;
            lock (_hears)
                if (_hears.TryDequeue(out var word))
                    return choices.Contains(word) ? word : null;
            Drained.TrySetResult();
            using var both = CancellationTokenSource.CreateLinkedTokenSource(cancel, finish);
            try
            {
                await Task.Delay(Timeout.Infinite, both.Token);
            }
            catch (OperationCanceledException)
            {
            }
            return !cancel.IsCancellationRequested && finish.IsCancellationRequested && SaidSoFar is { } said && choices.Contains(said) ? said : null;
        }
    }
}
