# M1 — Terminal control bake-off

Status (2026-11-08): **headless half done; windowed half first pass done; recommendation below
awaits a decision.** Hands-on checklist run 2026-11-15 (below): everything run passes with the
fixes in Devolutions/devolutions-terminal#73; IME and Codex not yet run.
Spike code: `spikes/M1/` (throwaway; `README.md` there says how to run it).

## Candidates

All MIT, all `net10.0`, all on Avalonia 12. Every candidate can be fed from a byte stream it does not
own, which is the hard requirement: the bytes come from a herdr-core attach stream, not a local PTY.

| Control (package) | VT engine | Feed from outside | Publisher, activity |
|---|---|---|---|
| Iciclecreek.Avalonia.Terminal 4.1.3 | XTerm.NET 3.0.2 (managed) | `AttachConnection(IPtyConnection)` / `DetachConnection()` (detach returns the connection, never stops it) | one developer, releases weekly |
| Devolutions.Terminal.Control 2026.3.6 | Devolutions.Terminal.Core (managed, bundled) | `ConnectionFactory` → `IRestartableTerminalConnection` (profile- and restart-oriented) | Devolutions (company) |
| RoyalApps.RoyalTerminal.Avalonia 0.8.0-preview.1 | managed `BasicVtProcessor` **or** libghostty-vt (`Terminal.Vt.Ghostty`) | `AttachEndpoint(ITerminalEndpoint)`, `ITerminalTransport` factory | Royal Apps (company), preview, releases daily |
| Own renderer over DeBlasis.GhosttyVt 1.4.1 | libghostty-vt (native; win-x64, linux-x64, osx-arm64) | we own everything | binding by one developer; engine is Ghostty's |

Dropped: **AgentSpace.Avalonia.XTerm** (its source repository no longer exists), **XtermSharp**
(alpha, no Avalonia 12 control), AvaloniaTerminal / SvcSystems.UI.Terminal / MTerminal (thinner
wrappers over XTerm.NET, which Iciclecreek already represents).

## Method

Each engine sits behind the same four calls (create, feed bytes, collect replies, read the screen
rows). Three measurements:

1. **Screen agreement with the core.** The recorder runs real programs in a scratch herdr-core
   session (`herdrnet-probe`, 120×40), records the attach stream byte for byte, waits until output
   is quiet, then asks the core for its own reading of the screen (`terminal.read`, which herdr-core
   renders with libghostty-vt). Each engine replays the recording in 4 KiB chunks; rows are compared
   after trimming trailing blanks.
2. **Mode and width probes,** protocol-level so they mean the same for every engine: set a mode,
   ask with DECRQM (`CSI ? n $ p`); widths by printing a string and asking for the cursor (DSR 6n).
3. **Parse throughput:** the recordings plus a synthetic agent UI, repeated to 32 MiB, fed in 16 KiB
   chunks at 120×40 with scrollback, Release build, best of 3.

## Results

### Screen agreement (rows equal to the core's)

| Recording | Bytes | XTerm.NET | Devolutions | Royal managed | libghostty-vt |
|---|---:|---|---|---|---|
| pwsh: listings, Format-Table, colours, CJK/emoji, PSReadLine prediction | 15 581 | all | all | all | all |
| vim (Git for Windows), alt screen, `:split` + `:vsplit`, line numbers | 7 899 | all | all | all | all |
| synthetic agent UI (synchronized frames, truecolor, boxes, spinner redraw, OSC 8, wide text) | 9 988 | all | all | all | all |
| `git log --graph --stat --color`, 300 commits | 1 688 354 | all | all | all | all |
| same synthetic UI, raw (no ConPTY), **7-byte chunks**, vs libghostty-vt | 9 695 | all | all | all | all |

Text agreement is not the differentiator: every engine reproduces what the core holds. (Text
comparison is width-blind; widths are probed below.)

### Modes (DECRQM after setting the mode)

