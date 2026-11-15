# 08 — Roadmap (Deliverable 8)

Status: **draft (2026-11-08)**. Milestones are ordered by risk, each ends with something runnable.
No dates: one maintainer, the milestones are sized relative to each other (S ≈ days, M ≈ a week,
L ≈ several weeks).

| # | Milestone | Size | Done when | Depends on |
|---|---|---|---|---|
| M0 | Protocol probe | — | **done** (`02` §9): both transports, attach/detach/reattach, terminal survives client restart | — |
| M1 | Terminal-control bake-off | — | **done** (`03`); Devolutions + input-source patch chosen | — |
| M1b | Hands-on checklist | S | keys (Ctrl/Alt/F-keys in pwsh and vim under `?9001h`), mouse, paste, selection, IME, resize, flood, Claude Code and Codex live, all pass or have a filed issue. **Run 2026-11-15** (`03`): all pass with the fixes in #73 (dead keys and Alt+letter were found broken and fixed there); left: IME and Codex (neither installed); the garbled non-ASCII `hc send` was the test shell's, not herdr-core's | person at the keyboard |
| M2 | SDK MVP | M | **done 2026-11-08**: mirror, supervisor, `AddHerdr`, 8 methods, typed payloads, `resize_notifications` ordered with output; 113 tests; probe extended (mirror, supervisor, reattach latency, send, observer resize) and green on both transports | — |
| M2b | Pump and latency | S | **measured 2026-11-08** (`03`): output bounded by construction (synchronous parse, flat memory over 59 MiB); reattach drawn p50 2.8–6.8 ms. Found: UI thread saturates under a sustained flood; frame-paced feeding moves into M3 | M2 |
| M3 | Vertical slice VS1 | M | `07` §2 acceptance passes live, including input echo < 200 ms during a flood (frame-paced feed in the adapter); includes the core-killed-and-restarted case (closes U6 for an external restart). **Done 2026-11-08**: app repo, VS1 path live, flood lag 32–69 ms, tab switch p50 31 ms, reconnect after a lost connection, core restart and core stop/start (U6 closed) | M2, M2b |
| M4 | Workspaces, tabs, splits | L | document `peguwire`, groups, presets, restore on start; conflict retry tested. **Done 2026-11-08** (`07` §2.1): document with unknown fields kept, conflict retry and read-only newer versions unit-tested; groups by label live (a label set by another client regroups at once); presets 1/2/2/2×2; only the visible tab attached; layout restored on start | M3 |
| M5 | Daily-use features | M | new-terminal dialog with templates, mark read, pin, confirmed end/remove, settings, palette. **Done 2026-11-08** (`07` §2.2): also settings (theme, font, hc path, shortcuts), copy/paste, renaming tabs and terminals, the keep toggle; *Restart as shell* dropped (no core method) | M4 |
| M6 | Packaging and first release | M | Velopack installer, app self-update, hc detection and install guidance, licence notices; installed on a clean Windows VM. **Built 2026-11-08** (`07` §2.3): pack script, self-update (ADR-0010, proven on a portable copy), install guidance, generated notices. Left: clean-VM install, signing certificate, app icon, release feed | M5 |
| M7 | Linux and macOS | M | Unix-socket endpoint verified, control renders, installer per OS. **Started 2026-11-08** (`07` §2.4): socket transport tested over AF_UNIX on Windows, Linux and macOS publishes, AppImage packed from Windows, Cmd shortcuts and per-OS fonts. **Linux live** in a Debian 13 VM: probe over the real socket (found and fixed an SDK dispose race), app and AppImage render, take input, detach and reattach. Left: Wayland, a real keyboard/IME and clipboard on Linux, and everything on a Mac | M6 |
| M8 | Remote and machines | M | `machine.list` in the sidebar; connect to `ssh host hc connect` profiles. **Done 2026-11-08** (`07` §2.5, ADR-0011): profiles, one core per window, *Disconnected* waits for *Reconnect*, Machines section with `machine.connect`; live against the Debian VM. Password, passphrase and host-key questions through the app (ADR-0016, 2026-11-12), live from Windows and Linux. Left: a real network | M6 |
| M9 | Docking and polish | L | free docking, drag to split, per-workspace themes, accessibility work. **Built 2026-11-09** (`07` §2.6, ADR-0012): split tree in the document (older builds keep it), up to 8 panes, split/close/resize by toolbar, keys and palette, drag terminals and dividers, workspace terminal colours, accessible names and live regions. Left: drags and a screen reader tried by a person | M6 |

## Parallel tracks

| Track | When | Notes |
|---|---|---|
| Upstream PR to `Devolutions/devolutions-terminal` (input sources) | **filed 2026-11-14** as Devolutions/devolutions-terminal#73; the flood fix (#72), dead keys and Alt+letter under `?9001h` added 2026-11-15 | their CONTRIBUTING needs a NativeAOT publish check first; until merged, ship a pinned private build (ADR-0004) |
| Upstream issue: redraw drain starves the dispatcher under a flood | **filed 2026-11-14** as Devolutions/devolutions-terminal#72, fixed in #73 | `DrainEngineInvalidation` loops at Render priority while output arrives (`03`): Ctrl+C never gets through a flood. Suggest dropping the loop and draining at `Input` priority (measured 2026-11-14: the loop alone is not enough) |
| HerdrNet on NuGet | after M2, before M6 | U8 (trademark wording) checked first; package `HerdrNet`, version = core API version |
| Schema drift watch | each herdr-core release | the probe's `--discover` lists the drift against the vendored document (U7, since 2026-11-15) and `--save-schema` vendors the new one; run the contract test, bump the version (`05` §7). **0.1.19** (2026-11-09): methods, schemas and the protocol README unchanged; HerdrNet 0.1.19; probe green against a 0.1.19 core on Debian 13. **0.1.20** (2026-11-10): `hello` adds `login_session`, `terminal.send` may answer `cancelled`, `terminal.run`'s `env` now overrides the terminal identity (Peguwire sends none, so the core's defaults apply), `server.restart` takes an `environment` (not offered); HerdrNet 0.1.20; probe green on both transports against a 0.1.20 core on Debian 13. After `hc update`, the running cores stay on the old version until `hc server restart`. **0.1.21** (2026-11-14): `hello`, `server.status` and `machine.list` add `keeps_running_after_logout` and `logout_linger_user` (shown since 2026-11-15: a machine or the connected core whose programs stop at logout gets a note with the `loginctl enable-linger` command); HerdrNet 0.1.21; probe green on both transports against a 0.1.21 core on Debian 13, and the app there starts a terminal and finds it again after a restart |
| libghostty-vt view (fallback) | only if triggered | triggers: patch rejected and unmaintainable, width drift visible in agents, control abandoned |

## Gates

- **After M3:** the product shape is proven. If VS1 can't meet the reattach or flood numbers with
  Devolutions, decide on the fallback view before M4, not after.
- **Before M6:** the hands-on checklist and VS1 acceptance re-run on the release build; no copyleft
  code in the dependency list; identities (`com.filiarrochada.peguwire`, `packId` `Peguwire`) final.
