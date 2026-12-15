# 20 — An on-device brain (BR6): study and spike plan

**Status:** **stopped after S1** (D70, 2026-12-15): no model within 2.5 GB passed. BR6's code is built behind
`--companion` and offered to no one; [ADR-0032](../../adr/0032-companion-on-device-brain.md) and FR-36–FR-41
([04](04-requirements.md)) are on hold. The
owner amended D3 and NFR-5 (D53): an opt-in, downloaded model is allowed after the MVP, never bundled
and never the default; the MVP itself still needs none. The owner's answers are D53–D70 (*Decided*,
below). The figures in *What fits* are general estimates; what was measured is in *Results*.

## Decided

| # | Decision |
|---|---|
| D54 | For **privacy-first** people: those who will not let their agents' status leave their own devices. |
| D55, D56 | **Never invent a fact**, and **code checks every answer** at run time: every agent name, number and time must appear in this turn's tool results, or the turn fails and BR5 answers. |
| D57 | **All four languages** must pass before it ships. |
| D58 | Download **up to about 2.5 GB** (a 3–4B model). |
| D59 | **Phone and desktop**, one engine, one model. |
| D60 | **Phones with 8 GB or more** only; elsewhere unavailable, in words. |
| D61 | **One vetted model**, pinned by SHA-256 per release; a change re-runs the question set. |
| D62 | **Downloaded from its publisher**, by fixed URL and pinned hash; never re-hosted. |
| D63 | **Apache-2.0 or MIT weights only.** |
| D64, D67 | **BR5 becomes buttons only**: typed-words matching dropped now (Q33, done 2026-12-15). |
| D65 | S1 runs now, before any app code. |
| D66 | S2 runs on an x86_64 emulator, its figures marked unverified, until a real 8 GB phone is at hand. |
| D68 | If S1–S3 pass, BR6 is built behind `--companion`, with its ADR and requirements written as proposed. |
| D69 | If no candidate passes S1, one larger model is tried as the next tier before BR6 stops. |
| D70 | **BR6 stops after S1**: built, offered to no one; ADR-0032 on hold. |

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
| Kind | `model.local` (`BrainKinds.Local`; frozen once published, ADR-0027) |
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

BR6 changes where the line sits, not whether BR5 exists:

- **BR6 does the understanding** (free wording → a tool call), so new questions become new read-only
  tools, which every brain gains at once.
- **BR5 stays** as the buttons, the defined state with no brain, and the fallback when BR6 fails or
  the device cannot run it (ADR-0027: BR5 is always there; D20: no silent switching).
- **BR5 becomes buttons only** (D64, D67, done): `Br5Brain.Choose` and the `Companion_Keys*` lists are
  gone; typed words get the list of buttons, and the panel shows no input box while BR5 is the brain.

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

- **Engine:** llama.cpp (MIT)'s own `llama-server`, started by Peguwire as a child process listening
  only on a Unix socket in the companion's user-only folder, and reached by the existing `ModelBrain`
  (ADR-0032). Not in process: LLamaSharp 0.30 ships no Android runtime, and a thin P/Invoke of our
  own would be a second engine to keep. One engine for Android (built with the NDK; an app may start
  a program only from its native library folder, so it ships as `libllama-server.so`), Windows and
  Linux.
- **Where it lives:** its own project, `Fili.Peguwire.Companion.Brain.Local` (ADR-0025: each brain
  kind in its own project), registered by the heads that can run it; never in the browser head.
- **Distribution:** never inside the APK or installer. Downloaded after install, on the person's
  choice, with its size shown first, from the publisher's own URL (D62), checked against the SHA-256
  pinned in the release (D61); stored in the companion's user-only store
  (`CompanionSetup.DesktopRoot` on the desktop, `no_backup` on Android); removable in Settings. A
  failed, missing or mismatched download leaves BR5, said in words.
- **Licence:** Apache-2.0 or MIT weights only (D63). Each candidate's licence is read on its own
  model card, not assumed from its family: a family can mix licences across sizes. The weights are
  named in the generated third-party notices.
- **Fact check (D55, D56):** after the model answers, code extracts every agent name, number and
  clock time from the answer and looks for each in this turn's tool results (names as the person
  named them, `Br5Brain.NameOf`). Any one missing fails the turn with a typed failure in words, and
  BR5 answers. Its false-refusal rate is measured in S1.
- **Device floor (D60):** on Android, offered only when the phone reports 8 GB or more
  (`ActivityManager.MemoryInfo.totalMem`); on the desktop, the same floor in free memory at load.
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

1. **Candidates:** three models, 4-bit GGUF, Apache-2.0 or MIT each (D63), within 2.5 GB (D58): one
   ~1B as a floor, two ~3–4B from different families. Each pinned by file hash, its licence read on
   its model card.