| Mode | XTerm.NET | Devolutions | Royal managed | libghostty-vt |
|---|---|---|---|---|
| 1, 25, 1000, 1002, 1003, 1004, 1006, 1049, 2004, 2026, 2048 | yes | yes | yes | yes |
| 1016 SGR pixel mouse | yes | **unknown** | yes | yes |
| 2027 grapheme clusters | yes | **unknown** | yes | yes |
| 2031 colour-scheme reports | **unknown** | **unknown** | yes | yes |
| 9001 win32-input-mode | yes | yes | yes | **unknown** |
| kitty keyboard (push 1, query) | yes | yes | yes | yes |
| XTVERSION | yes | yes | no reply | yes |

libghostty-vt not knowing 9001 is harmless for us: herdr-core announces it in every first paint
(`CSI ?9001h`), so the viewer tracks it itself and encodes keys accordingly.

### Widths (cursor column after printing, 1-based)

| Text | XTerm.NET | Devolutions | Royal managed | libghostty-vt |
|---|---|---|---|---|
| `a中b`, `👍`, `e`+U+0301, `✻`, `⎿`, `❤️` (2027 on) | right | right | right | right |
| `👍🏽` (skin tone), 2027 off | 3 (one wide cell) | 3 | 5 (two wide cells) | 5 |
| `👨‍👩‍👧` ZWJ family, 2027 off | 3 | 3 | 7 | 7 |
| `👨‍👩‍👧` ZWJ family, 2027 on | 3 | 3 | 3 | 3 |

