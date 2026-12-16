# 07 — Voice, vision and the avatar (Stage 4)

**Status:** design, 2026-12-05. Decided in ADR-0031 (speech and cloud opt-in), proposed. The engine
matrix is **Copilot's input** (Stage 4, built from [research/voice-platforms.md](research/voice-platforms.md)),
consolidated here; statuses are its: **V** verified (a page or probe, 2026-12-05), **U** unverified,
**I** inferred; **L** local, **C** cloud.

## Rules

- **Voice in every app language, both ways** (D9): English, European Portuguese, Spanish, French.
- **Speech goes through one interface per direction**, `ISpeechIn` and `ISpeechOut` in the app, one
  implementation per head, as `ISystemNotifications` is (ADR-0031).
- **Output uses local voices only.** A network voice is never the default; Android's network voices
  and a browser's remote voices are filtered out. **No voice for the app's language means silence**:
  the text is shown with a notice, never spoken in another language's voice. Spoken text goes to the
  engine through its library or on standard input, **never as a command-line argument** (on Linux,
  `spd-say`'s arguments would show in the process list; test: no spoken text in any process's
  arguments). **The app never installs a voice or a recogniser** on any head: it detects what is installed and
  explains how the person adds the rest (Linux's voice package; Windows' language features for
  speech, which a typical install has only for its display language: F1 found English voices alone on
  this study's desktop).
- **Input is local where an engine exists.** Cloud speech is an opt-in, off by default (D20, D25),
  with consent per path (D28). It is never a silent fallback: where neither a local engine nor an
  opted-in cloud path exists, voice input reads as **unavailable**, in words.
- **A cloud recogniser is offered only where its destination can be named** on the consent screen: a
  named vendor's API that Peguwire calls, or a recogniser service the app identifies at run time (on
  Android, the recognition service's package). Where the app cannot tell (a browser's default
  recogniser, Apple's server path), it is not offered. An OS-wide setting (Windows' *Online speech
  recognition*) is never taken as Peguwire's consent. A change of destination (the Android service's
  package changes) asks again (test).
