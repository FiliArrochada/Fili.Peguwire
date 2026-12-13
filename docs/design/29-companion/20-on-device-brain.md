# 20 — An on-device brain (BR6): study and spike plan

**Status:** idea under study, 2026-12-13. Nothing is built or approved. Adding this brain contradicts
D3 ("Nothing requires local inference") and NFR-5 ("0 model downloads in the MVP"), so it can only
come after the MVP, and only once the owner changes those two (see *For the owner*). The figures in
*What fits* are general estimates, not measured here: the spike below is how they get measured.

## The question

Can Peguwire carry its own offline language model, small enough for a phone but good enough to be the
companion's brain, so a person with no agent, key or server gets more than BR5?

**Short answer.** Yes for a narrower job than "the companion": understanding what the person asked,
calling the right read-only tool, and saying the result in a sentence or two, in the app's language.
No for judging an agent's work, planning a delegation in several steps, or open advice: those stay
with BR1 and BR2. Whether even the narrow job holds on a mid-range phone, in European Portuguese,
within NFR-2, is unknown, and is what the spike answers first.

## Where it fits

The brain contract ([01](01-brain-feasibility.md) § The contract, ADR-0027) already has room for it:
one more brain project behind `IBrain`, declaring:

| Field | Value |
|---|---|
| Kind | `br6` (provisional; frozen once published, ADR-0027) |
| `DataGoes` | this device |
| `Cost` | none (one download) |
| `Containment` | built in: a plain model with no tools of its own, as BR2/BR3 |
| `State` | held by Peguwire, as BR2/BR3 (the last turns plus this turn's tool results) |
| `Runs on` | this device: phone and desktop |

It differs from **BR3** (a server the person runs) in that Peguwire supplies and runs the model, in
process, with no setup; and from **BR4** (the platform's model) in that it works on any arm64 or x64
device with enough memory, not only on Copilot+ PCs, Apple Intelligence devices or phones with Gemini
Nano. It is a fallback for where BR4 is missing, not a replacement for it.

Because the data never leaves the device, most of the consent paths (D28, `PathConsent`) do not
apply: the declaration says *this device*, as BR5's does.

## BR5 and maintenance

BR5 (`Companion/Br5Brain.cs`) is small: five fixed questions, each matched by keyword lists in the
four languages (`Companion_Keys*`) and answered from `BriefingBuilder` and the advice log. The facts
it reads are **not** BR5's own: `ICompanionTools` and the briefing serve every brain, and a model
brain calls the same tools. So BR5's own maintenance cost is the keyword lists and the fixed
phrasing, not the facts.

That cost grows with every question added: a new enum value, its answer, its label and its keywords
in four languages, and keyword matching that misreads wording nobody listed. **BR5 stays cheap only
while it stays at a fixed handful of questions.** Growing it into a chatbot by hand would be the
maintenance problem.

BR6 would change where the line sits, not remove BR5:

- **BR6 does the understanding** (free wording → a tool call), so new questions become new read-only
  tools, which every brain gains at once.
- **BR5 stays** as the buttons, the defined state with no brain, and the fallback when BR6 fails or
  the device cannot run it (ADR-0027: BR5 is always there; D20: no silent switching). Its keyword
  lists can stay as they are; they need not grow.

## What fits on a phone

Estimates from public figures for 4-bit quantised models; none measured here.

| Size | Download | Memory while running | Speed (flagship / mid-range) | Likely able to |
|---|---|---|---|---|
| ~1B | ~0.7 GB | ~1–1.5 GB | quick / usable | pick a question, one simple tool call; English fine, Portuguese weak |
| ~3–4B | ~2–2.5 GB | ~3 GB | usable / slow | reliable calls to a few simple tools, short summaries; Portuguese acceptable in the best multilingual families |
| 7B and up | 4 GB and up | too much for most phones | — | out of scope |

**The latency risk is reading the turn in, not writing the answer.** A tool turn in Stage 1b sent
about 690 tokens in (tool definitions and context). A phone's processor reads in a few hundred tokens
a second at best, so a 3–4B model on a mid-range phone may miss NFR-2's 5 s to first text. Fewer,
shorter tool definitions and a cached prompt prefix are the levers.

## How it would be built

- **Engine:** llama.cpp (MIT), in process, through a .NET binding (LLamaSharp or a thin P/Invoke of
  our own); one engine for Android arm64, Windows and Linux. How mature LLamaSharp's Android build is
  is unchecked: the spike settles it. MediaPipe/LiteRT and ONNX Runtime GenAI are the alternatives if
  llama.cpp's Android build does not hold.
- **Where it lives:** its own project, `Fili.Peguwire.Companion.Brain.Local` (ADR-0025: each brain
  kind in its own project), registered by the heads that can run it; never in the browser head.
- **Distribution:** never inside the APK or installer. Downloaded after install, on the person's
  choice, with its size shown first; checked against a pinned SHA-256; stored in the companion's
  user-only store (`CompanionSetup.DesktopRoot` on the desktop, `no_backup` on Android); removable in
  Settings. A failed or missing download leaves BR5.
- **Licence:** Peguwire is all rights reserved, so the weights' licence must allow redistribution in
  a paid app. Apache-2.0 or MIT weights (Qwen, Phi families) are straightforward. Gemma's and Llama's
  own terms carry redistribution and acceptable-use conditions to read first ([10](10-licensing.md)).
  The weights go into the generated third-party notices.
- **Running:** loaded on first use, unloaded when the companion closes (NFR-8: no brain until first
  use); one turn at a time; cancel stops generation (NFR-3, ≤ 100 ms); FR-33's caps apply as for any
  brain. On a phone, never in the background.
- **Logging:** as NFR-11: counts, durations, the model's name, error kinds; never a word.

## Spike plan: the riskiest part first

**The riskiest part is answer quality, not wiring.** Stage 1b already proved the wiring with a 1.5B
model through BR3. What is unknown is whether a model small enough for a phone calls the right tool
and invents nothing, in European Portuguese as well as English. If it does not, no phone work
matters, so quality is measured first, on the desktop, where it is cheap. Phone latency comes second.

Every step runs outside the repo: a scratch folder, a scratch Herdr Core session (`--session`), the
demo core's fixtures. Only counts, timings and outcomes are recorded, never prompts or answers
(as [00](00-map.md) § Rules this study keeps).

### S1 — Quality on the desktop (no new code)

1. **Candidates:** three models, 4-bit GGUF: one ~1B, two ~3–4B from different families, Apache-2.0
   or MIT preferred. Pinned by file hash.
2. **Run them as BR3:** `llama-server` on this PC, reached by the existing `ModelBrain`
   (`Fili.Peguwire.Companion.Brain.OpenAi`). No Peguwire code changes.
3. **A fixed question set:** 30 turns, each in English and European Portuguese (60), against the demo
   core's fixtures, whose right answers are known: who needs me, what finished, usage, advice, a
   briefing, a proposal to answer an agent, and five questions no tool can answer.
4. **Score each turn** by a small C# harness (a file-based app in the scratch folder):
   right tool called, right arguments, no fact in the answer that the tool result lacks, the five
   unanswerable questions declined, answer in the asked language.
5. **Prove the harness can fail:** plant a scripted brain that names an agent missing from the result
   and one that answers in the wrong language; both must score as failures.

**S1 passes** for a model with ≥ 90 % right tool, 0 invented facts, all five unanswerable turns
declined, and ≥ 90 % answers in the asked language, **in each language separately**. If no ≤ 4B model
passes, BR6 stops here and the note records why.

### S2 — Latency and memory on a real mid-range phone

Needs the real phone (D26, D44); BlueStacks is not real phone hardware.

1. llama.cpp's own Android build (`llama-cli`/`llama-bench` over `adb`) with the models that passed
   S1, on a mid-range arm64 phone, and on a flagship if one is at hand.
2. Measure with the S1 question set's real prompt sizes: tokens read in per second, time to first
   text, whole turn, peak memory, temperature after 20 turns in a row.
3. Try the levers: a shorter tool list, a cached prompt prefix, fewer threads.

**S2 passes** when NFR-2 holds at the median and p90 on the mid-range phone (first text ≤ 5 s,
whole turn ≤ 8 s; ≤ 10 s / 15 s at p90) and peak memory leaves the app running on a 6 GB phone.

### S3 — In the app

Only after S1 and S2 pass.

1. A throwaway branch: `LocalBrain : IBrain` over the chosen binding, in the Android head and the
   desktop head, behind `--companion`.
2. Check what only the app shows: the model loads from the companion's store; cancel stops it within
   NFR-3; Android does not kill the app for memory while a turn runs; the app closing ends inference.
3. Repeat S1's set in the app on the phone and compare with S1's scores (same model, same answers
   expected).

**S3 passes** when the scores match S1 and every check above holds. Then BR6 becomes a planned
feature, with its own ADR and requirements, as BR1–BR5 were.

### Clean-up

The model files, `llama-server`, the Android build and the harness's results stay in the scratch
folder or are deleted; nothing is pushed to the phone that is not removed afterwards.

## For the owner

- **Q-A.** Change D3 and NFR-5 so that an *opt-in, downloaded* on-device model is allowed after the
  MVP (never bundled, never the default)? Without it the spike has nothing to lead to.
- **Q-B.** Run S1 now, on this PC (about 5 GB of model downloads in the scratch folder, deleted
  afterwards)?
- **Q-C.** For S2: which real phone, and is a mid-range one available (D44's spending decisions)?