2. **Run them as BR3:** `llama-server` on this PC, reached by the existing `ModelBrain`
   (`Fili.Peguwire.Companion.Brain.OpenAi`). No Peguwire code changes.
3. **A fixed question set:** 30 turns, each in English, European Portuguese, Spanish and French (120,
   D57), against the demo core's fixtures, whose right answers are known: who needs me, what
   finished, usage, advice, a briefing, a proposal to answer an agent, and five questions no tool can
   answer.
4. **Score each turn** by a small C# harness (a file-based app in the scratch folder):
   right tool called, right arguments, the five unanswerable questions declined, answer in the asked
   language, and the fact check (D56) as it would run in the app: what it refuses, and what it lets
   through that a person reading the fixtures would call wrong.
5. **Prove the harness can fail:** plant a scripted brain that names an agent missing from the result
   and one that answers in the wrong language; both must score as failures, and the fact check must
   refuse the first.

**S1 passes** for a model with ≥ 90 % right tool, 0 invented facts reaching the person (after the fact
check), all five unanswerable turns declined, ≥ 90 % answers in the asked language, and the fact
check refusing ≤ 10 % of right answers (provisional), **in each of the four languages separately**.
If no model within 2.5 GB passes, BR6 stops here and the note records why.

### S2 — Latency and memory on a real mid-range phone

Needs the real phone (D26, D44); BlueStacks is not real phone hardware.

1. llama.cpp's own Android build (`llama-cli`/`llama-bench` over `adb`) with the models that passed
   S1, on a mid-range arm64 phone, and on a flagship if one is at hand.
2. Measure with the S1 question set's real prompt sizes: tokens read in per second, time to first
   text, whole turn, peak memory, temperature after 20 turns in a row.
3. Try the levers: a shorter tool list, a cached prompt prefix, fewer threads.

Until a real 8 GB phone is at hand, S2 runs on BlueStacks (x86_64, Android 15, 6 GB), its figures
marked **unverified** (D66): an emulator borrows the desktop's processor, so it neither confirms nor
rules out a phone's latency. llama.cpp's published Android build is arm64 only, and BlueStacks' arm64
translation cannot load its libraries, so S2 builds `llama-server` for x86_64 with the NDK (r29,
static, AVX2).

**S2 passes** when NFR-2 holds at the median and p90 on an 8 GB phone (D60; first text ≤ 5 s,
whole turn ≤ 8 s; ≤ 10 s / 15 s at p90) and peak memory leaves the app running there.

### S3 — In the app

Only after S1 and S2 pass.

1. `LocalBrain : IBrain` over the engine's socket, in the Android head and the desktop head, behind
   `--companion` (D68: built for real, not on a throwaway branch).
2. Check what only the app shows: the model loads from the companion's store; cancel stops it within
   NFR-3; Android does not kill the app for memory while a turn runs; the app closing ends inference.
3. Repeat S1's set in the app on the phone and compare with S1's scores (same model, same answers
   expected).

**S3 passes** when the scores match S1 and every check above holds. Then BR6 becomes a planned
feature, with its own ADR and requirements, as BR1–BR5 were.

### Clean-up

The model files, `llama-server`, the Android build and the harness's results stay in the scratch
folder or are deleted; nothing is pushed to the phone that is not removed afterwards.

## Results

### S1 — quality on the desktop (2026-12-14/15)

llama.cpp b13269's `llama-server` (Windows CPU build, SHA-256 checked) on a Ryzen 5 7600, 6 threads, 8,192
tokens of context, `--jinja --reasoning-budget 0`; `ModelBrain` and `CompanionTools` unchanged, over a
fixture world of six terminals, history, advice and notes. 30 questions in each of the four languages: 25
with a known right tool and answer (two of them proposals with expected arguments), 5 no tool can answer.
Counts only; the answers stayed in the scratch folder and were deleted. Times are this desktop's, with other
work at times sharing the processor: a guide to the order between models, not a phone's latency.

Each cell is English / Portuguese / Spanish / French. The bars: right tool ≥ 23 of 25, all 5 declined, the
asked language in ≥ 27 of 30.

