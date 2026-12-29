# AGENTS.md

Guidance for coding agents in this repo. The workspace `AGENTS.md` one level up still applies.

## What this is

Peguwire, an Avalonia 12 desktop viewer for Herdr Core, over the `HerdrNet` package (nuget.org,
its version in `Directory.Packages.props`). What is built, area by area, is `docs/built.md`; what is
left is `docs/plan.md`; `docs/README.md` maps the rest (`docs/design/`, `docs/adr/`, the guide, the
release notes, `docs/live-testing.md`). The architecture is `docs/design/04-final-architecture.md`.

**Shape** (`docs/design/15`; macOS and iOS wait for a Mac): **`src/Fili.Peguwire` is what the app
knows and decides, and never references Avalonia**: connections, terminals, workspaces, pairing,
settings, sessions, updates, voice, agent setup, the companion, new terminal, saved templates, the
Pasture and Valley and their view models, `MainViewModel`, the Pasture's looks as chosen (`PastureLooks`), the panes
(`TerminalSession`, `TerminalPaneViewModel`, `ITerminalView`, whose `Visual` only the GUI looks
inside). **`src/Fili.Peguwire.GUI` is the shared graphical app over it**, a library: views, the
theme, the terminal control (`DevolutionsTerminalView`; what a view does to its control is
`TerminalControl`), pixel art, the Pasture's drawing and colours (`PastureColours`), and anything else that needs Avalonia. A file that needs none of that belongs in `Fili.Peguwire`. Both use the same namespaces (`Fili.Peguwire.Terminals`, …), folder by
folder. The plain project reaches the UI thread only through `IUiDispatcher` (`AvaloniaUiDispatcher`
is the GUI's). The release feed's `UpdateUrl` metadata is on `Fili.Peguwire`'s assembly, where
`GitHubReleases` reads it; the GUI's resources are `avares://Fili.Peguwire.GUI/…`. In the GUI,
`AddPeguwire` registers what every head shares, with stand-ins for platform services
(`IWindowLauncher`, `IUpdateClient`). `src/Fili.Peguwire.Desktop` is the desktop head (`Program`,
`VelopackUpdateClient`, `ProcessWindowLauncher`, the manifest, the licence files).
`Fili.Peguwire.Android`, `.iOS` and `.Browser` are single-view heads
(`PeguwireServices.BuildSingleView` + `ConfigurePeguwire`, ADR-0013) that reach a core only by
joining a computer (`ComputerPairing`). The solution builds every head, so it needs the android, ios
and wasm-tools workloads. Anything that starts a process, uses Velopack or needs `Avalonia.Desktop`
belongs in the desktop head (or a desktop-only `.Host` project), behind an interface in the base.

**The app is `MainView`** (a `UserControl`); `MainWindow` only hosts it on the desktop. `MainViewModel`
reaches it only through `IShellView` (dialogs, questions, theme, focus, clipboard), which the view attaches
once (`MainViewModel.Attach`); tests attach a `RecordingShellView`. **Dialogs open
through `MainView.Dialogs` (`IDialogHost`), never `new Window` / `ShowDialog` in the base**:
`WindowDialogHost` on the desktop, `OverlayDialogHost` (in `DialogLayer`) where there is one view. A
dialog's content is a `UserControl` (`NewTerminalView`, `SettingsView`, `AboutView`) or built in code,
and takes the clipboard, file pickers and launcher from `TopLevel.GetTopLevel(this)`.

## Commands

Build and test through the workspace's `dt.sh` (`dt.sh build|test Fili.Peguwire.sln`); it detects
Microsoft.Testing.Platform (`global.json`). The repo-specific forms:

```powershell
dotnet test --project tst/Fili.Peguwire.CoreTests                            # the UI-free libraries alone (C12): no Avalonia, seconds; mutation testing runs here
dotnet test --project tst/Fili.Peguwire.UnitTests                            # as CI does: no workloads needed (also tst/Fili.Peguwire.ViewTests)
dotnet test --project tst/Fili.Peguwire.UnitTests -- --filter-class "*ChordMapTests"   # one class (--filter-method for one test)
dotnet run --project src/Fili.Peguwire.Desktop -- --session <scratch> --log <file> [--settings <scratch settings.json>] [--hc <path>] [--log-level detailed]
dotnet run --project src/Fili.Peguwire.Desktop --launch-profile Demo         # demo core "peguwire-demo", filled first
dotnet build src/Fili.Peguwire.Android     # also .iOS (compiles on Windows; running needs a Mac) and .Browser
dotnet run build/pack.cs -- [--runtime win-x64|linux-x64] [--update-url <feed>] [--terminal-src <clone>]   # artifacts/ (gitignored); osx-* only on a Mac
dotnet run build/notices.cs -- [--head Desktop|Browser|Android|iOS]           # all four after any dependency change
dotnet run --project src/Fili.Peguwire.Transport.Relay.Server --launch-profile "Local relay"   # a relay on 127.0.0.1:8080, development key
dotnet run build/relay.cs -- [--version <v>] [--site none]                    # the relay's binaries, artifacts/relay
dotnet run build/reporters.cs -- [--runtime <rid>]                            # this system's reporter; needed once before Settings › Agents in a dev build
dotnet run build/release-notes.cs -- --version unreleased                    # check docs/versions/unreleased.md
dotnet run build/bump.cs -- --version <v>                                     # the next version: notes page, row, <Version>, fresh unreleased.md
```

`-p:DevolutionsTerminalSrc=<clone>` (or `pack.cs --terminal-src`) builds the terminal control from a
local clone, only to work on the control. Live runs, the demo, packed builds, UI automation, phones,
the browser head and Remote Desktop: `docs/live-testing.md`.

## How to

- **Add a setting:** a nullable `init` property on `AppSettings` (null = default, so older files
  read), the field in `SettingsViewModel` (read from `current`, written in the saved record) and
  `SettingsView.axaml`, and list it in `SettingsFlow.Save`'s `with { … }`, or the Settings
  window drops it. A collection needs a fill-in in `SettingsStore` for files that lack it.
- **Add a view test:** an `[AvaloniaFact]` in `tst/Fili.Peguwire.ViewTests/ViewTests.cs`, a theme
  through `App.ApplyTheme`, the view built as its neighbours do; `PEGUWIRE_CAPTURE=<folder>` saves
  each view as a PNG and `spoken-main.txt`, the automation tree a screen reader reads. Every window
  left open when a test ends, passed or failed, is closed by `OpenWindows` (`ViewTests.DisposeAsync`): one
  run shares a process, and open windows keep their drawing surfaces (a failing run peaked at 2.7 GB
  without it, 0.9 GB with). A new test class that shows windows calls `Track` and `CloseAllAsync` too.
- **Add an agent adapter:** `src/Fili.Peguwire.Command/Reporting/<Agent>Adapter.cs` (`IAgentAdapter`:
  numbers and ids only; `FailedCall` only from a stated failure), listed in `Reporter.Adapters`; its
  `SetupAgent` value and its `SetupKind` row in `AgentSetup/SetupKinds.cs` (title, folder, settings file,
  its insert-only plan from `SetupPlans`' helpers, which must deliver `TurnEnds`); its `AgentKind` in
  `Fili.Peguwire.Agents/AgentKinds.cs` (command line, session id shape, what its reporter counts); and,
  if it reads skills, its name in `AgentSkill.Agents`. `AgentKindsTests` and `SetupKindsTests` fail until
  the adapters, the setup rows and the kinds name the same agents. Tests beside `ClaudeAdapterTests` and
  in `SetupPlansTests`, and its lines in `SetupKindsTests`; update `docs/built.md`'s *What each agent reports*.
- **Add a pairing way in:** project `Fili.Peguwire.Transport.<Type>` (referencing only
  `Fili.Peguwire.Transport`: its code kind, carrier, `IPairingTransport`), the giving side in
  `.<Type>.Host` (`IPairingMethod`); register the method in the desktop's `Program.cs` and the
  transport in every head that can run it; both in the solution's `transports` folder.
- **Cut a release:** check the notes (`release-notes.cs -- --version unreleased`), run `bump.cs`; the
  owner commits on master, pushes tag `v<v>` and approves environment `release` if it asks. A failed
  release is fixed by the next version, never by moving the tag.

## Rules

- **The app never ends a program.** No `terminal.kill`, `terminal.rm`, `server.stop` or
  `server.restart` except behind an explicit, confirmed user action (ADR-0009); closing a pane,
  switching workspace or closing the window only detaches. Kill and rm go only through
  `ITerminalActions`, called only by `TerminalLifecycle.EndConfirmedAsync`/`RemoveConfirmedAsync` from
  `MainView`'s confirmation dialogs: never a chord or palette entry. Two exceptions (owner):
  *Start again* rm's the ended record it replaced once the new terminal runs (`StartAgainCoreAsync`,
  rm only); *Start fresh* kills the old terminal once the fresh agent is `Outcome.Ready`
  (`StartFreshConfirmedAsync`, kill only, as its confirmation says). Every removal is told to
  `RemovalWatch` first (`TerminalLifecycle.RemoveOnAsync`); it only reports, never changes what is removed.
- **Never log terminal bytes or call parameters.** Addresses, sizes, timings and counts only.
- **Pairing: one project per way in** (ADR-0019). `Fili.Peguwire.Transport.<Type>` is the client and
  references only `Fili.Peguwire.Transport` (contracts, `PairingLink`, `PairedMachine`, `ComputerCertificate`,
  `DeviceTokens`, `StreamBridge`; no UI), never the app; `.Host`/`.Server` is a side one end runs (a
  `.Host` may reference the app). `Fili.Peguwire.Translations` references nothing. The app's
  `Pairing/` stays transport-neutral: nothing SSH lives there. Codes are
  `peguwire-pair:1:<kind>:<base64url JSON>`; a kind is a string each transport names (`SshCode.Kind`,
  `WebCode.Kind`), never an enum, and never changes once published. Show a computer by
  `PairedMachine.Reach`, never `User@Host`. A device's arrival document `peguwire.dev.<pairing id>`
  (`DeviceArrival`) is frozen. A computer dialled directly and not reached throws
  `UnreachableException`, never `HerdrCoreUnavailableException` (that one means *Herdr Core stopped*).
  The QR code stays in each `.Host`: QRCoder brings System.Drawing.Common, which no phone or page may carry.
- **The web gateway** (`WebGateway`, `.Transport.Web.Host`) listens only while a device is let in
  that way. Every socket needs a device token (`?token=`); settings keep its SHA-256 (`WebDevices`),
  compared in constant time. It runs only `hc connect` and logs no token, query or byte. TLS only,
  with a `ComputerCertificate` kept in the secret store (store the PKCS#12 bytes as made: a key loaded
  back is not exportable on Windows); `WebCarrier` accepts only the pinned certificate. Unpair closes
  sockets with 4001 (`WebCode.UnpairedCloseStatus`, frozen); never forget a computer on any other
  close. It serves the browser head from `browser/` (`SitePages`; only `pack.cs` puts it there).
  **Tests bind 127.0.0.1 only** (`WebGateway.StartAsync(IPAddress.Loopback, …)`), or Windows asks for
  firewall permission.
- **The relay** (`Fili.Peguwire.Transport.Relay.Server`, docs/relay.md) references nothing of the app
  (`RelayProtocol` and `RelayAddress` spell the same paths, tested one against the other) and logs no
  key, room or byte. Its binaries are **not trimmed**: trimming removes a type Kestrel loads, silently.
  In the browser, `ManagedRelayTls` (`.Relay.Browser`, BouncyCastle) replaces `SslRelayTls`: a page
  cannot block, so close its stream with `DisposeAsync`, never `Dispose`, and call BouncyCastle's
  protocol object only under a lock.
- **Remote Desktop** (`.Transport.Rdp*`, Windows both ends): `RdpWire` and `RdpPipeBridge` compile into
  the NativeAOT plug-in `PeguwireRdp.dll`, so keep them free of anything but the base library.
  `RdpPlugin` copies the DLL to a folder named by its hash before registering it, so an update never
  finds it locked by an open mstsc.
- **Pairing over SSH** (ADR-0014, design 17): a paired device's key may only run `hc connect`. The
  line Peguwire writes is `restrict,command="<hc> connect --session <s>"`, written last, tagged
  `peguwire-device:<id>:<name>`; never touch a line without that tag. An administrator's line on
  Windows goes to `administrators_authorized_keys` (`AdminKeysScript`, one UAC step) and runs
  `Fili.Peguwire.HcConnect.exe` by `BridgeCopy.HelperExecutable`, never through the `current`
  junction (ADR-0022). The private key leaves the computer only in the link and on the joining device
  lives only in `ISecretStore` (`DesktopSecretStores` on the desktop), never in settings or logs. The
  joining device accepts only the server key from the link; a link only fills in the dialog.
- **Every user-facing string is in `Fili.Peguwire.Translations`** (`IMessages`, `Area_Thing`, one file
  per initial). Add the property to `Interfaces/Messages/IMessages.<initial>.cs` and to all four
  `Languages/{English,Portuguese,Spanish,French}/<Language>.<initial>.cs` (the build fails otherwise;
  a format string keeps English's placeholders, tested). Views use `{loc:Localize Key}`
  (`xmlns:loc="using:Fili.Peguwire.Localization"`), code `Tr.Key`/`Fmt`/`Count` (`using static
  Fili.Peguwire.Localization.Texts;`), never a literal. A test switching `Localizer.Instance` joins
  collection `LanguageSwitch`. Portuguese is European (definições, ecrã, ficheiro); French puts a
  no-break space U+00A0 before `:` `;` `?` `!`. Never translated: the wordmark, Herdr Core's words,
  commands, paths. No placeholder on a usually-filled field: the theme floats it as a label.
- **App chords are taken in a tunnel `KeyDown` on the main view** (`MainView.OnChord`), marked
  handled so the program never sees them; what each does is `MainViewModel.ChordAction`. The bindings are `ChordMap` (defaults plus `settings.json`
  overrides); every one needs Ctrl or Alt, and ending or removing a terminal is never one. Keys outside
  the GUI are `Chord`/`ChordKey`/`ChordModifiers`, Avalonia's names and numbers, so the GUI converts by
  cast (`ChordInput`); `Chord.Parse` reads saved text exactly as `KeyGesture.Parse` did, and
  `ChordKeyTests` holds both to Avalonia's.
- **What differs per OS lives in `PlatformDefaults`**: on macOS the shortcuts default to Cmd. Code and
  tests that depend on the platform take it as a parameter (`mac:`) so they pass on every OS.
- **A sheep is a logical agent** (ADR-0024): its id rides on label `peguwire.sheep`, what it is lives in
  core document `peguwire.flock` (`FlockDocument`, one per `Machine`); both names, every field and
  every look word are frozen once published. Ids derive from the terminal (address, start time), so
  viewers agree. Numbers, ids and the person's own words only; never anything an agent said.
- **Saved templates are core document `peguwire.templates` on every computer** (design 33 §4.5;
  `Templates/SavedTemplates.cs`): name and fields frozen once published. Copies are merged per id
  (`SavedTemplatesDocument.Merge`), which must give the same document whichever copies meet in
  whichever order, unknown fields included, or two computers rewrite each other forever. A deletion
  stays a marker; a copy a newer build wrote, or one this build cannot read, is never written.
- **New terminal › Agent shows the line before it runs** (`AgentStart.Plan`, quoted by
  `ShellCommand.CommandLine`); a task the shell would read goes into `.peguwire/task-….md` through the
  core, never escaped by guess. A task only for agents proved to take one (`AgentRow.PromptChecked`).
- **Display names live in the layout document** (`names`, by address): the core cannot rename.
- **Unread clears on focus, not on attach** (ADR-0017): `SeenTracker`, 1 s of keyboard focus.
- **Live runs use a scratch `--session`**, never the person's own core (`docs/live-testing.md`).
- **Status comes only from what the program reported** (OSC 7501) and the `herdr.seen` /
  `herdr.pinned` labels (`TerminalDisplayRules`, ADR-0007). No status is "no status", never "idle".
- **Agents report through the `peguwire` command** (`src/Fili.Peguwire.Command`, ADR-0023; built.md
  *The `peguwire report` reporter*). It puts label `peguwire.agent` (`AgentRecord` v1) on
  `HC_TERMINAL_ID` through `hc label`; an agent whose hooks run in a shared daemon
  (`IAgentAdapter.Shared`: Hermes, Cline) inherits another terminal's variables, so its terminal is the
  one running it (`ClientTerminals`), and with none or two nothing is labelled, never a guess. **Formats live only in `src/Fili.Peguwire.Agents`** (references
  nothing, AOT-safe, one source-generated `AgentJson`): never spell a field name by hand. A field is
  added, never renamed or retyped (`AgentContractTests`); reading is lenient per field (`Lenient.cs`).
  **Numbers and ids only**: never a prompt, message, title or path; a non-id session or model is
  dropped (`Reporter.Id`), and `project`/`tree` are HMAC ids (`ProjectId`). **A hook call always
  exits 0, prints nothing and ends within `Program.HookDeadline`**: agents read hook output as
  instructions. The one exception (D83, C9): Claude Code's `Stop` and Copilot's `agentStop` with mail
  waiting print it as a `block` answer (`Reporting/TurnEndMail`), taken out of the mail before printing,
  so it is handed over once; another agent gets delivery only after a spike proves it takes it as data. Frozen once published: `peguwire.agent`, `PEGUWIRE_FROM`, `peguwire.sha256`. It is
  **NativeAOT** (no reflection; `PublishTrimmed` on in its own project). Records live in `RecordStore`,
  never the shared `/tmp`. `FailedCall` counts only a failure the payload states. Never count
  Gemini's `PreCompress` (it fires every turn).
- **Set up reporting only inserts text** into an agent's settings (`AgentSetup/`, design 22): never a
  rewrite, so Remove gives the file back byte for byte; a file that would need rewriting is refused.
  An outdated setup is re-planned (`AgentSetupService.UpdateOf`), never inserted into. The change is
  shown and confirmed first, and a file changed since it was read is not overwritten. Everything
  goes through that computer's core (`file.*`, `machine.exec`); Peguwire refreshes only its own
  reporter copy (`ReporterRefresh`), never an agent's settings. Peguwire's MCP server (`AgentMcp`, D104)
  goes in the same way: one server, `peguwire`, first in Claude Code's `mcpServers` in `~/.claude.json`,
  written exactly as Claude Code's `JSON.stringify(…, null, 2)` would, or its rewrite at every start
  changes it and Remove can no longer find it; the edit is anchored on the text around the insertion.
  Further agents follow one at a time (D106), each in the shape its own `mcp add` writes, seen live
  first (Codex: `[mcp_servers.peguwire]` appended to `config.toml`; Gemini CLI: first in `mcpServers` of
  its `settings.json`, as `gemini mcp add` writes it; OpenCode: first in `mcp` of `opencode.jsonc`, else
  `opencode.json`; Copilot CLI: `mcp-config.json`, which Peguwire makes, as Copilot would, when it is
  missing, and deletes again on Remove; Kilo as OpenCode, Qwen Code as Gemini CLI, each in its own
  folder; Droid, Cline, Kiro, Cursor, Pi and OpenHands in their own `mcp.json`, made as the agent makes it
  when missing; Junie and Kimi as their documentation gives, Junie's `mcp` folder made and recorded
  (`SetupRecord.MadeFolder`) so Remove takes it away again while empty; Grok as Codex with
  `enabled = true`; Vibe a `[[mcp_servers]]` entry, Reasonix a `[[plugins]]` one; Antigravity in its
  `mcp_config.json`, keys in name order, an empty file filled whole and emptied again; Hermes and Goose in
  YAML, only our entry's lines, never a YAML rewrite, taken out by `McpSettings.Out`). An agent that
  rewrites its file whole (Droid, Cline, Kiro, Pi, OpenHands, Grok, Hermes, Goose, Antigravity) keeps ours only if ours is written
  exactly as its own writer writes one: never reformat a server shape without seeing that agent's rewrite
  again. `McpSettings.OneServer` checks it, and
  `McpSettings.Alone` takes out just Peguwire's server from a list the agent has since added to.
- **Alerts speak in the window first; the system only while it is out of sight** (built.md *Alerts*).
  `AgentAlertWatch` announces only changes seen happening, never state found at start. System
  notifications are off by default on a computer, on on a phone (`ISystemNotifications.OnByDefault`),
  withdrawn only on `AgentAlertWatch.Answered`. `NotificationLink` (`filiarrochada-peguwire`) may only
  bring the window forward and open a listed terminal; the desktop takes `--open` only as its whole
  command line. "Rate limited until" comes only from `AgentReport.RateLimitedUntil`. Frozen: the
  scheme, app id `FiliArrochada.Peguwire`, Android channels `agents`/`background`.
- **Core document `peguwire.history` is written only by the reporter** (name and fields frozen;
  `History.Budget`). The app never writes it: `Sessions/HistoryArchive` copies entries into
  `history/<core id>.json`, keyed by agent, session **and start**, so a restarted session is a second
  entry. `Sessions/AdviceLog` (design 28) only records advice, never changes what it does; a new kind
  goes in `AdviceKinds` and `AdviceWatch.Seen`.
- **The app types into an agent only after a confirmation that shows word for word what it will
  type** (`Terminals/StartFresh`, its `Plan`). A shell command goes through `ShellCommand.CommandLine`,
  which refuses (null) an argument the shell would read as more than text, never escaping by guess.
  Peguwire checks only that the handoff file exists (`ITerminalActions.FileExistsAsync`) and never
  reads, copies or keeps it. Never `force` a send, and never type or press a key in an agent's prompt:
  Claude Code's prompts are menus whose Enter takes the highlighted option. A companion's answer types
  nothing: `ConsentGate` re-checks live (`AnswerCheck`) and only focuses the pane
  (`MainViewModel.GoAnswerAsync`).
- **The companion is on in every desktop build** (design 29, D71), and on the phone and the page only with
  `-p:PeguwireCompanion=true`: without it, `CompanionOptions` is unregistered and `MainViewModel.Companion` null. Its store is
  `CompanionSetup.DesktopRoot`, user-only, never roaming; if that fails, there is no companion. Only
  the person writes notes; a conversation never keeps a tool's arguments or results. Every real Claude
  turn is counted. `--companion-script <file>` adds a scripted brain for acceptance runs;
  `--companion-microphone <folder>` hears recorded phrases (D75: Whisper where Windows lacks the language, and on Linux, whose microphone is `AlsaMicrophone`). BR6 (ADR-0032,
  on hold, offered to no one) runs llama.cpp's `llama-server` only on a socket in that folder
  (`--companion-engine <folder>`), and shows no answer `FactCheck` cannot trace.
- **A terminal's state looks the same everywhere**: `Icons/StateArt` in a `PixelIcon`
  (`ShellConverters.StateBrush`), a shape per state, the word always its tooltip and accessible name.
  Only working and needs-you move, on `PixelMotion`, and motion follows the system unless Settings ›
  Motion says otherwise. Visual work is logged in `docs/design/14-ui-refinement.md`.
- **Sizes, radii and the scrim are tokens** (`Themes/Tokens.axaml`, `Themes/PeguStyles.axaml`) or the
  theme's (`FiliCornerRadius`, `FiliCaptionFontSize`): no literal font size, radius, font family or scrim
  colour in a view; a view built in code reads them through `TokenOf` (`TokenTests` scans `src`). Stale and ended rows dim through `stale`/`ended`, never `Opacity` on text (`docs/design/18`).
- **Colour that tells workspaces and computers apart comes from `IdentityPalette`**, never a status
  colour; its count stays `MachineBadge.Accents`.
- **Width and input are separate** (`MainView`): `compact` (< 760 px) is the drawer and one pane at a
  time (`MainViewModel.OnePane`, which never edits the layout document); `touch` is target sizes, the
  key row and always-shown row menus. A touch press never starts a drag.
- **Icons are `PathIcon`s with `Data="{icons:PeguIcon Kind}"`** (`PeguIcons.Get` in code). **An
  icon-only button always has `ToolTip.Tip` and `AutomationProperties.Name`** (`IconTests`). **A button with words leads with an icon** (D96): a common action is an icon button, any
  other an icon beside its label (`start-icon`; `DialogParts.WithIcon` in code, which names it too); words
  alone only for the touch key row's caps and a button that is the item itself (`IconTests.No_button_is_words_alone`). **Pixel
  art is for states, the Pasture and the companion's shepherd only** (owner; ADR-0021,
  `Companion/ShepherdPicture`); a count shown as a picture keeps its words as tooltip and name.
- **The Pasture or the panes, never both** (owner; design 20): `MainView` swaps them while
  `MainViewModel.ShowsPasture`; any `Show`/`ShowLoose` brings the panes back. Never a Pasture window.
- **The Pasture is the cutaway** (design 31; owner, 2026-12-12): `ValleyStudyView` hosting
  `ValleyCutawayView`, the same on every head and in release builds; `MainViewModel.Valley` always
  exists. There is no other layout and no switch to one; the Pasture grows from the cutaway. Its
  sprites are free CC0 sheets only, catalogued in `PastureSprites` and credited in `ASSET_CREDITS.md`
  (both tested); looks come from palette swaps of the sheets (`PastureDyes`), never new
  art per combination. High Contrast shows the words alone. A look is never said to a screen reader; a
  fact always is. **A yard's sheep stand on the fence's tiles, one each** (`HutYard.Tile`), with the
  terminal's own state icon on its corner, and move with its state (`PenSheep`, on `PixelMotion`):
  working grazes, needs-you paces two steps each way, and **done hops three times every 5 s** (owner,
  2026-12-13: the one state that moves without needing you); the rest stand. No move leaves its tile.
- **Attach at the measured size** (ADR-0008): `TerminalSession` measures the view before attaching.
- **Input is routed by source** (ADR-0005): `ITerminalView.Typed` → DATA, `Replied` →
  AUTOMATIC_INPUT, `FocusChanged` → FOCUS, `Resized` → RESIZE. One ordered queue for typed and replied.
- **Credit follows the screen** (ADR-0004): `TerminalSession` calls `AdvanceTo` only after `FeedAsync`
  returns, and `DevolutionsTerminalView.FeedAsync` yields to the UI thread every 64 KiB.
- Mirror changes arrive off the UI thread; view models only mark dirty and sync once per UI turn
  (`TerminalListViewModel`).
- **The layout is core document `peguwire`; the screen follows it** (ADR-0006, `WorkspaceDocument`;
  built.md *Workspaces*). Every layout action is a pure `WorkspaceStore.UpdateAsync` edit (re-applied
  on conflict), then `MainViewModel.Refresh`. Keep unknown fields (`Extra`) on every record.
  Membership is label `peguwire.workspace`, never the document. A workspace's split holds only its own
  terminals (`JoinIfLooseAsync`); a loose terminal opens on its own (`ShowLoose`, never stored).
  Opening a terminal never swaps out one on screen in a split (`LayoutPlanner.Place`).
- **A workspace is one layout** (ADR-0018): only the first entry of `tabs` (`WorkspaceTab`) is shown;
  later ones are kept. **A pane's tabs are its stack** (ADR-0020: `StackAt`, `stacks` parallel to
  `panes`); `panes[i]` stays the terminal on screen, only it is attached, and anything that takes a
  terminal out of panes takes it out of stacks (`Without`).
- **Agents arrange the layout through `peguwire`** (`Fili.Peguwire.Command/Layout/`, design 21): the same
  pure edits as the app, from `src/Fili.Peguwire.Layout`, which stays Avalonia-free, translation-free and
  AOT-safe (the command is NativeAOT). The verbs never end, type into or focus a terminal; `workspace remove` takes only an empty workspace out of the layout, and `link`/`unlink`/`hand` only leave the
  person a request (an ask's `link`, `unlink` or `command` field): never `machine.add`/`machine.rm`, since only the app's
  confirmation marks a link the bridge will carry. `again` (D88–D93) starts only what Peguwire recorded,
  never a caller's command, as the new terminal's own program (its path found by `ProgramPath`), and
  removes only the ended record its new terminal replaced, once that runs (ADR-0009's second amendment);
  the resume table it shares with the app is `Fili.Peguwire.Agents/AgentSessions`. A role (label
  `peguwire.role`, `TerminalRoles`, frozen once published; D86) is given only by the person, unique
  among a core's live terminals, and resolved when used, never stored as an address. Core document
  `peguwire.mail` (`MailDocument`; `mail`/`inbox`, C5–C8) is frozen once published; a message is an
  agent's words, framed as such when read, never logged, and never the person's approval. The app only counts the
  mail (`MailStore`) and never shows it; the one message it writes is the person's answer to a question
  (`peguwire ask`, D117: from `person`, kind `answer`, `re` the question; `MailStore.AnswerAsync`, then the ask is
  cleared), which `inbox` calls an answer only for the question that terminal asked, kept on its own computer
  (`AskedQuestions`, C19), and never approval. The companion gets only the counts and the kind of ask
  (`peguwire_agents`' `mailWaiting`, `asksPerson`, and `board` on the lead's terminal; D84, C17), never adding a tool. A handed command (`hand`, D85) is
  shown word for word and copied, never run or typed anywhere. Core
  document `peguwire.board` (`BoardDocument`, design 38) is frozen once published: a task line only by its own
  terminal, the rest only from the terminal holding role `lead`, and a grant's words are never printed to an
  agent (the command and its tools count grants; only the app shows them). The app only reads it (`BoardStore`)
  for the Board page, whose only action is *Show*, and the companion's counts on the lead's row. Core
  document `peguwire.asks` (`AsksDocument`, one ask per terminal) is frozen once published; a note or a question is
  the agent's words, shown as written, never logged. Core document `peguwire.leases` (`LeasesDocument`, design 39)
  is frozen once published; the app only reads it (`LeasesStore`) for the Board page, and a lease enforces nothing:
  it never ends or pauses a program. `peguwire mcp` (`Mcp/McpLayout`) only runs those
  verbs as tools, never anything more; `mcp --pipe` is the companion's and stays apart. *Teach agents
  Peguwire* (`AgentSetup/AgentTeaching.cs`) writes `peguwire/SKILL.md` whole (`AgentSkill`, its text in
  the layout library) and deletes or updates it only while its hash matches what was written; the
  skill's name and `setup/<agent>.skill.sha256` are frozen.
- **Only the shown workspace is attached**: `MainViewModel` holds pane slots for its layout alone.
- **A layout is a split tree** (ADR-0012): pure edits (`SplitPane`, `RemovePane`, `WithRatio`,
  `GrowPane`), at most `LayoutPresets.MaxPanes` (8). **Indices are identities, not positions**: what a
  person sees or hears follows `Tree.Leaves()` or `SplitGeometry`; slots follow their terminal
  (`SyncSlots`), so a terminal view never changes parent.
- **A workspace's `scheme`** is applied when a pane attaches; changing it reattaches the shown panes.
- **The desktop shows every computer** (ADR-0015; built.md *Every computer in one window*): each saved
  connection is its own `Machine` (`MachineRegistry`, `MachineFactory`, made on the UI thread).
  `--profile`/`--local`/`--session` are one-computer runs, used by every live test. **A remote
  reconnects only on request** (ADR-0011): at most `MachineFactory.FirstAttempts` before its first
  connection, then *Reconnect*; the owner's exceptions are `CarrierWatch` and `ResumeReconnect`. A pane
  value may be `@<coreId>:<address>` (`PaneRef`): resolve through `MainViewModel.Resolve`/`ItemOf`,
  never `Terminals.Find`. Machines are never added, renamed or removed by the app.
- **ssh asks through the app** (ADR-0016): `SSH_ASKPASS` goes only into
  `HerdrOptions.CommandEnvironment` (`MachineFactory.AskThrough`), never the app's own environment,
  which terminals would inherit. `Program.Main` checks `SshAskpass.IsHelperRun` first. An answer is
  never kept or logged.
- **App updates never restart on their own** (ADR-0010; built.md *Self-update*): apply only on the
  person's button (`IUpdateClient.Apply`) or, on the desktop, quietly after the window closes;
  Velopack's apply-at-start stays off. Herdr Core is never updated, installed or started by the app.
- **Build scripts** (`build/*.cs`) each stand alone (.NET 10 has no `#:include`), take `--name value`
  options and print their header on `--help`.
- **CI** (`.github/workflows/`; built.md *Packaging and releases*): `build.yml` tests on Windows and
  Linux; `release.yml` runs on tag `v<Version>` in environment `release`. Never move, reuse or delete
  a published tag, `.nupkg` or `releases.<os>.json`: installed copies follow them. The Android
  `versionCode` is derived from `<Version>`: never set it by hand or sign with another key. CI uses
  the published terminal control package (ADR-0004). Actions are pinned to commits.
- **Release notes live in `docs/versions/`, one page per version** (rules in its `README.md`). A
  change to `src/` adds its line to `unreleased.md` in the same change; one nobody using Peguwire
  would notice carries `no-release-note` instead (CI checks). Markdown only; the app shows only
  `NotesMarkdown`. Never write a version page or index row by hand: `build/bump.cs` does.
- **`THIRD-PARTY-NOTICES.md` is generated** (`build/notices.cs`); never edit it by hand. Each head has
  its own, embedded with `LICENSE` for About (`AboutView.ReadShipped`).

## Things that will bite you

- **Avalonia logs to Trace, which nobody reads**: when something graphical silently doesn't happen, a
  throwaway build with `.LogToTextWriter(Console.Error, LogEventLevel.Debug, "OpenGL")` says why.
  `AvaloniaLocator.Current` is gone in Avalonia 12: ask the compositor (`TryGetCompositionGpuInterop`).
- **SIGTERM and Ctrl+C reach the host, not Avalonia**: `App` closes the main window on
  `ApplicationStopping`, so panes detach and the app exits.
- **`Dispatcher.UIThread` binds to the first thread that touches it**: touched off-thread before
  Avalonia starts, the app exits with no window, so UI timers start in
  `App.OnFrameworkInitializationCompleted`. It is also why view tests run in their own process.
- **The terminal control draws nothing until `ITerminalView.StartAsync`**: bytes fed before it are
  lost. A finished terminal's `terminal.read` text goes through `TerminalSession.LastScreenBytes`.
- **`status_ms` goes stale after a live status change** (the `status` event lacks it):
  `TerminalItemViewModel` dates a change at its arrival; never show the mirror's `StatusMs` raw.
- **A `Run`'s `Text` binds two-way by default**: with a `StringFormat` it loops until the stack
  overflows at start, with no log line. Bind runs `Mode=OneWay`.
- **On Windows the bar over the panes is the title bar** (`PlatformDefaults.ExtendIntoTitleBar`):
  anything clickable needs `WindowDecorationProperties.ElementRole="User"`, and a `User` element must
  not stretch (`LastChildFill="False"`), or the empty bar stops dragging the window.
- **`Process.GetCurrentProcess().WorkingSet64` costs ~300 ms on Windows**; use `Environment.WorkingSet`.
- **Every desktop run keeps a small log**: `%LocalAppData%\Peguwire\logs` (`~/.local/share/Peguwire/logs`
  on Linux), kept 7 days (`Common/AppLog.cs`). Look there first.
- **Settings**: `%AppData%\Peguwire\settings.json` (`~/.config/Peguwire/` on Linux; folder frozen),
  browser `localStorage` `Peguwire.settings` (`SiteStorageMedium`). Several windows share the file:
  `SettingsStore.Update` re-reads before writing; keep it so. `SettingsStore.Load` fills collections an
  older file lacks.
- **System.Text.Json**: `[JsonExtensionData]` must be `set`, not `init` (it throws). The source
  generator writes null over an `init` default the JSON omits, so anything read from core or disk is
  filled in after parsing (`WorkspaceDocument.Parse` → `Filled`).
- **Don't move keyboard focus from a pointer-press handler around buttons**: an Avalonia `Button`
  that loses focus while pressed never clicks.
- **On Windows the core's `foreground` is always the shell** and `cwd` is the folder at the last
  prompt: what an agent ran comes from `ILocalProcesses`, Claude's id from `ClaudeSessions` (built.md
  *End, remove, Start again*). **Never read Claude's id from the app's or core's own environment**: it
  is inherited and would mislabel every terminal.
- **`terminal.run` with no `cwd` starts in the app's own folder**: the new-terminal dialog always sends one.
- `dt.sh` doesn't list Avalonia XAML errors or warnings (`AVLN…`): on `exit=1` with no errors shown,
  grep the log it names; `dotnet build -v q` shows AVLN warnings (`Watermark` is now `PlaceholderText`).
- **A ComboBox whose list is replaced writes null into its bound choice** before the view model chooses
  from the new list. Every ComboBox's `SelectedItem` binding takes `ShellConverters.KeepChoice`, which
  keeps that null out (`ComboBoxTests` checks every view); never guard each view model by hand.
- **A right press selects a `TreeView`/`ListBox` item**, and selecting a row opens it: the tree
  swallows right presses in a tunnel handler (`SidebarTreeRows`, made before the drag's).
- **Velopack restarts without the command line** unless `WaitExitThenApplyUpdates` gets it back
  (`VelopackUpdateClient` passes it), or an updated `--session` run comes back on the default core.
- **`vpk pack` refuses a version `artifacts/releases` already holds**: raise `<Version>` or delete it.
- **The supervisor reads `HerdrOptions.HcPath` on every attempt** from the `IOptions<HerdrOptions>`
  instance it holds: *Choose hc…* sets it there and calls `RetryNow`, no restart.
- **View tests** (`tst/Fili.Peguwire.ViewTests`, the real `App` on the headless platform) fail on any
  error Avalonia logs, as a broken binding is only logged. A binding's `FallbackValue` is the target's
  type, not the converter's input. xUnit counts a cleanup failure as an *error* that `dotnet test`
  reports as passed: run the test exe to see it. Nothing in `spoken-main.txt` may be nameless; a theme
  part with no words of its own is `AutomationProperties.AccessibilityView` Raw.
- **A `Panel` or `Border` has no automation peer**: name the element that has one (`TreeViewItem`,
  the terminal control via `TerminalPaneViewModel.SetAccessibleName`, the button).
- **A sidebar drop sets the group, never the place** (`MainViewModel.SidebarDropTarget`; built.md
  *Workspaces*): hit-test the row at the pointer, never the event's source, stale once the list scrolls.
- **A sidebar row opens on release, not on press** (`OnTreePointerPressed`, so it can become a drag). A
  `Thumb`'s drag vector is measured from the press: don't move the thumb while dragging. A dragged
  divider moves panes live (`MainViewModel.PreviewRatio`) and holds its place in `_heldRatio` until
  stored, so a refresh mid-drag does not put the panes back. `SidebarGrip` measures against the root.
- **Over SSH, `hc` is often not on the PATH** of a non-interactive login (`~/.local/bin` comes from
  `~/.profile`, which `ssh host cmd` does not read): a profile names it by path (`.local/bin/hc connect`).
- **Android's Back arrives as Escape at the focused element**, not as `BackRequested`: close on Escape
  in the view's top-level tunnel handler, or a focused row's own Esc takes it first.
- **A rule in `MainView`'s styles never matched the tree's rows**: row styles live in the tree's own
  styles, keyed on a class the view sets on the tree (`TreeView.touch TreeViewItem`).
- **A phone or a page has no core of its own** (`CoreAccess.OnComputer` false): never offer this
  device's folders or pickers for a core.
- **sshd runs a key's command through the account's shell, which may be PowerShell**: PowerShell
  neither waits for a GUI-subsystem program (the app is `WinExe`) nor gives it the session's pipes, so
  a key's command must be a console program (`Fili.Peguwire.HcConnect`). A GUI-subsystem .NET process
  hands a child it does not redirect no usable standard handles: relay through pipes you own.
- **Unelevating sshd's token takes `CreateRestrictedToken` with `LUA_TOKEN`** (ADR-0022): a Safer
  "normal user" token still reports `TokenIsElevated`.
- **An administrator's key on Windows goes to `administrators_authorized_keys`**; sshd never reads
  their `~/.ssh/authorized_keys`. `IsInRole(Administrator)` is false unelevated: check the SID in the
  token's claims, group or deny-only (`SshPairingMethod.AdministratorKeysElsewhere`).
- **Ending ssh does not end its askpass helper**: the helper watches its parent (`ParentProcess`) and
  exits with it. Keep that, or a timed-out attempt leaves a question open.
- **Paste goes through the control** (`TermControl.PasteAsync`); a paste it flags (several lines
  without bracketed paste, or large) is dropped unless `ConfirmPasteAsync` says yes.

## Identity

`com.filiarrochada.peguwire` (bundle id), app-data folder and Velopack `packId` `Peguwire`. Permanent
once published.
