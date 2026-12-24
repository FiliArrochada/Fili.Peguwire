# 18 — Phase 5: voice on the desktop

**Status:** approved by the owner, 2026-12-08: cloud dictation left unbuilt; pt-PT, es and fr speech
added to the Windows test VM; speech-dispatcher and espeak-ng on the Linux VM; spoken output checked
from the audio loopback. Roadmap row 5 ([12](12-roadmap.md)); the design
is [07](07-voice-vision-avatar.md) and ADR-0031. **Built and accepted on the test VMs, 2026-12-08, not
committed** (§ Record).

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
**A deviation from 07**, which says chord and button only during speech where no echo handling exists:
this keeps the spoken stop during speech except for lines holding the word, as the spike found only
those set it off. 07's stricter reading is one line to restore if the owner prefers it.

### 5a — built (2026-12-08)

- `ISpeechOut` and `ISpeechIn` in the app (`Common/ISpeechOut.cs`); `Voice/Speaker` says the app's lines
  one after another off the caller's thread, knows the line being said (for the stop rule above), and
  raises one notice per language and run when no voice speaks the app's language.
- **Spoken alerts (F5):** setting `SpeakAlerts`, off by default, in the companion panel (so only behind
  `--companion`); `AgentAlertWatch.Speak` speaks an alert only while the window is not in front and
  returns it as a window notice too. A terminal is spoken as the name the person gave it or "terminal 7"
  (`SpokenWords.Name`), never the core's name; the lines are code templates in four languages.
- **The read-back:** with speech on, a proposal is said as its dialog opens: the terminal's spoken name,
  the proposal's exact text, and that nothing is typed (`SpokenWords.ReadBack`). The companion's stop
  silences speech too.
- **Windows:** `WindowsSpeechOut`, SAPI (`System.Speech` 10.0.14), one synthesizer per line.
- **Linux, a deviation from the plan:** not `spd-say` on standard input. On the Linux VM, ending an
  `spd-say` process left its line playing to the end, and `spd-say -S`/`-C` stop every client's speech,
  a screen reader's included. `LinuxSpeechOut` speaks speech-dispatcher's own protocol on its socket
  (`Voice/SsipSession`): the text never reaches a command line, and the stop is `CANCEL self`, this
  connection's messages only. A daemon gone idle leaves a dead socket behind (seen live): a refused
  socket starts it again (`speech-dispatcher --spawn`, no text on its command line).
- **Voice choice** (`VoiceMatch`): the app's language or silence; never another region (pt-BR for pt-PT).
- **Live, both VMs** (a probe calling the head's own classes, capturing the audio device's loopback):

  | | en | pt-PT | es | fr | stop |
  |---|---|---|---|---|---|
  | Linux (espeak-ng through speech-dispatcher, ALSA loopback) | heard | heard | heard | heard | ended 58 ms after `Stop()`; silent in the next capture window |
  | Windows (SAPI: Zira, Helia, Helena, Hortense; WASAPI loopback) | heard | heard | heard | heard | ended 23 ms after `Stop()`; sound ceased with it |

  No process's arguments held the spoken words on Linux while they were spoken. de-DE reads "none" on
  Windows, where it is not installed. The Windows test VM had no audio adapter: one was added (VirtualBox
  HDA, host driver null, so the host plays nothing).
- **Tests:** `VoiceTests`, 21, each red on a planted bug first (15 plants). **A planted bug was committed
  once**: the phase 4 git script, run while a planted-bug run was in progress, took `Speaker.Stop` without
  its `_queue.Clear()` into commit 7c7b280; the next commit restores it. Since then a git script lists its
  files by name and refuses any other path, and tests' waits have time limits so a planted bug fails
  rather than hangs.

### 5b — built (2026-12-08)

- **Push to talk** (`Voice/Listener`, the panel's microphone button `TalkButton` and chord
  `Ctrl+Shift+M`): the app's speech stops first (it never listens over itself), then one of the BR5
  questions, yes, no or the stop word is listened for, 15 s at most; pressed again, it stops listening. A
  visible indicator (`ListeningText`, said at once to a screen reader) while it listens.
- **What is heard** (`CompanionViewModel.HeardAsync`): a question is asked of BR5 as its button does; the
  stop stops; "no" refuses an open consent card; **"yes" approves nothing (D36)**, and the card's button
  is asked for. Nothing heard and a refused microphone are said in words.
- **The spoken stop (F9):** listens while a turn or the app's speech runs, and only once the microphone
  was used this run and not refused (the microphone is asked for at the first press, as 07 says); never
  counts a stop heard while the app says a line holding the word.
- **Windows:** `WindowsSpeechIn`, SAPI's desktop recogniser with a grammar of the words, offline, a result
  below 0.6 confidence taken as not heard. A recorded phrase can stand in for the microphone
  (`WaveInput`) for acceptance on a machine without one; the app never sets it. **Linux and pt-PT on
  Windows:** no recogniser, so voice input reads as unavailable in words, and the chord and buttons work.
- **A deviation from 07:** no listening for 5 s after a read-back. With D36 no spoken answer can act on a
  proposal, so that window would only hold the microphone open; it is left out.