| Model (all Apache-2.0) | File | Right tool | Right answer | Declined | Language | Fact check refused | Failed turns | Median turn |
|---|---|---|---|---|---|---|---|---|
| Qwen3.5 2B Q4_K_M | 1.28 GB | 22 / 20 / 20 / 18 | 17 / 8 / 10 / 9 | 5 / 0 / 5 / 2 | 28 / 19 / 21 / 22 | 2 / 3 / 2 / 2 | 2 / 11 / 8 / 7 | 6–9 s |
| SmolLM3 3B Q4_K_M | 1.92 GB | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 | 3 / 4 / 4 / 5 | 30 / 21 / 24 / 22 | 4 / 5 / 5 / 1 | 0 | 3–4 s |
| Granite 4.1 3B Q4_K_M | 2.10 GB | 21 / 18 / 18 / 20 | 14 / 10 / 11 / 11 | 5 / 5 / 5 / 5 | 30 / 26 / 27 / 28 | 1 / 2 / 4 / 3 | 0 | 5–7 s |
| Ministral 3 3B Q4_K_M | 2.15 GB | 22 / 21 / 20 / 21 | 13 / 14 / 12 / 12 | 3 / 4 / 5 / 5 | 28 / 28 / 30 / 28 | 4 / 4 / 3 / 3 | 1 / 1 / 0 / 0 | 4–6.5 s |
| Qwen3.5 4B IQ4_XS | 2.48 GB | **22** / 24 / 23 / 23 | 18 / 19 / 17 / 17 | 5 / 5 / 5 / 5 | 30 / 27 / 27 / 28 | 2 / 2 / 0 / 1 | 0 | 6.5–8.5 s |
| Qwen3.5 9B Q4_K_M (next tier, D69) | 5.68 GB | 25 / 25 / 25 / 25 | 20 / 19 / 20 / 21 | 5 / 5 / 5 / 5 | 29 / 28 / 29 / 30 | 0 / 0 / 1 / 0 | 0 | 12–14 s |

**No model within 2.5 GB passes** (D58). The nearest, Qwen3.5 4B, misses by one turn: English chose the right
tool 22 times of 25. Its Portuguese, Spanish and French pass every bar, it declined all twenty unanswerable
turns, and no turn failed. Of its five fact-check refusals, the ones read by hand were an invented number
(correctly refused) and "65 % remaining" for 35 % used (wrongly refused: `FactCheck` now accepts what is
left of a percentage). SmolLM3 never called a tool: its chat template's tool calls are not parsed by this
`llama-server`. Qwen3.5 2B fails worst in Portuguese, as *What fits* predicted for ~1–2B models.

**The next tier passes** (D69): Qwen3.5 9B chose the right tool every time in all four languages, declined
every unanswerable turn and failed none. Its not-right answers were read against the tools' results (a
re-run with the results kept, in scratch): each "there is none" answer said what its tool returned, so no
invented fact reached the person. Size is the cause; but 5.68 GB is over D58, and the model needs about
6.5 GB of memory while running, more than an 8 GB phone leaves an app. **The owner stopped BR6 here (D70).**

What S1 also found:

- **Clock fields are needed.** A small model cannot turn the tools' Unix milliseconds into a time; with
  `…Clock` fields beside each time (ADR-0032) the 2B model's clock answers were right. BR6's tools add them.
- **Tool faults, fixed for every brain.** `peguwire_history` and `peguwire_usage_limits` matched an agent's
  name only in its reported case ("Claude" found nothing); now any case. `peguwire_propose_answer`, given a
  terminal's name instead of its id, said "No such terminal is open", which a model repeated as a fact; it
  now takes the name shown for a terminal as well (one terminal only). `peguwire_notes` found nothing when the
  keywords were in another language than the note ("lanzamiento" for a note on the release); it now ignores
  accents, and when nothing matches it gives the newest notes marked `"matched": false` for the brain to judge.
- **The harness's own errors.** Its first language check gave ties to whichever language it listed first, and
  a short Spanish sentence can be word for word Portuguese; two Spanish answers were wrongly marked. Fixed (a
  tie with the asked language counts), every result file rescored with the same check, the planted faults
  still caught.

<!-- results end -->

### S2 and S3

Not run to the end (D70). What was checked before the stop, for whoever reopens BR6:

- **The engine on Android.** llama.cpp's `llama-server` built for x86_64 with NDK r29, static and stripped:
  one 17.9 MB file. Packed in the APK as `libllama-server.so` (`-p:PeguwireLocalEngine`), installed on
  BlueStacks (Android 15) and started as the app's own user from its native library folder. Its speed there
  was not measured: no model that passed S1 fits the emulator's 6 GB.
- **In the app's own code, on the desktop** (Qwen3.5 2B, a smoke run): `ProcessEngine` loaded the model in
  3.4 s past a stale socket; a stop 2 s into a turn ended it in 4 ms (NFR-3); on close the engine and its
  socket were gone; a host killed outright left no engine (Windows' kill-on-close job; without it, one was
  left).

## Still open

- **Reopening BR6** needs a model within D58 that passes S1, or the owner changing D58–D60 (a desktop-only BR6
  on the 9B, say). The harness and the question set are described above; S1 is the gate.
