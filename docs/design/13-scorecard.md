# 13 — Scorecard (Deliverable 13)

Status: **re-scored 2026-11-08 after M3–M5, most of M6, M7's Windows and Linux parts, M8 and M9** (first
scored after M0–M2b; the earlier totals are kept in §3). Scores are 1–5 (5 = fully met and proven). "Evidence"
points to what proves the score; "Gap" is what would raise it. Re-score before the first release.

## 1. Against the brief's requirements

| Requirement | Score | Evidence | Gap |
|---|---|---|---|
| Talk to Herdr Core without its desktop app | 5 | M0 probe, both transports, hc 0.1.18 (`02` §9) | — |
| Persistent terminals; closing the app ends nothing | 5 | App close, pane and tab close and tab switches only detach (logged, `07` §2, §2.1); a stopped core is never started on its own (ADR-0009 amendment); `terminal.kill`/`rm` are reachable only from the two confirmation dialogs, and the live logs hold them only after a confirmed click (`07` §2.2) | — |
| Reattach after restart | 5 | M0: reattach 0.6 ms, reconnect 1.6 ms (direct); supervisor reconnects with backoff (tests, live); tab-switch reattach drawn in p50 2.8–6.8 ms, max 15 ms (M2b) | — |
| Interactive terminals (keys, mouse, paste, IME) | 4 | hands-on checklist (M1b, 2026-11-15, `03`): keys in pwsh and vim, AltGr and dead keys, mouse in vim, selection and copy, multi-line and 3,000-line pastes, resize, Ctrl+C in a flood, all by a person; engine replies and focus routed by source (patch tests); dead keys and Alt+letter needed fixes, now in the upstream PR (#73) | IME untried; the keyboard fixes ship only in the patched build until #73 is merged |
| Agent status | 4 | status only from OSC 7501 (ADR-0007); display rules, unread dot, tab badges, window-title count and mark read (1 s of focus, or explicit) built and unit-tested; pin live; Claude Code runs live (M1b: rendering, prompts, menus, Esc, scrollback) | status from a program that reports 7501 not yet watched; Codex not run |
| Workspaces, layouts, tabs | 5 | M4 live (`07` §2.1): document `peguwire`, groups by label (a CLI label regroups at once), only the visible tab attached, restore on start; conflict retry, unknown fields and newer versions unit-tested; tab and terminal names live; M9 (`07` §2.6, ADR-0012): free split tree (older builds keep it), split/close live with only the changed pane detaching, drag and resize edits unit-tested, workspace colours live; the same layout seen from the Linux app and the Windows app (`07` §2.5) | drags by hand untried |
| Backpressure under floods | 5 | SDK credit end to end; stalled stream doesn't block others (tests); 59 MiB flood with flat memory (M2b); the frame-paced feed keeps UI input lag at 32–69 ms through it (M3) | — |
| Protocol versioning | 4 | generation check, `RequiredMethods`, schema contract test, open word sets as strings | live `rpc.discover` diff (U7) |
| Remote cores | 4 | Profiles over `ssh … hc connect` live against a Linux VM: list, attach, typing, shared layout, a cut line held until *Reconnect* (no core started unasked), the core's own machines listed and dialled again on request (`07` §2.5, ADR-0011); supervisor rule unit-tested | a real network (latency, drops) and SSH that prompts untried |
| Cross-platform | 4 | Linux live (`07` §2.4): SDK probe over the core's real socket, the app and its AppImage on Debian 13/X11 (render, input, UTF-8, detach on close, reattach on reopen); osx-arm64 publishes; Cmd shortcuts and per-OS fonts unit-tested | nothing on macOS (packs only on a Mac); Wayland and a real keyboard/IME on Linux untried |

## 2. Against quality attributes

| Attribute | Score | Evidence | Gap |
|---|---|---|---|
| Correctness of the protocol layer | 5 | 123 tests on `FakeCore` (two over a real AF_UNIX socket) incl. S6 race, cancellation, connection loss, dispose during a read, a command connection waiting for the person after a loss, the mirror's event table, supervisor fallback and reconnect, RESIZE ordering; probe green on both Windows transports and on Linux's real socket (where it caught the dispose race) | — |
| Simplicity | 4 | one SDK package, one app project, feature folders, no event bus, no HTTP | the split/workspace UI is the complex part; kept to presets |
| Testability | 4 | protocol pure over a duplex stream; `ITerminalView` seam; 133 app tests (split tree, geometry, drops, reading order among them): display rules, list sync, layout document and store, placement, grouping, seen tracker, new-terminal dialog, palette, shortcut map (both platforms), settings (and two windows writing them), names, updates, hc choice, command lines, profiles, machines, the disconnected banner | no headless UI test; `MainViewModel` itself untested (needs a fake supervisor) |
| Performance | 4 | reader loop never waits on consumers; Devolutions engine ~295 MiB/s (M1); attach 1–17 ms, tab switch to paint p50 31 ms, layout writes 3–5 ms; flood input lag 32–69 ms (M3) | working set ~300 MiB with three panes, not looked into |
| Security | 4 | no TCP listener, no forwarding of the raw API, argv not shell strings (profile commands are split, never run by a shell), no bytes/params in logs and no command arguments (a command transport logs only its program); app shortcuts must carry Ctrl or Alt and ending a program cannot get one | a chosen hc is only checked by name and existence (no signature check); builds and updates are unsigned until a certificate exists |
| Maintainability / replaceability | 4 | terminal control behind a seam with a written fallback (ADR-0004); hand-written models checked by contract test | single maintainer of the control; patch not upstream |
| Interoperability with other Herdr clients | 5 | shared `herdr.seen`/`herdr.pinned` labels; last-active-viewer sizing respected; `resize_notifications` live (observer saw another viewer's sizes in order) | — |
| Licensing hygiene | 5 | app all rights reserved, SDK MIT, Devolutions MIT, core Apache-2.0 not shipped; `THIRD-PARTY-NOTICES.md` generated from what the build ships (58 components, licence and notice texts), shipped and shown in *About* | the theme package declares MS-PL and OFL-1.1 parts beside MIT/Apache (its notices say which); MS-PL is file-level and allows binary use, but confirm before release. Velopack's native updater's own dependencies are not listed by its package |
| Documentation | 4 | research, two PIA passes per product, final architecture, SDK API, ADRs 0001–0012 (the pane limit is in 0012), UX with two passes, scope with live results per milestone, roadmap, blueprint | an ADR for unread-on-focus, which holds in code |

## 3. Totals and reading

- Requirements: **45 / 50** (44 before the hands-on checklist, 43 before M9, 41 before M8, 40 before the Linux run, 39 after M5, 36 after M2b, 34 before). Attributes: **39 / 45** (38, 36).
- The app exists and carries the design: persistence, reattach and flood handling are proven live;
  workspaces and the daily-use actions work against a real core.
- Weakest: IME and live agents reporting real 7501 status, macOS, packaging. The hands-on
  checklist passed (2026-11-15) with the control fixes offered upstream.
- **Not production-ready** until M6 is finished (clean-VM install, signing, icon, release feed) and
  the release build carries #73's fixes; §1 rows 4 and 5 are the ones to watch.

## 4. Risks scored

| Risk | Likelihood | Impact | Trend |
|---|---|---|---|
| Upstream reshapes or rejects the input-source patch | medium | low (carry it) | — |
| Devolutions pump unbounded → memory under flood | — | — | closed: parsing is synchronous, memory flat (M2b) |
| Control's redraw drain saturates the UI thread under a flood | high (measured) | low now | fixed in the app (frame-paced feed, M3); upstream issue still to file |
| Width drift on emoji (grapheme clustering) | low | low | — |
| Core protocol changes before 1.0 | medium | medium | contract test catches it |
| PSReadLine redraw after size churn | high when sizes churn | low with attach-at-real-size | mitigated by ADR-0008 |