- **Every head falls back to typed input and on-screen text.** BR5 needs no speech.
- **Logs** hold counts, durations, engine names and error kinds; never a transcript or audio.
- **Spoken text** is code-made for alerts (reported kind and a name under FR-30: the person's
  override, the sheep's name or "terminal n", never the core's name; never an agent's words), always
  shown as a notice in the window too, so speech is never the only cue; and the read-back of a
  proposal; brain prose is spoken only in a conversation the
  person started.

## What each head can do

| Head | Input (speech to text) | Output (text to speech) |
|---|---|---|
| **Windows desktop** | Local recognition with constraints (commands, yes/no, fixed answers) only for a language whose speech recogniser is installed: **F1 found en-US only** on this study's desktop (10.0.26100); fr's pack exists in the catalogue (V), es's is U. **pt-PT: no local pack** (V on a Server 2025 VM's 26100 catalogue, I for the desktop). Free dictation: C (the OS dictation grammar, V, needs its online setting) or the D25 opt-in | Windows standard voices, L: **installed here, en only** (David, Mark, Zira; F1, V); **installable** as language features the person adds (V, catalogue): pt-PT (Helia), es (Pablo, Helena, Laura), fr (Paul, Hortence, Julie) |
| **Linux desktop** | **None local** (V). Cloud by opt-in (D25). A local model (whisper.cpp, sherpa-onnx) is possible later as an opt-in, never the default (D3) | speech-dispatcher with espeak-ng, L, V: en, **pt (Portugal)**, es, fr. Not installed by default on Debian 13 (V): one package; espeak-ng is GPL and runs as a separate process |
| **Android** | On-device recogniser where the phone has one (`isOnDeviceRecognitionAvailable`, `checkRecognitionSupport` at run time; API level 31 or later, and the on-device API carries a preview "deprecated" marker in its reference, so it is re-checked at implementation), L, U per phone; the D26 phone's API level is recorded at its first run; Google's offline pt-PT not confirmed. The default recogniser is C (documented as likely streaming), used only after opt-in. Checked on a real phone (D26) | Embedded `TextToSpeech` voice if `isLanguageAvailable` says so, L, U per engine |
| **Browser** (later for voice) | Web Speech with `processLocally`: Edge preview V for en, pt-PT, es, **not fr** (Canary and Dev channels only, behind a flag: not shippable to the public); Chrome U; none on Safari or Chrome Android (V). The default recogniser is C with an unknown destination, so off | `speechSynthesis` with local voices only (the OS's), L, V |
| **macOS, iOS** (later) | `SFSpeechRecognizer` on-device for en, es, fr (I); **pt-PT server only** (I), so off unless opted in | `AVSpeechSynthesizer`, L, V, pt-PT included |

**Since 2026-12-16 (D75)** Windows hears pt-PT, and any other app language it has no recogniser for, through
Whisper small on the computer, once the person downloads it ([19](19-phase6.md) § Voice input in Portuguese). The
rest of this section is the study as it stood.

**The gap the data does not close.** No head has a confirmed local recogniser for pt-PT except
Edge's preview, which is not shippable. D25's cloud opt-in is the only route that works across heads today. **Which cloud
recogniser** is not chosen: Azure and Google list pt-PT speech to text (V), OpenAI names no pt-PT (V)
(Copilot's input). It is an implementation choice for the phase that builds F6's free dictation
([12](12-roadmap.md)), recorded in [10](10-licensing.md) for its terms.

## In the MVP

| Feature | Voice part | Engine |
|---|---|---|
| F5 Spoken alerts | output only, code templates; a setting, off by default; each device under its notification routing | local voices (all heads with speech) |
| F6 Voice answers | yes/no and fixed answers by local constrained recognition; free dictation only through opted-in cloud speech; typing or buttons where neither exists (Linux without the opt-in) | Windows constraints, Android on-device, else cloud opt-in |
| F9 Stop | "stop" recognised only while a turn or speech is running, **local command recognition only** (no cloud, never when idle); the app's own speech must not trigger it; chord and button always work | Windows constraints, Android on-device; none on Linux (chord and button only) |
| read-back | the app's own words from a code template, naming the terminal, the proposal's exact text and whether Enter follows; shown, and spoken if speech is on, before a "yes" counts (D21, D33) | local voices |

**Confirmation words** are four lists, one per language, with no bare "ok" ([09](09-security-and-privacy.md),
ConsentGate). A spoken approval is refused in the MVP (D36); from a later release it is allowed only under D33: a short answer (40 characters or fewer)
not to a permission or approval prompt, exactly one proposal pending, as the next input after its
read-back, **recognised on the device** (a cloud recogniser's text never confirms), with the
terminal shown live. The list and the recogniser follow **the app's language**: a person speaking
another language gets no spoken confirmation, a stated limit rather than a bug.

### Per language and head (MVP heads)

What F5, F6 and F9 do in each cell, from the matrix above. **Cloud** means D25's opt-in is on; without
it, the cell falls back as written. Unverified cells are resolved by the run named.

| Head | Language | F5 spoken alerts | F6 voice answers | F9 spoken stop | Verified by |
|---|---|---|---|---|---|
| Windows desktop | en | local voice (installed, F1) | local constrained (en-US installed, F1); dictation by cloud | local | F1 (this desktop); the Windows desktop pass ([11](11-quality.md)) lists installed recognisers and voices first |
| Windows desktop | pt-PT | local voice (Helia) **if the person installed it**, else silent with a notice | **no local pack**: Whisper once downloaded (D75), else typing/buttons | **chord and button only** | the same; F1 found no pt-PT voice installed |
| Windows desktop | es | local voice if installed, else silent with a notice | local constrained if its recogniser is installed (U), else Whisper once downloaded (D75, unmeasured), else typing/buttons | local if installed, else chord and button | the same |
| Windows desktop | fr | local voice if installed, else silent with a notice | local constrained if its pack is installed (pack exists, V), else Whisper once downloaded (D75, unmeasured), else typing/buttons | local if installed, else chord and button | the same |
| Linux desktop | en, pt-PT, es, fr | espeak-ng if installed, else silent with a notice | **no local recogniser**: typing/buttons, or cloud (free answers only; a confirmation stays typed or by button) | **chord and button only** | the Linux VM pass |
| Android | en, pt-PT, es, fr | embedded voice if the engine has the language, else silent | on-device if `checkRecognitionSupport` says so (U per phone; pt-PT unconfirmed), else typing/buttons, or cloud | on-device if supported, else chord and button | the real-phone pass (D26), each language |
| Page | all | not in the MVP | not in the MVP | not in the MVP | — |

macOS and iOS: design only (no Mac).

### Listening

- **Push to talk, never an open microphone.** Listening starts only from the person's press (the
  companion's microphone button or chord) or, for a read-back, right after the read-back has finished
  speaking; it is shown by a visible listening indicator (and said to a screen reader).
- **Tap or hold, on one button** (owner, 2026-12-09): a tap listens until the person has spoken; a hold
  (half a second or more) listens until the button is let go, and takes what was said by then.
- **Short windows:** a press listens until the person stops speaking or 15 s (provisional); after a
  read-back, 5 s (provisional). F9's "stop" listens only while a turn or speech runs (FR-17).
- **The app's own speech never triggers it:** recognition is paused while the app speaks, except the
  stop command, which uses the engine's echo handling where one exists and is otherwise chord and
  button only during speech.
- **Permission:** the microphone is asked for the first time the person presses to talk, with the
  reason; a denial leaves typing and buttons, says so, and is not asked again until the person turns
  voice on in Settings.
- **The recognition language is the app's language.**
- **Audio is never stored or logged**, and is discarded once recognised; only the recognised text
  enters the turn (C1), and audio leaves the device only on an opted-in cloud path (C5).

**Unverified and carried forward:** pt-PT recognition on a Windows 11 desktop and on a real Android
phone (D26 makes the latter testable); es and fr on a Windows desktop where the person installed them;
every macOS and iOS cell. **What D9 can promise today:** text in all four languages everywhere; voice
in all four where the person has installed the language's speech features (Windows), espeak-ng
(Linux) or the phone's engine has it (Android), and otherwise silence with a notice, never another
language's voice.

## Vision (the screen)

**Not in the MVP.** Screen awareness means reading what terminals or windows show, which D22 keeps
off by default behind an ADR of its own: screen text can steer a brain ([02](02-assessment.md) §5).
If ever built, the references' guards apply: windows never read (password managers, private
browsing, sign-in screens; F-CP-014, F-CP-022), terminal output labelled untrusted and capped
(F-CP-026), and panes watched only as the person asks (F-CP-025, F-CP-027); all concepts only, as
their licence (PolyForm Noncommercial) allows no reuse of code ([10](10-licensing.md)).

## The avatar

**The Pasture's sheep stay the face** (D8, D24; ADR-0021, ADR-0024): no Live2D or VRM, no new art
beyond the CC0 sheets. M5 is out of the MVP ([03](03-vision-and-scope.md)). When it comes, the
companion's state (listening, thinking, speaking) would be a sheep pose from the existing sheets,
drawn by the Pasture's rules (whole-pixel scales, motion only on `PixelMotion`'s clock, said to a
screen reader as a fact, never as a look).

**The shepherd is the companion's mascot** (owner, 2026-12-09), not a sheep: the agents are the flock and the person
their shepherd, and the companion stands beside them. It is the Pasture's own shepherd (Mini World's farmer, CC0, no
new art), facing you, in the shirt picked in the Shepherd's house, on the app bar's companion button and beside the
panel's title (`Companion/ShepherdPicture`), and beside each of the companion's lines in the conversation (owner,
2026-12-11; never beside the person's), at rest there. It is drawn by the Pasture's rules: whole-pixel scales, its figure alone
(the 10 × 14 pixels it stands in, not the whole cell). It breathes, on the sheet's five standing frames, only while the
companion listens or answers, on `PixelMotion`'s clock, so motion off rests it. It is a look, never said: the
button's words and the listening line say what happens. In High Contrast it hides and the chat icon stands in. More
poses (listening, thinking, speaking as distinct pictures) stay M5.

**Copilot review:** batch 3 (see the gate table in [00-map](00-map.md)); Stage 5 findings in
[reviews/stage5-adversarial.md](reviews/stage5-adversarial.md).
