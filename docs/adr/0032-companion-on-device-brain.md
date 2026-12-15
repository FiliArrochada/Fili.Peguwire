# 0032 — An on-device brain: a private model server on a socket, every answer checked

**Status:** on hold (2026-12-15, D70): no model within 2.5 GB passed S1, so BR6 is built behind `--companion`
in debug builds and offered to no one. The design below stands if a model that passes is found.
From design 29's [20](../design/29-companion/20-on-device-brain.md) and the owner's decisions D53–D69.

**Decision ID:** ADR-0032.

**Context.** The owner allowed an opt-in, downloaded on-device model after the MVP (D53), for people who
will not let their agents' status leave their devices (D54). It must never invent a fact, checked in
code at run time (D55, D56), pass in four languages (D57), stay within 2.5 GB (D58), run on the phone and
the desktop (D59), only on phones with 8 GB or more (D60), as one vetted model pinned by hash (D61),
downloaded from its publisher (D62), under Apache-2.0 or MIT (D63). BR2 and BR3 already speak the
OpenAI-compatible chat API through `ModelBrain`, whose tool loop, caps and failures are tested.

**Problem statement.** How does Peguwire run a model on the device, with tool calls, in four languages,
on Windows, Linux and Android, without writing a model runtime or a second tool loop, without opening a
port another program could use, and without an answer reaching the person that names something the
tools did not show?

**Decision drivers.**

- One tool loop for every model brain: `ModelBrain`'s (FR-33's caps, typed failures, the consent gate).
- Tool calling needs each model family's chat template and call parsing; llama.cpp's server has them.
- Nothing listens where another program can reach it.
- The fact check is code, outside the model, and fails closed.
- Release builds and the APK change only when BR6 ships.

**Decision (selected approach).**

- **The engine is llama.cpp's own `llama-server`, run privately by Peguwire** as a child process,
  listening on a **Unix socket** in the companion's user-only folder (`--host <folder>/engine.sock`), never on
  a TCP port (`ProcessEngine`, behind `ILocalEngine`; the panel sees only `ILocalBrainSetup` in the
  companion's core). The desktop and Android heads make it; Android runs it from the APK's native library
  folder as `libllama-server.so`, the one place an app may start a program from. It starts on BR6's first
  turn, deletes a socket a killed engine left, and is ended with the app (NFR-8).
- **`LocalBrain` is `ModelBrain` over that socket** (`ModelTransport.OverSocket`): the same requests, loop,
  caps and failures. Its declaration says *this device*, `LeavesDevice: false`, cost none, kind `model.local`
  (frozen once published).
- **Its tools add clock fields**: beside every Unix-ms time a result gains `…Clock` (`HH:mm`, this device's
  time zone) and `nowClock`, and beside `waitingSeconds` a `waitingMinutes`. S1 found a small model cannot
  turn Unix milliseconds into a time; the fields are additive, so the frozen names stay.
- **Every answer passes `FactCheck` before the person sees it** (D56): each clock time, number and known name
  (every terminal's display name, agent and computer on the device) must come from this turn's tool results
  or the person's own words; derived forms count (seconds as minutes, a time as minutes or hours from now,
  a percentage rounded). Anything else fails the turn as `BrainFailure.Unchecked`, said in words, and BR5
  lists its buttons beside it (FR-24, D20).
- **The model is one vetted file** (`LocalModels.Vetted`): its publisher's URL, size, SHA-256 and licence,
  pinned per release. Downloaded only when the person asks, its size shown first, into the companion's
  store; a file whose hash differs is deleted and BR6 stays unavailable, in words. Removable in the
  companion's settings.
- **Offered only where it fits**: a device sold with 8 GB (D60), read as at least 7 GiB reported to apps
  (the system keeps the rest), the engine present, the model downloaded and checked.

**Alternatives.**

1. LLamaSharp (a .NET binding of llama.cpp).
2. Our own P/Invoke over `libllama`, with prompt formatting and tool-call parsing written per model family.
3. The platform's model (BR4) only.
4. `llama-server` on a loopback TCP port with a random API key.

**Trade-offs.** A child process costs a start-up (the model loads once per run, seconds). Built static and
stripped, the Android x86_64 server is one 17.9 MB file (b13269, NDK r29); the published arm64 build, with
its shared libraries, is about 170 MB unstripped. In return, tool calling, chat templates and new model families come from llama.cpp, and Peguwire keeps one
tool loop.

**Rejected approaches.**

- *LLamaSharp*: 0.30 ships no Android runtime, and its pinned llama.cpp lags new model families.
- *Our own binding*: tool-call parsing per family is the part most likely to be wrong, and llama.cpp
  already maintains it.
- *BR4 only*: absent on Linux and on most phones (D54's people would have nothing).
- *Loopback TCP*: any program on the device can reach a loopback port, and `ModelEndpoint` rightly refuses a
  key over plain HTTP; a socket in a user-only folder needs no key.

**Consequences.**

- `ModelTransport` gains a socket transport (`OverSocket`); `ModelBrain` a constructor taking an `HttpClient`
  and a declaration.
- `BrainFailure.Unchecked` is a new typed failure, in words in four languages.
- A head that offers BR6 carries the engine: the desktop from a folder set for the build, Android from
  `-p:PeguwireLocalEngine=<folder>` (debug, D68); shipping it in release packages is a later decision.
- The engine and the model are listed in the third-party notices when they ship.

**Security implications.** No port: the socket is a file in a folder only the person can open (Windows ACL,
Unix mode 0700, Android app-private). The engine reads only the model file; its output is read and dropped, and
Peguwire logs nothing of a request or an answer. The fact check is the last gate before the person, and a failed check
shows nothing of the answer.

**Performance implications.** Desktop S1 (Ryzen 5 7600, 6 threads), in [20](../design/29-companion/20-on-device-brain.md)
§ Results: the 3–4B candidates took 4–8.5 s a turn at the median, the 9B 12–14 s. No phone figure: S2 was
not run on a model that passed (D70).

**Reversibility.** High: the kind `model.local` and the model's file name in the companion's store are the
only names frozen once published, and nothing ships in a release build until the owner decides.

**Review outcome.**

- **Owner:** stopped after S1 (D70, 2026-12-15).

**Outstanding uncertainties.**

- A real phone's speed, memory and heat (S2 ran on an emulator).
- Whether stripping brings the engine to a size the owner accepts in the APK.
- The fact check's reach: number words ("two") and names it has never seen are not caught.
- How the engine ends: on Windows a kill-on-close job ends it even when the app is killed (checked: a killed
  host left no engine; without the job one was left); on a normal exit everywhere the app ends it. On Linux a
  crashed app leaves it running, holding its memory, until it is ended by hand (the agent brain's
  parent-death signal is the fix to copy before BR6 ships there); on Android the system ends an
  app's processes together. Neither of those two was checked.
