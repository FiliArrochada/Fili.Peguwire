# 18 — Phase 5: voice on the desktop

**Status:** approved by the owner, 2026-12-08: cloud dictation left unbuilt; pt-PT, es and fr speech
added to the Windows test VM; speech-dispatcher and espeak-ng on the Linux VM; spoken output checked
from the audio loopback. Roadmap row 5 ([12](12-roadmap.md)); the design
is [07](07-voice-vision-avatar.md) and ADR-0031. The spike is done (§ Record); the checkpoints are being built.

## What phase 5 meets

Roadmap row 5: spoken alerts (F5), local constrained recognition (F6), the spoken stop (F9), per
language, on Windows and the Linux VM; cloud dictation as an opt-in (D25). Gate: **the desktop voice
cells of 07 § Per language and head pass on Windows and the Linux VM.**

## Riskiest part first

1. **Which Windows speech API sees the voices a person installs.** Windows' language features install
   their voices (Helia, Pablo, Paul…) as *OneCore* voices, which the WinRT
   `Windows.Media.SpeechSynthesis` API lists, while the older SAPI 5 (`System.Speech`) may list only the
   desktop's English voices. The same question holds for recognisers: SAPI's desktop recogniser takes
   grammars (what F6 and F9 need) offline; WinRT's `SpeechRecognizer` takes list constraints offline too
   but may need the *Online speech recognition* setting for some paths. A spike on the **Windows test
   VM**, after adding pt-PT, es and fr speech there: list voices and recognisers through both APIs, speak
   one line per language, recognise a fixed list ("stop", "yes", "no") offline with the network cut, and
   time the stop's recognition. The answer picks the API before any interface is written. The app
   already calls WinRT as COM without a projection (notifications), so either API fits the head.
2. **The app's own speech must not trigger the stop**: recognition paused while speaking, or the
   engine's echo handling; proven in the same spike by speaking "stop" through the speakers'
   loopback while listening.

## Checkpoints

### 5a — The interfaces and output (F5, read-back)

- `ISpeechOut` and `ISpeechIn` in the app (ADR-0031), stand-ins in the base, one implementation per
  head; the phone and page get theirs in phase 6.
- **Spoken alerts (F5):** a setting, off by default; only through the existing alert routing
  (`AgentAlertWatch.Route`), always also a notice in the window; code templates only (the kind and a
  name under FR-30, never an agent's words), in the app's language. No voice for the app's language:
  silence and a notice naming how to add one, never another language's voice.
- **Windows:** the API the spike chose, local voices only. **Linux:** speech-dispatcher, the text on
  `spd-say`'s standard input (never an argument; test: no spoken text in any process's arguments),
  espeak-ng detected, never installed.
- Read-back of a proposal (its exact text, the terminal, whether Enter follows), spoken when speech is
  on, always shown.

### 5b — Input: constrained recognition and the spoken stop (F6, F9)

- **Push to talk only:** the panel's microphone button and a chord; a visible listening indicator, said
  to a screen reader; 15 s window, 5 s after a read-back (provisional); the microphone asked for at the
  first press, a refusal leaving typing and buttons.
- **F6 on Windows** where the app language's recogniser is installed: yes/no and fixed answers (the
  BR5 questions and a proposal's offered answers) as a grammar, offline. **A spoken approval is still
  refused (D36)**: "yes" fills the answer for the dialog's button, never confirms.
- **F9:** "stop" (per language) recognised only while a turn or speech runs, local only; chord and
  button always. On Linux and pt-PT on Windows (no local recogniser): chord and button only, said so.
- Audio never stored or logged; logs hold counts, durations, engine names and error kinds.

### 5c — Acceptance and the record

- The 07 cells, per language, on the Windows test VM (voices and recognisers added there for the test)
  and the Linux VM (speech-dispatcher with espeak-ng added there): spoken alerts heard (captured from the
  audio device's loopback, not by ear), recognition from recorded test phrases played into a virtual
  input where the platform allows, the stop's time (NFR-3: the local side within 100 ms).
- Four languages for every string; every new control named; each test red on a planted bug first.
- The record, the roadmap row, built.md, plan.md, residual risks; an independent review; a git script.

## Record

### Riskiest part 1: the Windows speech API (2026-12-08)

A probe on the Windows test VM, after pt-PT, es and fr speech were added as language features (through
Windows Update; the features install only from a SYSTEM task there, not over a remote shell):

- **Voices.** `System.Speech` (SAPI 5, package 10.0.0) lists **every** voice, the desktop ones and the
  OneCore ones the language features add: David, Zira, Mark (en-US), Helena, Laura, Pablo (es-ES),
  Hortense, Julie, Paul (fr-FR), Helia (pt-PT). WinRT lists the same OneCore voices. Either can speak.
- **Recognisers.** SAPI lists `MS-1033-80-DESK` (en-US), `MS-1036-80-DESK` (fr-FR), `MS-3082-80-DESK`
  (es-ES), and none for pt-PT, as 07 expected. A grammar of the fixed words, fed from a WAV file with
  no network used, recognised every word in all three: confidence 0.72–0.99, 9–30 ms per word after
  the engine was loaded.
- **WinRT recognition is refused to an unpackaged app** (`UnauthorizedAccessException`, 0x80070005, even
  compiling a list constraint); Peguwire's desktop is not packaged, so WinRT is out for input.
- **Chosen: `System.Speech` for both output and input on Windows.** One API, local voices only, offline
  grammars; WinRT stays unused here.

### Riskiest part 2: the app's own speech and the stop

The same probe spoke two alert-shaped lines per language through SAPI to a file, one naming a
terminal with no stop word, one naming a terminal after the language's stop word, and listened to each
with the stop-only grammar, as an echo through the speakers would reach it:

| Language | Alert without the word | Alert naming a terminal "stop" |
|---|---|---|
| en-US | not heard | **heard, confidence 0.98** |
| es-ES | not heard | not heard |
| fr-FR | not heard | not heard |

So a line without the word does not set the stop off, but a terminal's name can carry the word into
the app's own speech, and English heard it. **The rule:** while the app speaks a line that contains the
language's stop word (whole word, case ignored), a spoken stop is not taken; the chord and the button
still stop. A line without the word leaves the spoken stop on, as F9 asks. No echo cancellation is
relied on (the VMs have no microphone to prove one with); the rule is a pure function, unit-tested.

## Not in this phase

Cloud dictation (see decision 1); the phone and the page (phase 6); macOS and iOS; a shipped local
model (ADR-0031: later, as an opt-in).

## Decisions for the owner

1. **Cloud dictation (D25):** leave it unbuilt in this phase (recommended): it needs a vendor chosen
   (Azure and Google list pt-PT; OpenAI names none), its terms read into 10, and a key; local
   constrained input and typing cover F6's answers meanwhile. Or choose a vendor now, and I read its
   terms first.
2. **The Windows test VM:** I add the pt-PT, es and fr speech features there for the spike and the
   acceptance (downloads from Windows Update; the app itself still installs nothing) (recommended); or
   English only, leaving the other cells unverified.
3. **The Linux VM:** I install `speech-dispatcher` and `espeak-ng` there (recommended); or Linux's cells
   stay unverified.
4. **Hearing the output:** checked from the audio loopback by a script (recommended), or you listen to
   a run yourself.
