# Voice platforms: STT and TTS by platform and language (corrected, 2026-12-05)

Four languages only: English (en), European Portuguese (pt-PT, never pt-BR), Spanish of Spain
(es-ES), French of France (fr-FR). Owner constraints: no local AI model by default, cloud only with
the person's consent, "numbers and ids only" in anything the app reports, closed-source app (no GPL
code linked in; a separate process or an OS service is fine; LGPL natives loaded as separate
libraries are fine).

## Method

- Date of every check: **2026-12-05**. Pages read with a web fetch; GitHub read with `gh api` (GET
  only: repository licence fields, READMEs, release asset lists). Nothing installed, downloaded to
  disk or run.
- A cell is **verified** only where a page fetched today says it; its URL is in the source column.
  Where a cell rests on a reasonable reading of an official page rather than a sentence in it, the
  cell says **(inference)** and why. A cell nothing confirmed says **unverified** and why.
- Language cells: `y` = supported, `n` = not supported, `partial` = supported with a stated limit.
  pt-PT and pt-BR are kept apart everywhere; "Portuguese" with no country is never counted as pt-PT.
- "Needs a local model" means the app itself would have to ship or download a speech model file
  (the owner's constraint). An OS-managed language pack the person installs through the system is
  **not** counted as a local model here, but it is noted.
- `spot_check` was filled where a test machine could check it (Windows Server 2025 VM, Debian 13 VM,
  BlueStacks Android 7.1, 2026-12-05), reading installed voices and package lists only; `not run`
  elsewhere (no Mac, no iPhone, no real Android phone).

## Could not read

- **Windows per-language speech packs.** Microsoft's list of which languages have a Speech
  (recognition) and TextToSpeech Feature on Demand is a spreadsheet
  (`Windows-10-1809-FOD-to-LP-Mapping-Table.xlsx`) that was not opened (it would have to be
  downloaded and parsed). So WinRT and SAPI recognition per language stays unverified, apart from
  fr-FR, which Microsoft uses as its sample package name.
- **Windows Speech Recognition (the old desktop recogniser) language list:** no official page
  found (search returned only Windows 7-era answers).
- **Windows Server and speech:** no Microsoft page found that says whether WinRT speech,
  OneCore voices or the Speech/TTS Features on Demand install or work on Windows Server
  (Desktop Experience or Core). Only "all Windows language packs are available for Windows Server"
  was found.
- **Microsoft Speech Platform 11 licence terms:** the two supplement licence files (RTF) were
  listed but not opened.
- **Android per-language support:** Android's pages leave languages to whichever recognition
  service or TTS engine the phone has; Google's own list for "Speech Services by Google"
  (online and offline packs) was not found. Added-in API levels were not shown in the fetched text.
- **Chrome's on-device (processLocally) language list:** not found. Chrome's default (server)
  recogniser: no Google page found saying where audio goes (MDN says only "depending on the
  browser").
- **Chrome desktop's built-in "Google" speechSynthesis voices** (whether remote, which locales):
  not read.
- **Apple:** no per-locale list for `SFSpeechRecognizer`, `SpeechTranscriber` or
  `AVSpeechSynthesizer` in the developer JSON; Apple says to query `supportedLocales` at run time.
  The feature-availability pages (Dictation, On-Device Dictation, VoiceOver) were used instead,
  marked as inference.
- **OpenAI:** the speech-to-text guide does not name Portuguese or retention; pricing and data
  terms not read. Azure and Google Cloud pricing and retention terms not read.
- **NVIDIA NeMo Portuguese model in sherpa-onnx** (`stt_pt_fastconformer_hybrid_large_pc`): which
  Portuguese it was trained on was not checked.
- **Piper voice cards** other than pt_PT `tugão` (the es, fr, en cards and pt_PT `miro`, `dii`)
  were not read.

Legend: `y` / `n` / `partial`; "free" = no per-use fee.

## Windows desktop

| engine | STT/TTS | en | pt-PT | es | fr | needs network | data leaves device | cost | licence or terms | source URL | spot_check |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Windows.Media.SpeechRecognition, local constraints (word list, SRGS grammar, voice commands) | STT (commands, not free dictation) | unverified (needs the en Speech pack; per-language list not read) | unverified (same; whether Windows offers a pt-PT Speech pack not confirmed) | unverified (same) | y (Microsoft's sample Speech pack is `Language.Speech~~~fr-FR`) | n once the OS Speech pack is installed (the pack is an OS download, not app-shipped) | n | free (OS) | OS API; Speech pack is a Windows Feature on Demand (depends on the TextToSpeech pack) | https://learn.microsoft.com/en-us/windows/apps/design/input/speech-recognition ; https://learn.microsoft.com/en-us/windows-hardware/manufacture/desktop/features-on-demand-language-fod | Windows Server 2025 VM (Evaluation, en-US image, build 26100), 2026-12-05: OS feature catalogue offers `Language.Speech` en-US (installed) and pt-BR, **no pt-PT Speech pack at all**; OneCore recogniser en-US only |
| Windows.Media.SpeechRecognition, predefined dictation / web-search grammar | STT (free dictation, up to 10 s per utterance) | unverified (runtime list `SupportedTopicLanguages`) | unverified (same) | unverified (same) | unverified (same) | y ("performed by a remote web service") | **y** (audio to Microsoft) | free (OS) | needs the person's "Online speech recognition" privacy setting on | https://learn.microsoft.com/en-us/windows/apps/design/input/speech-recognition ; https://learn.microsoft.com/en-us/uwp/api/windows.media.speechrecognition.speechrecognizer.supportedtopiclanguages | not run |
| System.Speech recogniser (SAPI, in-process `SpeechRecognitionEngine`) | STT | unverified (only recognisers listed by `InstalledRecognizers()`) | unverified (same) | unverified (same) | unverified (same) | n | n | free | `System.Speech` NuGet package (Windows only); engine is the OS's | https://learn.microsoft.com/en-us/dotnet/api/system.speech.recognition.speechrecognitionengine | not run |
| Microsoft Speech Platform 11 runtime languages (legacy, `Microsoft.Speech`) | STT + TTS | y (SR en-US, en-GB; TTS ZiraPro, Helen, Hazel) | **y** (`MSSpeech_SR_pt-PT_TELE`, `MSSpeech_TTS_pt-PT_Helia`) | y (SR es-ES; TTS Helena) | y (SR fr-FR; TTS Hortense) | n (local runtime + MSI language files) | n | free download | supplement licences not read (unverified); listed OS: Vista, 7, Server 2008/R2 only; "TELE" in the SR names suggests telephony-tuned grammar recognisers (inference) | https://www.microsoft.com/en-us/download/details.aspx?id=27224 | not run |
| Voice access (Windows 11 user feature) | STT (user's own control of the PC; not an app API) | y (US, UK, India, NZ, Canada, Australia) | n (no Portuguese listed) | y (Spain, Mexico) | y (France, Canada) | only for set-up; then on-device | n after set-up ("on-device speech recognition") | free | OS terms | https://support.microsoft.com/en-us/accessibility/windows/voice-access/set-up-voice-access | not run |
| Windows standard voices (Narrator's; used by Windows.Media.SpeechSynthesis and SAPI) | TTS | y (en-US David, Mark, Zira; en-GB George, Hazel, Susan) | **y** (Helia, female only) | y (Pablo, Helena, Laura) | y (Paul, Hortence, Julie) | n (TextToSpeech language pack, OS download) | n | free (OS) | OS voices, used through the OS API only. That both APIs see exactly this set: unverified | https://support.microsoft.com/en-us/windows/appendix-a-supported-languages-and-voices-4486e345-7730-53da-fcfe-55cc64300f01 | Windows Server 2025 VM (Evaluation, en-US image, build 26100), 2026-12-05: en-US David, Mark, Zira present; `Language.TextToSpeech` pt-PT offered (not installed), so Helia is one optional feature away |
| Narrator natural voices | TTS (Narrator; app access unverified) | y (US Guy, Jenny, Aria; UK Ryan, Sonia) | n (inference: listed only as "Portuguese", voices Antonio and Francisca, which Azure lists as `pt-BR-AntonioNeural`, `pt-BR-FranciscaNeural`) | y (Alvaro, Elvira) | y (Henri, Denise) | n after download (unverified) | n (unverified) | free | OS terms; no app API documented in what was read | same as above; https://learn.microsoft.com/en-us/azure/ai-services/speech-service/language-support?tabs=tts | not run |

## Windows Server

| engine | STT/TTS | en | pt-PT | es | fr | needs network | data leaves device | cost | licence or terms | source URL | spot_check |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Windows language packs on Server | (prerequisite) | y | y (pt-PT pack exists; "all Windows language packs are available for Windows Server") | y | y | n | n | in Server licence | OS EULA | https://learn.microsoft.com/en-us/windows-hardware/manufacture/desktop/available-language-packs-for-windows | not run |
| WinRT speech / OneCore voices / Speech and TTS Features on Demand on Server | STT + TTS | unverified (no page on Server support) | unverified (same) | unverified (same) | unverified (same) | unverified | unverified | in Server licence | OS EULA | none found | Windows Server 2025 VM (Evaluation, en-US image, build 26100), 2026-12-05: OneCore voices David, Mark, Zira and recogniser `MS-1033-110-WINMO-DNN` present, so they do exist on Server; FoD list: Speech en-US, pt-BR (no pt-PT); TextToSpeech en-US, pt-BR, pt-PT |
| SAPI / System.Speech | STT + TTS | unverified (depends on installed recognisers and voices, not documented for Server) | unverified (same) | unverified (same) | unverified (same) | n | n | in Server licence | OS EULA | https://learn.microsoft.com/en-us/dotnet/api/system.speech.recognition.speechrecognitionengine | Windows Server 2025 VM (Evaluation, en-US image, build 26100), 2026-12-05: SAPI voices David, Zira (en-US); recogniser `MS-1033-80-DESK` (en-US) only |
| Microsoft Speech Platform 11 | STT + TTS | y | y (SR + Helia) | y | y | n | n | free download | supplement licences not read; listed only for Server 2008/R2 (newer Server unverified) | https://www.microsoft.com/en-us/download/details.aspx?id=27224 | not run |
| Cross-platform engines (see below) | both | see below | see below | see below | see below | n after model download | n | free | see below (each needs a local model) | see below | not run |

## Linux desktop

| engine | STT/TTS | en | pt-PT | es | fr | needs network | data leaves device | cost | licence or terms | source URL | spot_check |
|---|---|---|---|---|---|---|---|---|---|---|---|
| speech-dispatcher (front end to installed engines) | TTS | engine-dependent | engine-dependent | engine-dependent | engine-dependent | n (with local engines) | n (with local engines) | free | server GPLv2; C client library LGPL-2.1-or-later, talks to the server over a socket ("GPL licensing propagation doesn't apply") | https://github.com/brailcom/speechd (README, Licensing) | Linux VM (Debian 13, Xfce), 2026-12-05: not installed by default; Debian main offers 0.12.0 |
| espeak-ng (usually behind speech-dispatcher, or its own process) | TTS | y (`en` British, `en-us` American) | **y** (`pt` = Portugal; `pt-br` separate) | y (`es` = Spain) | y (`fr` = France) | n | n | free | GPL-3.0: use as a separate process or through speech-dispatcher, never linked | https://raw.githubusercontent.com/espeak-ng/espeak-ng/master/docs/languages.md ; `gh api repos/espeak-ng/espeak-ng` | Linux VM (Debian 13, Xfce), 2026-12-05: not installed by default; Debian main offers 1.52.0, and its `espeak-ng-data` package holds `lang/roa/pt` and `pt-BR` (package listing read, nothing installed) |
| Piper (piper1-gpl), separate process (CLI or its HTTP API) | TTS | y (en_US, en_GB) | **y** (pt_PT `tugão` medium: CC0 per its card; also `miro` high, `dii` high, seen as sherpa-onnx packages) | y (es_ES) | y (fr_FR) | n after the voice is downloaded | n | free | engine GPL-3.0 and embeds espeak-ng: separate process only; each voice has its own card. **Needs a local voice model** (~65 MB medium, ~21 MB int8) | https://raw.githubusercontent.com/OHF-Voice/piper1-gpl/main/docs/VOICES.md ; https://huggingface.co/rhasspy/piper-voices/raw/main/pt/pt_PT/tug%C3%A3o/medium/MODEL_CARD | Linux VM (Debian 13, Xfce), 2026-12-05: not packaged in Debian main (`piper-tts` absent); the app would have to fetch it |
| No system STT service | STT | n | n | n | n | - | - | - | no Linux speech-to-text API found in any source read; use a cross-platform engine (local model) or a cloud path | - | Linux VM (Debian 13, Xfce), 2026-12-05: nothing installed; Debian main has no `vosk-api` |

## Android

| engine | STT/TTS | en | pt-PT | es | fr | needs network | data leaves device | cost | licence or terms | source URL | spot_check |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `SpeechRecognizer.createSpeechRecognizer` (the phone's default service, usually Google's) | STT | unverified (service-dependent; ask with `checkRecognitionSupport`) | unverified (same) | unverified (same) | unverified (same) | usually y: "likely to stream audio to remote servers" | **y** (assume so) | free | the recognition service vendor's terms | https://developer.android.com/reference/android/speech/SpeechRecognizer | BlueStacks (Android 7.1.2), 2026-12-05: no recognition app installed (no Google app); only Google Play services |
| `SpeechRecognizer.createOnDeviceSpeechRecognizer` | STT | unverified (per device; `ERROR_LANGUAGE_UNAVAILABLE` = supported but not downloaded; `triggerModelDownload` asks the system to fetch it) | unverified (same) | unverified (same) | unverified (same) | n once the system's language model is present (the download is the system's, may ask the person) | n (inference from "on-device"; the page does not say it outright) | free | vendor terms; throws if `isOnDeviceRecognitionAvailable` is false. Note: the fetched page marks it "Deprecated in API level 10000" (a preview marker) | https://developer.android.com/reference/android/speech/SpeechRecognizer | BlueStacks (Android 7.1.2), 2026-12-05: not available (API 31+; the emulator is API 25) |
| `TextToSpeech` (pluggable engine, usually Google's) | TTS | unverified (engine-dependent; `isLanguageAvailable`, `getVoices`) | unverified (same) | unverified (same) | unverified (same) | depends on the voice: engines may offer network synthesis (`KEY_FEATURE_NETWORK_SYNTHESIS`) | n for embedded voices; **y** for network voices (filter them out) | free | engine vendor terms | https://developer.android.com/reference/android/speech/tts/TextToSpeech | BlueStacks (Android 7.1.2), 2026-12-05: only engine is Pico (`com.svox.pico`), no default engine or locale set, no Pico voice data found under `/system/tts`; Pico has no Portuguese voice (inference: its published set is en, de, es, fr, it) |

## macOS

| engine | STT/TTS | en | pt-PT | es | fr | needs network | data leaves device | cost | licence or terms | source URL | spot_check |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `SFSpeechRecognizer` | STT | y (on-device too; inference from Dictation + On-Device Dictation lists) | **partial: server only** (inference: pt-PT is a Dictation language but not an On-Device Dictation language) | y (on-device too, inference) | y (on-device too, inference) | y unless `supportsOnDeviceRecognition` for that locale ("for some languages, the recognizer might require an Internet connection") | **y** when server-based | free; per-device daily limits, per-app throttling, plan for 1-minute audio | Apple terms; "don't send passwords, health or financial data" | https://developer.apple.com/tutorials/data/documentation/speech/sfspeechrecognizer.json ; https://www.apple.com/macos/feature-availability/ | not run |
| `SpeechAnalyzer` + `SpeechTranscriber` (macOS 26) | STT | unverified (runtime `supportedLocales`; may need asset download via `AssetInventory`) | unverified (same) | unverified (same) | unverified (same) | asset download, then on-device (inference: "not sufficient resources available on-device") | n (inference; not stated) | free | Apple terms | https://developer.apple.com/tutorials/data/documentation/speech/speechanalyzer.json ; https://developer.apple.com/tutorials/data/documentation/speech/speechtranscriber.json | not run |
| `SpeechAnalyzer` + `DictationTranscriber` (macOS 26) | STT | y (inference: same models as on-device dictation) | **n, likely** (inference: "does not support … locales that SFSpeechRecognizer only supports via network access", and pt-PT is not in On-Device Dictation) | y (inference) | y (inference) | asset download, then on-device | n (inference) | free | Apple terms | https://developer.apple.com/tutorials/data/documentation/speech/dictationtranscriber.json | not run |
| `AVSpeechSynthesizer` (system voices) | TTS | y | **y** (pt-PT listed for VoiceOver, Live Speech, Read & Speak; Apple's voice page points to the VoiceOver language list) | y | y | n (unverified; voices may need a system download) | n (unverified) | free | system voices, used through the OS only | https://developer.apple.com/tutorials/data/documentation/avfaudio/avspeechsynthesisvoice.json ; https://www.apple.com/macos/feature-availability/ | not run |

## iOS

| engine | STT/TTS | en | pt-PT | es | fr | needs network | data leaves device | cost | licence or terms | source URL | spot_check |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `SFSpeechRecognizer` | STT | y (on-device too, inference) | **partial: server only** (inference: iOS Dictation lists pt-PT; On-Device and Modeless Dictation does not) | y (on-device too) | y (on-device too) | y unless `supportsOnDeviceRecognition` | **y** when server-based | free; daily limits, 1-minute audio | Apple terms | https://developer.apple.com/tutorials/data/documentation/speech/sfspeechrecognizer.json ; https://www.apple.com/ios/feature-availability/ | not run |
| `SpeechAnalyzer` + `SpeechTranscriber` (iOS 26) | STT | unverified (runtime list) | unverified | unverified | unverified | asset download, then on-device (inference) | n (inference) | free | Apple terms | https://developer.apple.com/tutorials/data/documentation/speech/speechtranscriber.json | not run |
| `SpeechAnalyzer` + `DictationTranscriber` (iOS 26) | STT | y (inference) | **n, likely** (inference, as on macOS) | y (inference) | y (inference) | asset download, then on-device | n (inference) | free | Apple terms | https://developer.apple.com/tutorials/data/documentation/speech/dictationtranscriber.json | not run |
| `AVSpeechSynthesizer` | TTS | y | **y** (pt-PT listed for VoiceOver, Live Speech, Read & Speak) | y | y | n (unverified) | n (unverified) | free | system voices, OS only | https://www.apple.com/ios/feature-availability/ | not run |

## Browser (WebAssembly head)

| engine | STT/TTS | en | pt-PT | es | fr | needs network | data leaves device | cost | licence or terms | source URL | spot_check |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Web Speech `SpeechRecognition`, default | STT | unverified per browser (`lang` set by page) | unverified | unverified | unverified | depends on browser: "your audio might be sent to a server-based recognition service" | **y possible**, and the page cannot tell where | free | browser vendor terms. Support (caniuse): Chrome partial 25+, Safari partial 14.1+, iOS Safari partial 14.5+, Chrome Android partial; Firefox disabled by default; Edge and Opera "not supported" per caniuse | https://developer.mozilla.org/en-US/docs/Web/API/Web_Speech_API/Using_the_Web_Speech_API ; https://caniuse.com/speech-recognition | not run |
| Web Speech `SpeechRecognition` with `processLocally = true` | STT | Chrome: unverified; Edge: y (en-US) | Chrome: unverified; **Edge: y (pt-PT)** | Chrome: unverified; Edge: y (es-ES) | Chrome: unverified; **Edge: n (fr-FR not in its list)** | one language-pack download (`available()`, `install()`), then offline | n ("neither the audio nor the transcribed speech is sent") | free | Chrome and Edge 139+, Firefox 160+ per caniuse; not Safari, not Chrome Android. Edge's local model: Canary/Dev 150+ behind a flag. Fails with `service-not-allowed` when the pack is missing | https://caniuse.com/mdn-api_speechrecognition_processlocally ; https://learn.microsoft.com/en-us/microsoft-edge/web-platform/speech-recognition-api | not run |
| `speechSynthesis` | TTS | OS / browser voices | OS voices (pt-PT where the OS has one, see the OS rows) | OS voices | OS voices | n for `localService = true` voices | n for local voices; **y** for voices with `localService = false` (remote) | free | voice vendor terms; filter on `localService` | https://developer.mozilla.org/en-US/docs/Web/API/SpeechSynthesisVoice/localService | not run |
| whisper.cpp in WASM | STT | y | **partial** (one "portuguese" language, no pt-PT/pt-BR split) | y | y | n after model download | n | free | MIT (code and OpenAI's weights). **Needs a local model** (tiny 75 MiB to large 2.9 GiB) | https://raw.githubusercontent.com/ggml-org/whisper.cpp/master/README.md ; openai/whisper `tokenizer.py` | not run |
| sherpa-onnx WASM (STT, TTS, VAD) | both | y | TTS: **y** (Piper pt_PT voices); STT: partial (Whisper "portuguese"; NeMo `pt` model, variant unverified) | y | y | n after model download | n | free | Apache-2.0 engine; Piper voices need a phonemiser (the WASM demo uses piper-phonemize, built on espeak-ng = GPL-3.0: licence impact for a closed app unverified). **Needs a local model** | `gh api repos/k2-fsa/sherpa-onnx` (licence, release assets) ; https://github.com/k2-fsa/sherpa-onnx/blob/master/wasm/tts/assets/README.md | not run |
| Silero VAD (ONNX) | VAD only | n/a | n/a | n/a | n/a | n | n | free | MIT (GitHub licence field); ~2 MB; README badge says CC BY-NC 4.0 but body and LICENSE say MIT | https://raw.githubusercontent.com/snakers4/silero-vad/master/README.md | not run |

## Cross-platform engines

All of these run on the device and **all need a local model**, which the owner cannot provide by
default: they are an opt-in for the person who wants offline voice, never the default.

| engine | role | licence | pt-PT | size (model) | runs on | note |
|---|---|---|---|---|---|---|
| Vosk | STT | engine Apache-2.0 (GitHub) | **unclear**: listed under "Portuguese/Brazilian Portuguese", no pt-PT model named; `small-pt-0.3` (31 MB, Apache 2.0), `pt-fb-v0.1.1` (1.6 GB, **GPLv3**) | en small 40 MB; es small 39 MB; fr small 41 MB (Apache 2.0); some models AGPL or CC-BY-NC-SA | desktop, Android, iOS (per its README) | model licences differ per model: pick Apache ones only |
| whisper.cpp | STT | MIT (code); OpenAI Whisper weights MIT | **partial**: one "portuguese", no variant | tiny 75 MiB, base 142 MiB, small 466 MiB, medium 1.5 GiB, large 2.9 GiB | Windows, Linux, macOS, Android, iOS, WASM | quality on pt-PT not measured |
| sherpa-onnx | STT + TTS + VAD | Apache-2.0 | TTS **y**: Piper `pt_PT-tugao-medium`, `pt_PT-miro-high`, `pt_PT-dii-high` (about 67 MB each, 21 MB int8); STT partial (Whisper; NeMo `stt_pt` 433 MB / 103 MB int8, variant unverified) | per model | Windows, Linux, macOS, Android, iOS, WASM | Piper voices need an espeak-ng phonemiser (GPL-3.0): check how it is linked before shipping |
| Piper (piper1-gpl) | TTS | **GPL-3.0** (embeds espeak-ng) | **y** (pt_PT `tugão` medium, CC0 per its card, fine-tuned from en hifi_tts_92) | ~65 MB per medium voice | desktop; separate process (CLI, HTTP API) | the older `rhasspy/piper` was MIT but is archived and still used espeak-ng |
| Kokoro-82M | TTS | Apache-2.0 weights | **n** (pt-br only) | 82M parameters (~100 MB int8 package in sherpa-onnx) | via sherpa-onnx | no pt-PT: drop for this product |

## Cloud paths (opt-in only, never a default)

| engine | STT/TTS | en | pt-PT | es | fr | needs network | data leaves device | cost | licence or terms | source URL | spot_check |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Azure AI Speech | both | y | **y**: STT real-time and batch; TTS `pt-PT-RaquelNeural`, `pt-PT-DuarteNeural`, `pt-PT-FernandaNeural`, HD `pt-PT-Rui` | y | y | y | **y** (audio and text) | metered (not read) | Microsoft terms (not read) | https://learn.microsoft.com/en-us/azure/ai-services/speech-service/language-support?tabs=stt | not run |
| Google Cloud STT / TTS | both | y | **y**: STT `chirp_3` (eu), `chirp_2`, `long`/`short` (global); TTS `pt-PT-Standard-E/F`, `pt-PT-Wavenet-E/F` | y | y | y | **y** | metered (not read) | Google terms (not read) | https://docs.cloud.google.com/speech-to-text/docs/speech-to-text-supported-languages ; https://docs.cloud.google.com/text-to-speech/docs/list-voices-and-types | not run |
| OpenAI transcription / TTS | both | y | partial (Whisper has one Portuguese; page names no pt-PT) | y (`es` example) | y (`fr` example) | y | **y** | metered (not read) | OpenAI terms (not read); `whisper-1` and `gpt-4o-transcribe` deprecated, shut down 2027-02-26 | https://developers.openai.com/api/docs/guides/speech-to-text | not run |
| OS / browser cloud recognisers (Windows dictation grammar, Android default, Apple server, browser default) | STT | see above | see above | see above | see above | y | **y** | free to the person | vendor terms | see platform rows | not run |

## Cloud paths against Peguwire's data rules

| path | issue | safe default |
|---|---|---|
| Browser `SpeechRecognition` default | audio may go to the browser vendor and the page cannot tell | off; only `processLocally = true`, and a missing pack reads as "unavailable" |
| Android default recogniser | documented as likely streaming audio remotely | use `createOnDeviceSpeechRecognizer` when available; never fall back silently |
| Apple `SFSpeechRecognizer` without on-device | server recognition; **this is every pt-PT case** | set `requiresOnDeviceRecognition`; pt-PT then reads as unavailable unless the person opts into cloud |
| Windows dictation grammar | remote web service, needs the Online speech recognition setting | local constraints for commands; dictation only as cloud opt-in |
| Android network TTS voices, browser remote voices | the text spoken goes to a server | use only local voices (embedded / `localService`) |
| Azure / Google / OpenAI | audio and text leave the device; per-use cost; vendor retention | opt-in per computer, off by default; consent text says audio leaves the device; no audio or transcript logged; key in the secret store; never send terminal output to TTS |

Rule kept from the first version: log only counts, durations, engine names and error kinds; never
transcripts, audio or spoken text.

## Licence cautions

- **GPL, separate process only:** espeak-ng (GPL-3.0), Piper piper1-gpl (GPL-3.0), the
  speech-dispatcher server (GPLv2; its client library is LGPL-2.1+ and talks over a socket).
- **Watch the phonemiser:** Piper voices anywhere (sherpa-onnx included) need espeak-ng's
  phonemes; how sherpa-onnx's native and WASM builds link it decides whether a closed app may ship
  it. Not settled here.
- **Model licences differ from engine licences:** Vosk models range from Apache 2.0 to GPLv3,
  AGPL and CC-BY-NC-SA; Piper voices each have a card (pt_PT `tugão`: CC0, base chain
  hifi_tts_92 to check). Only Apache, MIT, CC0 or CC-BY models fit a closed, paid app.
- **Microsoft Speech Platform 11:** supplement licences not read; don't bundle its MSIs until read.
- **OS voices and recognisers** (Windows, Apple, Android): used through the OS only, never copied.

## Summary per platform

Default = what works with no local model and no cloud. A gap means the person must opt into a
local model or the cloud to get that language.

| head | default STT (en / pt-PT / es / fr) | default TTS (en / pt-PT / es / fr) | pt-PT gap | where audio or text leaves the device |
|---|---|---|---|---|
| Windows desktop | WinRT local constraints (commands only) for fr confirmed; en, es, pt-PT unverified. No local free dictation found | Windows standard voices: en, **pt-PT (Helia)**, es, fr | **STT**: no pt-PT Speech pack in the 26100 feature catalogue (seen on Server 2025, inference for the desktop); legacy Speech Platform 11 has one, but only for old Windows and with unread licences); free dictation in any language is cloud | WinRT dictation grammar (**audio**); any cloud opt-in |
| Windows Server | spot check: SAPI and OneCore recognisers installed for en-US only (installed state, not a limit); the feature catalogue has a Speech pack for pt-BR and **none for pt-PT** | spot check: en-US voices installed; pt-PT TextToSpeech (Helia) offered as an optional feature | **STT**: no pt-PT Speech pack offered in the build 26100 feature catalogue on an en-US Server 2025 Evaluation image (not checked against Microsoft's published list or a Windows 11 desktop); TTS one optional feature away | cloud opt-in |
| Linux desktop | none (no system STT) | speech-dispatcher with espeak-ng: en, **pt-PT (`pt`)**, es, fr (robotic, but local; Piper as opt-in model). Not installed by default on Debian 13: one package install (spot check) | **STT**: none without a local model or cloud | cloud opt-in |
| Android | `createOnDeviceSpeechRecognizer` where present; languages per phone, unverified | `TextToSpeech` embedded voices; languages per engine, unverified | **unverified both ways**; check at run time with `checkRecognitionSupport` and `isLanguageAvailable`; Google's offline pt-PT not confirmed. Spot check: an Android 7.1 emulator's engines only (Pico, no Portuguese; no recogniser); no locale check on a real phone | default recogniser (**audio**, documented as likely); network TTS voices (**text**) |
| Browser | `processLocally`: Edge en, **pt-PT**, es (no fr; Canary/Dev only); Chrome 139+ languages unverified; none on Safari or Chrome Android | `speechSynthesis` local voices = the OS's | **STT**: only Edge's preview confirms pt-PT; elsewhere cloud or a WASM model | default `SpeechRecognition` (**audio**, server-based in some browsers); remote voices (**text**) |
| macOS (later) | `SFSpeechRecognizer` on-device / `DictationTranscriber`: en, es, fr | `AVSpeechSynthesizer`: en, **pt-PT**, es, fr | **STT**: pt-PT is server-only (inference from Apple's on-device dictation list) | `SFSpeechRecognizer` for pt-PT (**audio** to Apple) |
| iOS (later) | as macOS: en, es, fr on-device | `AVSpeechSynthesizer`: en, **pt-PT**, es, fr | **STT**: pt-PT server-only (same inference) | as macOS |

Net: **TTS in pt-PT is covered by the OS on Windows (Helia), Linux (espeak-ng), macOS and iOS**,
one optional feature away on Windows Server, and per engine on Android (an Android 7.1
emulator had only Pico, which has no Portuguese). On Linux espeak-ng is a package the person
installs, not a default. **STT in pt-PT has no confirmed local, no-model
default on any head** except Edge's preview, and the one Windows feature catalogue checked offered
no pt-PT Speech pack to install (Server 2025 VM; the desktop not checked); everywhere else pt-PT speech input means the
person's opt-in to a cloud service or to a local model (whisper.cpp or sherpa-onnx; Vosk's
Portuguese is unclear).