With grapheme mode off, libghostty-vt (and so **herdr-core's own screen model**) counts emoji
sequences per code point, like `wcwidth`; XTerm.NET and Devolutions always cluster. A viewer that
clusters differently from the core and the program drifts the cursor on lines holding such emoji.
**Matching the core's engine is the only choice that cannot drift**, which favours libghostty-vt.

### Throughput (Release, 16 KiB feeds)

| Engine | MiB/s | Managed allocation per MiB parsed |
|---|---:|---:|
| Devolutions | 295 | 622 KiB |
| libghostty-vt | 241 | none (native) |
| XTerm.NET | 193 | 112 KiB |
| Royal managed | **20** | **73 MiB** |

The stream itself is bounded by the core's credit (256 KiB in flight), so ~190 MiB/s and above is
ample. **Royal's managed engine is out** (10× slower, 73 MiB of garbage per MiB); RoyalTerminal stays a
candidate only with its libghostty-vt backend.

### Findings along the way

- **Windows code page.** A program that writes raw UTF-8 bytes to a console still on the OEM code
  page reaches every viewer as mojibake, because ConPTY decodes it; the core's own screen holds the
  mojibake too. Not a viewer bug; launching shells with UTF-8 (`chcp 65001` / `[Console]::OutputEncoding`)
  is a run-option concern for the desktop's "new terminal" defaults.
- **`terminal.read` trims trailing blank rows** and then returns the last `rows` lines, so when the
  bottom row is empty the result starts one line into scrollback. Anything comparing against it
  (tests, the desktop's search-in-screen) must align from the bottom.
- The stream after a program exits ends with `CSI ?1004l CSI ?9001l` (ConPTY resetting modes).

## Interim ranking (engine level)

1. **libghostty-vt** — same engine as the core (no width drift), fast, zero managed garbage, all
   modes but 9001 (handled by us). Reached either through RoyalTerminal's Ghostty backend (control
   ready-made, preview) or our own renderer (most work, full control).
2. **XTerm.NET** (Iciclecreek) — complete modes, fast, small allocations, the simplest seam
   (`AttachConnection`/`DetachConnection` matches attach/detach exactly); always clusters graphemes.
3. **Devolutions** — fastest managed engine, misses 2027/1016/2031, connection seam is the heaviest
   to adapt (profiles, restart).
4. ~~Royal managed~~ — too slow.

## Windowed half (first pass, 2026-11-08)

`spikes/M1/M1.Window` hosts one control per run, attached through HerdrNet to a shell in the scratch
session (`--control iciclecreek|devolutions|royal`). A smoke script typed a directory listing, CJK,
emoji, box drawing and a combining accent into each and captured the window.

| | Iciclecreek | Devolutions | RoyalTerminal (libghostty-vt) |
|---|---|---|---|
| Wiring effort | small (`IPtyConnection`; `PtyExitedEventArgs` has only an internal constructor) | medium (restartable-connection contract, profile object) | medium (transport provider + factory, 9-argument constructor) |
| Rendering of the smoke screen | **wrong**: rows near the bottom overlap stale content while the core's own screen is clean; emoji monochrome | clean; colour emoji; box drawing joins | clean; colour emoji; box drawing joins |
| Start-up | immediate | immediate | first launch showed nothing within 12 s; later launches immediate |
| Typed input after the control attached | **lost on a reattach** (see below) | ok | ok |
| UI lag during the smoke | 0 ms | 0 ms | 0 ms |
| Package weight | light | 12 MB control assembly | heavy: pulls SSH.NET, serial, telnet, PTY transports, shaders |

### The decisive finding: input must be tagged at its source

herdr-core's attach contract (schema/README, "Attach streams") splits what a viewer sends:

- **keys** as DATA (win32-input-mode encoded when the first paint said `?9001h`);
- **focus** as a FOCUS frame, never as `CSI I`/`CSI O` bytes (the core reports focus to the
  program itself when the program asked for it);
- **automatic answers** from the viewer's engine (to queries the core did not already answer) as
  AUTOMATIC_INPUT, "tagged at their source, never by inspecting their bytes".

**None of the three controls separates these.** Each writes engine replies and focus reports into
the same input path as keystrokes (Devolutions `Engine.ResponseReady → TryWriteInput`, focus →
`TryWriteInput("\e[I")`; RoyalTerminal `SendFocusEventIfNeeded → SendInput("\e[I")`; Iciclecreek one
writer stream). Seen live: Iciclecreek sent `ESC [ I` as typed input on attach, and the program
then dropped the commands typed after it.

So whichever control is chosen needs either a patch (all MIT; Royal's processor factory and session
service are injectable, which helps) or our own wiring of engine, keys and focus.

## Recommendation (for decision)

**Target: our own Avalonia terminal control over libghostty-vt.** It is the only path that
satisfies all three constraints at once: the same engine as the core (no width drift, identical
first paints), every input class tagged where it originates (key encoder ours, `OnWritePty` →
AUTOMATIC_INPUT, focus → FOCUS), and no transport baggage. Cost: a Skia cell renderer, selection,
IME and win32-input-mode encoding are ours to write (libghostty-vt brings parsing, screen state,
key encoding for legacy and kitty, and a render-state API).

**Until it exists: Devolutions.Terminal.Control behind the `ITerminalView` seam**, with two small
shims: drop its focus writes (send FOCUS frames from the view's focus events instead) and accept
that its engine replies go as DATA. It rendered best of the ready-made controls and is published by
a company. RoyalTerminal is the alternative stopgap if its libghostty-vt backend's start-up is
fixed, at the price of its dependency weight; Iciclecreek is out on rendering.

### Revised after review (2026-11-08): Devolutions plus an input-source patch

Writing a terminal view is what herdr-app does (≈6,200 lines of Rust over libghostty-vt: replies
from `on_write_pty` → AUTOMATIC_INPUT, UI focus → FOCUS, Ghostty's key encoder plus a 56-line
win32-input module for Escape and modified Enter). The gap a ready-made control leaves is only the
input contract, so the decision is **Devolutions.Terminal.Control with a small upstreamable patch**;
our own libghostty-vt view stays the fallback if width drift or the single maintainer bites.

The patch (local clone of `Devolutions/devolutions-terminal`, branch `feat/input-sources`,
uncommitted; +29/−3 lines plus tests):

- `ITerminalConnection` gains two default-implemented members, so no existing connection changes:
  `WriteResponse(span)` (engine replies; default `Write`) and `bool ReportFocus(bool)` (default
  `false`; `true` means the connection carried focus and the control types no `CSI I`/`CSI O`;
  called on every change, whether or not the program enabled 1004).
- `TermControl` routes `Engine.ResponseReady` through `WriteResponse` and asks `ReportFocus` before
  typing a focus report. All 13 write sites already went through one private `TryWriteInput`.
- `TermControlInputSourceTests`: 5 headless tests (replies routed; replies still typed for a plain
  connection; focus carried and not typed; focus reported without 1004; focus typed for a plain
  connection). Control tests 167/167, Connection tests 140 passed / 12 skipped, warnings as errors.

Wired into `M1.Window` (it builds the clone when present, the package otherwise): live against
hc 0.1.18 the window sent **one FOCUS frame and no `ESC[I`**, and **0 bytes of automatic input**:
on Windows, ConPTY and the core answered every query a test script sent (DA1, DA2, DECRQM, OSC 10/11,
DSR, `CSI 18t`) before it reached the viewer, so the reply path is proven by the unit tests, not live.

Follow-up runs (2026-11-08):

- **Keys reach the program.** Keyboard messages posted to the window produced win32-input-mode
  sequences (16–17 bytes per press and per release, as ConPTY asked with `?9001h`), all sent as
  DATA, and pwsh ran the typed command. (`SendKeys` from another process is blocked by Windows'
  foreground lock; post messages to the window handle instead when automating.)
- **Closing the window crashed the first build**: a lost-focus event arrived after the stream was
  detached, and HerdrNet's send threw synchronously into Avalonia's message loop. Fixed in the SDK
  (sends on a closed channel now return a faulted task; test added, 78 pass) and in the spike
  (no focus or resize after detaching). Four close-and-exit runs since: exit 0, terminal still live.
- **Size churn corrupts line editing.** After many attaches at 120×40, resizes to the window size,
  and the core's own 200×120 while nobody views, PSReadLine redrew a command over a stale row; the
  core's screen held the same mess, so it is not the control. Rule for the desktop: **attach with
  the view's real size** (measure the cell first, never attach at a default and resize after), and
  expect a program's own redraw to go wrong if sizes change under it while detached.

### Flood and reattach (2026-11-08)

`M1.Window --control devolutions --reattach 20 --type "cmd /c type <61.8 MB file of coloured lines>"`
(Release and Debug runs, window 133×38, the patched clone, hc 0.1.18). The window now logs, once a
second, bytes/s, `Environment.WorkingSet`, GC heap and the UI thread's worst dispatcher lag.

- **Output is bounded by construction.** The control has no output queue: `OnOutput` calls
  `Engine.Feed` synchronously under its output lock, and the UI is told through one coalesced
  `Post`. So the sink returns only once the bytes are parsed, `AdvanceTo` follows, and the core's
  credit is the only buffer. 59 MiB went through at 1.4–4.1 MiB/s (ConPTY and `cmd type` are the
  producer's limit) with the working set flat at 223–242 MiB and the GC heap at 23–48 MiB.
- **Reattach (tab switch) is fast.** Detach, attach at the window's size with `history: 500`, first
  paint fed, then the UI thread's next render-priority turn: p50 2.8 ms / p90 6.5 ms / max 8.6 ms
  (Debug) and p50 6.8 / p90 11.2 / max 14.9 ms (Release, a busier moment), against a 150 ms
  target; plus one compositor frame. The SDK part alone (attach → first paint bytes) is 0.4 ms p50.
- **The UI thread saturates during a sustained flood.** Dispatcher lag climbed by ~50 ms each
  second of flood, to 2.1 s, and fell to 0 the moment the output stopped. Cause, from the code: the
  control's `DrainEngineInvalidation` (Render priority) loops while `_invalidationPending` is set
  again, and a flood re-sets it continuously, so lower-priority dispatcher work (timers, posts,
  probably input) waits. Not memory, not scrollback (9,001 lines, full within a second).
  Mitigations: pace feeding to rendered frames in our adapter (feed, wait for the frame, then
  `AdvanceTo`), which moves the backlog into the core's credit; and a fix upstream.
  **Measured 2026-11-14** (upstream 9997fdb, M1.Window, `cmd type` of a 350 MiB file): with the
  stock drain, Ctrl+C pressed after 10 or 30 s of flood never reached the window within 90 s and
  Windows marked it *Not Responding*, though it kept drawing. Removing the loop alone changed
  nothing: Avalonia runs every job above `Input` before reading window messages, and a new
  Render-priority drain is always queued. Removing the loop **and** posting the drain at `Input`
  (or `Background`) priority fixed it: the key reached the window in 13–15 ms, output stopped
  within 1 s, dispatcher lag 1–5 ms, at 1.0–1.6 MiB/s.
- A measuring mistake worth remembering: `Process.GetCurrentProcess().WorkingSet64` on the UI
  thread cost ~300 ms per call on this machine (it snapshots every process) and showed up as
  constant "lag" in every control; `Environment.WorkingSet` is free.

### Hands-on checklist (2026-11-15)

Peguwire Release on a scratch core (hc 0.1.21, Windows 11, Portuguese keyboard), built with
`DevolutionsTerminalSrc` set to a clone of the upstream PR branch (#73, all four commits). A person
did each step; a script set up the terminals and checked what reached the program (`hc read`, vim's
key log, the clipboard, the saved file).

| Step | Result |
|---|---|
| 28 keys in pwsh under `?9001h` (Ctrl, Alt, Shift, F-keys, Home/End, Esc, Shift+Enter, Alt+Enter) | pass, each with the right modifiers |
| AltGr (@ { [ ] } €) and ç, º | pass, with real key presses |
| Dead keys (~ ´ ^ ` then a letter; ~ then Space) | **failed**, fixed in #73: see below |
| vim: F1 F5 Shift/Ctrl+F5 F10 F12, Ctrl+arrows, Home End PgUp PgDn Del Ins, Shift+Tab, Ctrl+Home/End, Alt+X | pass after the Alt+letter fix (below); F10 and Ctrl+F5 each missed once and came on the retry |
| Mouse in vim (click, wheel, right click) | pass |
| Line editing in pwsh (PSReadLine) | pass |
| Mouse selection and Ctrl+Shift+C | pass, clipboard exactly the selection |
| Ctrl+Shift+V of three lines into pwsh | pass |
| 3,000-line paste into vim | pass, every line exact |
| Resize: window 110×37 → 135×27, the shell sees the same; vim follows | pass |
| Ctrl+C during a flood | pass, prompt back 4.7 s after the countdown ended |
| Typing after the flood | pass |
| Claude Code: start-up screen, a prompt and answer, multi-line input, menus and modes, Esc interrupts, scrollback | pass |
| IME (日本語) | not run: no Japanese or Chinese IME installed |
| Codex | not run: not installed |

Two control bugs found and fixed in the same PR (#73):

- **Dead keys did not compose under `?9001h`.** On a Portuguese layout “~” then “a” reached the
  program as two characters, never “ã”. The control encoded the dead key's KeyDown at once, with the
  accent as its character, and the composed character came afterwards as raw text. Fixed by sending
  a text-typing key when its `TextInput` arrives, as a key record carrying that text. After the fix,
  `echo 'Ação é já às 3€, pôr ~til'` typed key by key, with dead keys for every accent, printed
  exactly that.
- **Alt+letter arrived as Alt+Shift+letter.** On Windows, Avalonia gives Alt+X the symbol “X”
  whether or not Shift is held, so vim saw `ESC X`: a `<M-x>` mapping never fired and the key ran
  `X` (delete the character before the cursor). The control now lowercases the letter when Alt is
  held without Shift or Ctrl.

Not the viewer's (seen while testing, outside the checklist):

- Accented text sent with `hc send` from the test script's Git Bash arrived as “Ã§Ã£o Ã© â‚¬”. Not
  herdr-core's (checked 2026-11-15): the same `hc send` from pwsh reaches pwsh as the right code
  points (ç ã é €), so raw text through the core is intact, and so is a paste, which takes the same
  path. The text was already garbled in the command line handed to Git Bash; drive accented input
  from pwsh.
- After the window is made larger, the shell's text does not move down to fill the new rows: the
  console adds the rows at the bottom. Likely ConPTY's behaviour, not checked against another terminal.

Without `DevolutionsTerminalSrc` the build uses the published control package, which has none of
#73: no input sources, the starved drain, and both key bugs.
