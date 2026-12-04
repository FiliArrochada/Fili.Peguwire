# 0013 — One shared app, a head per platform; heads that cannot reach a core say so

**Status:** accepted, amended by [0014](0014-phones-pair-over-ssh.md) and
[0019](0019-pairing-transports.md) (2026-11-09); built in 0.1.0.

Asked for by the owner. Checked: the desktop head runs as before
against a scratch core (title bar `WM_NCHITTEST` 10 of 10, dialogs as windows); the browser head,
published and served on localhost, shows the app with the banner below and opens Settings and New
terminal as in-view cards (headless Edge); the Android and iOS heads build (an APK; iOS compiles,
running it needs a Mac). No Android emulator on this machine, so the Android head has not run.
Amended by ADR-0014 (phones join a computer over SSH) and ADR-0019 (2026-11-17): no head is gated
any more; the browser reaches a core through a computer's web gateway, which serves it.

**Context.** Peguwire was one desktop project. The owner wants Android, iOS and browser builds from
the same base. Herdr Core listens only on its own machine (a socket or a pipe), and otherwise
through `hc connect` started by the client, locally or over `ssh` (ADR-0011). A browser page can
open none of these; iOS cannot start another program; Android can only with effort that no store
accepts. The core has no TCP or WebSocket endpoint.

**Decision.**

- `Fili.Peguwire` is the shared app, a library: views, view models, connection, settings.
  `AddPeguwire` registers what every head shares, with stand-ins for what only some platforms have:
  `IWindowLauncher` (another core in a new window) and `IUpdateClient` (Velopack).
- `Fili.Peguwire.Desktop` is the desktop head: arguments, the generic host, Velopack, new windows as
  processes. `Fili.Peguwire.Android`, `.iOS` and `.Browser` are single-view heads
  (`BuildSingleView`, `ConfigurePeguwire`).
- The app is one view (`MainView`); the desktop window hosts it. Dialogs open through `IDialogHost`:
  windows on the desktop, cards over the view elsewhere.
- **A head that cannot reach a core says why, plainly, and offers nothing that cannot work**:
  `CoreAccess.Unavailable` fills the connection banner, its button is hidden, and the connection is
  never started. No head pretends to connect.
- The next step for phones is SSH from inside the app to another machine, running `hc connect`
  there (docs/design/15, phase 4). The browser stays gated: reaching a core from a page needs a
  relay, a new server, which is not part of this work.

**Consequences.** The installed desktop executable is `Fili.Peguwire.Desktop` (nothing was published
before). Building the solution needs the android, ios and wasm-tools workloads. Settings showed
desktop-only fields (hc executable, connections) on every head until they were made platform-aware
(now hidden where there is no core of their own, `SettingsViewModel.OnComputer`).
