# 0031 — Speech goes through one interface per direction; local by default, cloud input by opt-in

**Status:** proposed (2026-12-05). Nothing is built. From the companion study's Stages 2 and 4
(`docs/design/29-companion/07-voice-vision-avatar.md`, with Copilot's engine matrix); open to review
until the companion's design is approved.

**Decision ID:** ADR-0031.

**Amended (2026-12-16, D75):** on Windows the app downloads a recogniser of its own, Whisper small, at the
person's request, for a language Windows has none for. It is the rejected "local speech model" as the opt-in
foreseen there: not shipped with the app, 190 MB, checked by its hash, removable. "The app never installs a voice
or recogniser" still holds for the system's own.

**Context.** The owner wants voice in every app language, both ways (D9): English, European
Portuguese, Spanish, French. Cloud voice paths are opt-in and off by default (D20), and the MVP ships
cloud speech input as an opt-in so pt-PT and Linux can listen (D25). Stage 2 and Copilot's matrix found
local output everywhere, but no confirmed local recogniser for pt-PT on any shippable head and none at
all on Linux.

**Problem statement.** How does each head speak and listen, in four languages, without sending audio
anywhere the person did not choose, and without pretending a language works where it does not?

**Decision drivers.**

- Local first; a cloud path never a silent fallback (D20).
- Every head falls back to typing and on-screen text; BR5 needs no speech.
- Nothing the person says is logged or stored as audio (NFR-11).
- Platform code stays in the heads, behind interfaces (as `ISystemNotifications`).

**Decision (selected approach).**

- **`ISpeechIn` and `ISpeechOut`** in the app, one implementation per head.
- **Output:** local voices only; no voice for the app's language means silence and a notice, never
  another language's voice; text reaches the engine through its library or standard input (on Linux,
  speech-dispatcher's client library or `spd-say`'s standard input), never a process argument, where
  other local users could read it in the process list. Network voices are filtered by the platform's
  own flag. **The app never installs a voice or recogniser**: it detects what is installed and
  explains how the person adds a language (F1, Stage 5: this study's Windows desktop had English
  voices and en-US recognition only; the other three languages are installable Windows features).
  Every spoken alert is also shown as a notice in the window.
- **Input:** local constrained recognition (commands, yes/no, fixed answers) where an engine exists;
  free dictation only through an opted-in cloud recogniser whose destination can be named on the
  consent screen (on Android, the recognition service identified by its package at run time); an
  OS-wide setting is never Peguwire's consent; a change of destination (the service's package
  changes) asks again. Local recognition asks for offline mode and reads as unavailable where the
  platform cannot honour it.
- **Listening** is push to talk with a visible indicator, in short windows, in the app's language;
  audio is discarded once recognised.
- **The spoken stop** is local command recognition only, only while a turn or speech runs; chord and
  button always.
- Per language and head outcomes are stated cell by cell (`07-voice-vision-avatar.md` § Per language
  and head); a cell that does not work says "unavailable", in words.

**Alternatives.**

1. A cloud speech service everywhere, for consistency.
2. A local speech model shipped with the app (whisper.cpp, sherpa-onnx).
3. No voice input in the MVP.

**Trade-offs.** pt-PT and Linux get voice input only through the cloud opt-in (free answers only;
confirmations stay typed or by button there), Windows speaks a language only once the person installed
its voice, so the experience
differs per head and language. In return nothing listens or leaves the device unless the person chose
it, and nothing large is downloaded (NFR-5).

**Rejected approaches.**

- *Cloud everywhere*: against D20.
- *A shipped local model*: against D3 and NFR-5 in the MVP; possible later as an opt-in.
- *No voice input*: M3 needs voice answers (F6).

**Consequences.**

- Each head implements the two interfaces; Linux uses speech-dispatcher with espeak-ng (GPL, a separate
  process, never installed by the app).
- The cloud recogniser is chosen in the phase that builds free dictation, with its terms read
  (`10-licensing.md`).
- Acceptance runs per head and language, on a real phone (D26).

**Security implications.** Audio (C5) leaves only on an opted-in path named by destination. The
spoken stop cannot be triggered by the app's own speech. A spoken confirmation is limited by
`ConsentGate`'s scope (D33, ADR-0030): a short answer that is not a permission prompt, right after the
read-back, **recognised on the device**; a cloud recogniser's text never confirms.

**Performance implications.** Local engines respond in the platform's time; the stop must act within
100 ms on the local side (NFR-3). Measured per head in the acceptance runs.

**Reversibility.** High: the interfaces hide the engines; adding a local model later is a new
implementation behind them.

**Review outcome.**

- **Copilot:** its matrix is the evidence; `07` was reviewed in Stage 4 batch 3 (B3-3 to B3-6,
  B3-11, B3-12, fixed in the text), and this record in batch 5 (findings fixed, re-checked by Copilot in validate round 1; see the gate table in
  `docs/design/29-companion/00-map.md`); the Stage 5 adversarial review's findings in
  `docs/design/29-companion/reviews/stage5-adversarial.md`.
- **Claude:** checked against the brief's fields; every one is filled.
- **Owner:** pending, with the companion's design (Stage 6).

**Outstanding uncertainties.**

- pt-PT recognition on a Windows 11 desktop and on the real phone; es and fr on a Windows desktop
  where the person installed them.
- Which cloud recogniser, and its terms.
- Every macOS and iOS cell (no Mac).
