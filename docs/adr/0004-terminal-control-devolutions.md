# 0004 — Devolutions.Terminal.Control with an input-source patch

**Status:** accepted (2026-11-08); built in 0.1.0.

Hands-on checklist passed 2026-11-15 with the fixes in #73 (IME and Codex still to try). Evidence: the M1 bake-off page, retired 2026-12-04 (in git history as
`docs/design/03-m1-terminal-bakeoff.md`).

**Context.** The terminal view decides the product. M1 compared Iciclecreek (XTerm.NET),
Devolutions, RoyalTerminal (managed and libghostty-vt) and a bare libghostty-vt binding: every
engine reproduced the core's screens; Devolutions rendered best and parsed fastest (295 MiB/s);
Iciclecreek mis-rendered; Royal's managed engine was too slow and its control pulls heavy
dependencies. **No control separated keys, engine replies and focus**, which herdr's attach
contract requires (ADR-0005). herdr-app solves this by owning its view over libghostty-vt
(~6,200 lines of Rust).

**Decision.** Use `Devolutions.Terminal.Control` behind the `ITerminalView` seam, with a small
patch: `ITerminalConnection` gains default-implemented `WriteResponse(span)` and
`bool ReportFocus(bool)`; `TermControl` routes engine replies and focus through them. +29/−3 lines
and 5 tests, all 167 control tests passing. Offered upstream (Devolutions/devolutions-terminal#73,
2026-11-14); carried as a pinned private build until merged. The control's redraw drain shuts out
input under a flood (#72, fixed in the same PR); until then Peguwire feeds once per frame, which works around it.
The hands-on checklist found two keyboard bugs under ConPTY's win32-input-mode, both fixed in the
same PR: dead keys did not compose (“~” then “a” never typed “ã”), and Alt+letter arrived as
Alt+Shift+letter.

**Consequences.** A production-quality control now (rendering, win32-input-mode and kitty keys,
selection, IME, accessibility) for a patch instead of a renderer. Accepted costs: its engine
clusters graphemes where the core (libghostty-vt) does not, so rare emoji sequences can drift; a
single active maintainer; a 12 MB assembly.
2026-12-04: CI and releases still build the patched control, the fork's branch pinned to a commit
(`TERMINAL_COMMIT` in both workflows), and `DevolutionsTerminalView.FeedAsync` yields to the UI
thread every 64 KiB (`FrameBudget`).
2026-12-04: Devolutions merged #73 on 2026-11-29, and the package `2026.3.8` (2026-12-02) carries it;
Peguwire's input-source code compiles against that package with `DEVOLUTIONS_INPUT_SOURCES` set (a
throwaway build, not run). The fork still carries two touch-screen changes upstream does not have
(scrolling, selection and suggestions by finger, and the selection magnifier), never offered upstream.

**Alternatives.** Our own view over libghostty-vt, as herdr-app does (same engine as the core,
no drift; months of renderer work) — **the fallback** if the patch is refused or drift matters.
RoyalTerminal with libghostty-vt (preview, slow first start, SSH/serial/telnet dependencies).
Iciclecreek (rendering defects). Terminal.Gui (a toolkit for apps inside a terminal, not an
emulator).