- **Tests:** the voice and panel tests green, each red on a planted bug first (n1–n12). One plant (a
  question no list holds) first stayed green and found **a real bug**: `Br5Question` is an enum, so
  `FirstOrDefault` on no match gave the first question, and any unmatched phrase asked "who needs me";
  the lookup is by index now, and the test hears an unmatched phrase first. A run was stopped once when
  the host ran low on memory; the rest ran one at a time.
- **Confidence floor 0.5, not 0.6:** measured on the Windows VM, every voice's words were heard as the
  right word, but Spanish scores low (0.59–0.79; Helena's "parar" 0.59, which 0.6 dropped). Everything a
  heard word can do is on the safe side (stop, ask BR5, refuse a card; "yes" approves nothing).

### 5c — acceptance (2026-12-08)

The 07 desktop cells, on the test VMs, through the app's own classes (probes calling `Speaker`,
`Listener` and the heads' engines unchanged):

| Head | Language | F5 spoken alerts | F6 voice answers | F9 spoken stop |
|---|---|---|---|---|
| Windows | en | heard (Zira) | yes, no, stop, a BR5 question: all heard right | heard, speech ended 18 ms later |
| Windows | pt-PT | heard (Helia) | no recogniser: unavailable, said in words; typing and buttons | chord and button |
| Windows | es | heard (Helena) | yes, no, stop: heard right (after the floor change) | local, as en |
| Windows | fr | heard (Hortense) | yes, no, stop: heard right | local, as en |
| Linux | en, pt-PT, es, fr | heard (espeak-ng) | no recogniser: unavailable, said in words | chord and button |

Recognition was fed recorded phrases (each spoken to a file by the VM's own voices), as the VMs have no
microphone; a real voice in a real room is not proven here, and pt-PT recognition stays unavailable on
both. The stop's local side, from the word heard to speech ended: 18 ms on Windows; from `Stop()` to
speech ended, 23 ms on Windows and 58 ms on Linux: within NFR-3's 100 ms. Full suites green (unit and
view tests); THIRD-PARTY-NOTICES.md regenerated for System.Speech.

### Independent review (2026-12-08)

A fresh reviewer read the voice code with no view of mine. Fixed:

- **Three ways a stop was lost**, each a line said in full after the stop: a stop while `Speaker` looked
  for the voice of a line already taken from the queue (now counted, and the line dropped); SAPI's line
  queued after its cancel had already run (now queued first, then the cancel registered); an SSIP stop
  before the daemon's message id was read (the id is now always read, then `CANCEL self` sent). Tests
  for the first and third, each red on its planted bug; the SAPI one is a head class with no stand-in.
- **The app could stop itself**: a recogniser reports a word after the silence that follows it, when
  the line has ended. `Speaker.Heard` keeps the last line for 2 s, and the stop's watch checks it
  (test red on its planted bug).
- **Linux speech could hang for the run**: the connection, the spawn and the greeting now give up after
  8 s, and a line's end is waited for 3 s after a stop and 5 min in all; each line's socket is now
  closed; a missing daemon is remembered for a minute instead of costing every line 8 s.
- **SAPI input could throw** past `ISpeechIn` (a busy or blocked microphone failing in
  `RecognizeAsync`): now nothing heard, logged by kind. A throwing cancel callback no longer stops
  `Stop()` before the card is refused. A press waits (1 s at most) for the stop's watch to let go of the
  microphone. SSIP accepts `en_US`-style languages.

Left: an alert spoken while the app is hidden is not also shown (`AlertDesk.FromHidden` drops the
notice); no head speaks while hidden today, so it is phase 6's, with the phone.

### Voice input on Linux (2026-12-24)

Linux's cells for F6 read "no recogniser" above. Since D75, Windows without a language downloads Whisper on
the person's request; Linux now takes the same path for every language (D3: an opt-in, never the default).
The microphone is `AlsaMicrophone`: ALSA's `default` capture device through `libasound.so.2`, by P/Invoke,
16 kHz mono in 50 ms pieces on its own thread. No package was added and no process is started.

- **Spike first** (the risk was the native library and the capture): Whisper.net's linux-x64 build heard
  two SAPI-made phrases right on the Linux VM, and capture from `default` with the phrase played into
  `snd-aloop` was heard right too.
- **In the app** (Debug linux-x64 build, a scratch core, the phrase played into the loopback): the press
  offered the download, *Download voice input* fetched and checked the model (22 s), and "Who needs me?"
  was heard and answered on every press left to finish: seven took 3.2 to 4.4 s of recognition on two
  cores, one of them with the page cache emptied first. One, the first after the model file was copied
  in by hand, took 115 s, and the app's UI timer and the core's heartbeat both went quiet for the same
  110 s. **Not reproduced, cause unknown.** It was not the microphone: the 115 s is timed from after the
  recording ended, inside Whisper's recognition. Four tries to make it again, each in a new process,
  each sampling every thread's state and the disk's pending writes once a second, all finished in 2.9 to
  3.7 s: the model copied in by hand just before the press (186 MB still unwritten, no thread waiting on
  the disk), the model copied during the press (it is not used until whole: the press offers the
  download again), the page cache emptied first, and the first press of a fresh process. A pause of the
  whole process or of the VM would explain both quiet timers; nothing recorded tells which.
  With no sound device the panel said the microphone could not be used.
- **Found on the way:** the offer began "Windows has no speech recogniser"; it now says "This computer"
  in all four languages.
- Left: a real microphone in a room, on Linux as on Windows.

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
