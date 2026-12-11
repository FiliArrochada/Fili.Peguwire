# AGENTS.md

Guidance for coding agents in this repo. The workspace `AGENTS.md` one level up still applies.

## What this is

Peguwire, an Avalonia 12 desktop viewer for Herdr Core, over the `HerdrNet` package (nuget.org,
its version in `Directory.Packages.props`). What is built,
area by area, is `docs/built.md`; what is left is `docs/plan.md`; `docs/README.md` maps the rest
(`docs/design/`, `docs/adr/`, the guide, the release notes). The architecture is
`docs/design/04-final-architecture.md`; the early research, roadmap and MVP pages were retired once
built (git history keeps them).

**Shape** (`docs/design/15`; macOS and iOS wait for a Mac): `src/Fili.Peguwire` is the shared app, a library, and
`AddPeguwire` registers what every head shares, with stand-ins for platform services
(`IWindowLauncher`, `IUpdateClient`). `src/Fili.Peguwire.Desktop` is the desktop head: `Program`
(arguments, host), `VelopackUpdateClient`, `ProcessWindowLauncher`, the manifest and the licence
files. `Fili.Peguwire.Android`, `.iOS` and `.Browser` are single-view heads
(`PeguwireServices.BuildSingleView` + `ConfigurePeguwire`, ADR-0013): each reaches a core only by
joining a computer (`ComputerPairing`, *Get access*): the phones over SSH, the web gateway or a relay,
the browser over the gateway or a relay (ADR-0019), whichever served it. The solution builds every head, so it needs the android, ios and wasm-tools workloads.
Translations follow the phases in `15`. Anything that
starts a process, uses Velopack or needs `Avalonia.Desktop` belongs in the desktop head (or a
desktop-only `.Host` project, ADR-0019), behind an interface in the base.

**The app is `MainView`** (a `UserControl`); `MainWindow` only hosts it on the desktop (title,
drawn title bar, activity, closing). **Dialogs open through `MainView.Dialogs` (`IDialogHost`),
never `new Window` / `ShowDialog` in the base**: `WindowDialogHost` on the desktop,
`OverlayDialogHost` (a card over a scrim, in `DialogLayer`) where there is one view. A dialog's
content is a `UserControl` (`NewTerminalView`, `SettingsView`, `AboutView`) or built in code, and
takes the clipboard, file pickers and launcher from `TopLevel.GetTopLevel(this)`.

## Commands

```powershell
dotnet build Fili.Peguwire.sln                                                # the published terminal control; -p:DevolutionsTerminalSrc=<clone> only to work on the control
dotnet test --solution Fili.Peguwire.sln                                     # Microsoft.Testing.Platform (global.json); UnitTests + ViewTests
dotnet test --project tst/Fili.Peguwire.UnitTests                            # as CI does: no workloads needed (also tst/Fili.Peguwire.ViewTests)
dotnet test --project tst/Fili.Peguwire.UnitTests -- --filter-class "*ChordMapTests"   # one class (--filter-method for one test)
dotnet run --project src/Fili.Peguwire.Desktop -- --session <scratch> --log <file> [--settings <scratch settings.json>] [--hc <path>] [--log-level detailed]
dotnet build src/Fili.Peguwire.Android     # also .iOS (compiles on Windows; running needs a Mac) and .Browser
dotnet publish src/Fili.Peguwire.Browser -o <scratch>   # then serve <scratch>/wwwroot through a loopback WebGateway to reach a core (no ready command: see the gateway rule's *Live* note; it needs WebGL: no --disable-gpu)
dotnet run build/pack.cs -- [--runtime win-x64|linux-x64] [--update-url <feed>] [--terminal-src <clone>]   # artifacts/ (gitignored); osx-* only on a Mac
dotnet run build/notices.cs -- [--head Desktop|Browser|Android|iOS]           # all four after any dependency change
dotnet run --project src/Fili.Peguwire.Transport.Relay.Server --launch-profile "Local relay"   # a relay on 127.0.0.1:8080 with a development key (IDE: the Local relay profile)
dotnet run build/relay.cs -- [--version <v>] [--site none]                    # the relay's binaries, artifacts/relay (the image: its Dockerfile, built by CI); --site none skips the browser page and its wasm-tools workload
dotnet run build/reporters.cs -- [--runtime <rid>]                            # the peguwire reporter for THIS system, artifacts/reporters/<rid> (the desktop ships every one there); run once before trying Settings › Agents in a dev build, which offers no set-up without it
dotnet run build/release-notes.cs -- --version unreleased                    # check docs/versions/unreleased.md (--tag v<v> --out/--package-out: render)
dotnet run build/bump.cs -- --version <v>                                     # the next version: its notes page, its row, <Version>, a fresh unreleased.md
dotnet run build/icon.cs                                                      # the old placeholder icons from build/icon/peguwire.svg (needs Edge); the approved icon is placed by hand
dotnet run --project src/Fili.Peguwire.Desktop --launch-profile Demo   # the app on demo core "peguwire-demo", filled first (IDE: the Demo profile)
HC_SESSION=peguwire-demo hc server stop                                     # start the demo afresh next time (its agents remove themselves)
```

Try a packed build from its portable zip unpacked in a scratch folder: it behaves as installed
(updates included) without touching the machine. Test updates with `--update-url` set to the
`artifacts/releases` folder and two versions packed (`--version`).

## How to

- **Add a translation key:** the property in `Interfaces/Messages/IMessages.<initial>.cs`
  (`Area_Thing`), then in `Languages/{English,Portuguese,Spanish,French}/<Language>.<initial>.cs`
  (the build fails until all four have it). Use it as `Tr.Area_Thing` or `{loc:Localize Area_Thing}`.
- **Add a setting:** a nullable `init` property on `AppSettings` (null = default, so older files
  read), the field in `SettingsViewModel` (read from `current`, written in the saved record) and
  `SettingsView.axaml`, and list it in `MainViewModel.OpenSettings`'s `with { … }`, or the Settings
  window drops it. A collection needs a fill-in in `SettingsStore` for files that lack it.
- **Add a view test:** an `[AvaloniaFact]` in `tst/Fili.Peguwire.ViewTests/ViewTests.cs`, a theme
  through `App.ApplyTheme`, the view built as its neighbours do; `PEGUWIRE_CAPTURE=<folder>` shows it.
- **Add an agent adapter:** `src/Fili.Peguwire.Command/Reporting/<Agent>Adapter.cs` (`IAgentAdapter`:
  numbers and ids only; `FailedCall` only from a stated failure), listed in `Reporter.Adapters`; its
  insert-only plan in `AgentSetup/SetupPlans.cs` (it must deliver `TurnEnds`); then its name wherever
  the app lists agents (find an existing one, e.g. `OpenCode`). Tests beside `ClaudeAdapterTests` and
  in `SetupPlansTests`; update `docs/built.md`'s *What each agent reports*.
- **Add a pairing way in:** project `Fili.Peguwire.Transport.<Type>` (referencing only
  `Fili.Peguwire.Transport`: its code kind, carrier, `IPairingTransport`), the giving side in
  `.<Type>.Host` (`IPairingMethod`); register the method in the desktop's `Program.cs` and the
  transport in every head that can run it; both in the solution's `transports` folder.
- **Cut a release:** `dotnet run build/release-notes.cs -- --version unreleased` (check the notes),
  `dotnet run build/bump.cs -- --version <v>`, commit on master; the owner pushes tag `v<v>` and
  approves environment `release` if it asks. A failed release is fixed by the next version, never by
  moving the tag.

## Rules

- **The app never ends a program.** No `terminal.kill`, `terminal.rm`, `server.stop` or
  `server.restart` except behind an explicit, confirmed user action (ADR-0009). Closing a pane, a
  workspace switch or the window detaches (CLOSE) and nothing more. Kill and rm go only through
  `ITerminalActions`, called only by `MainViewModel.EndConfirmedAsync`/`RemoveConfirmedAsync`, called
  only from `MainView`'s confirmation dialogs; they never get a chord or a palette entry. Two
  exceptions. *Start again* (owner, 2026-11-28): once the new terminal runs, `StartAgainCoreAsync`
  removes the ended record it replaced (rm only, never kill; a failed start leaves it, and so does
  a terminal where an agent reported but nothing was recorded, whose last screen is all that says).
  *Start fresh* (owner, 2026-12-04): its confirmation says the old terminal will be ended, and
  `StartFreshConfirmedAsync` ends it (kill only, never rm: it stays listed, ended) once the fresh agent
  is `Outcome.Ready`, its handoff given; anything short of that leaves the old one running.
  **Every removal Peguwire sends is told to its computer's `RemovalWatch` first** (`MainViewModel.RemoveOnAsync`),
  and kill and rm are logged at warning level (`CoreTerminalActions.Destructive`), so the default log
  always has them. A row that leaves the list without one (`TerminalListViewModel.Gone`) is logged, and
  two or more within `RemovalWatch.Burst` are said in a notice (owner, 2026-12-11: ended terminals
  vanished from a rebooted computer's core when one terminal was ended and removed, and it was never
  reproduced). The watch only tells; it never changes what is removed.
- **Pairing offers several ways in, each a project** (ADR-0019): `Fili.Peguwire.Transport.<type>`
  (client, every head that can run it) and `.Host`/`.Server` for a side only one end runs. What they
  share is `Fili.Peguwire.Transport` (namespace `Fili.Peguwire.Transport`, no UI): the contracts, the
  code format (`PairingLink`, `PairedMachine`) and the shared pieces; a client project references only
  it (never the app), a `.Host` project the app too (its settings keep the devices). `Tr`/`Fmt`
  (`Localizer`, `Texts`, namespace `Fili.Peguwire.Localization`) live in `Fili.Peguwire.Translations`,
  which references nothing. The app's `Pairing/` keeps joining and the dialog. It stays transport-neutral: `IPairingMethod` is one way to give access (registered by the head that
  can offer it; the dialog lists them all, with a choice when there are several), `IPairingTransport`
  carries a joined computer of one kind, `PairedMachine.Kind` (always stored, SSH too) picks it in
  `ComputerPairing`/`JoinedComputers`. Every code is `peguwire-pair:1:<kind>:<base64url JSON>`
  (`peguwire-pair:1:ssh:…`). Nothing SSH lives in the app or `Fili.Peguwire.Transport`: the client is `Fili.Peguwire.Transport.Ssh`
  (`SshCarrier`, `ServerKey`, `SshTransport`), the offering side and askpass are
  `Fili.Peguwire.Transport.Ssh.Host` (`SshPairingMethod`, `AdminKeysScript`, `SshdConfig`,
  `SshAskpass`), desktop only. Each transport reads its own codes (`IPairingTransport.Read`) and
  names its own kind (`SshCode.Kind`, `WebCode.Kind`): a string, not an enum, because it is written
  into codes and settings that a build without that transport must read as no code, and the base
  names no transport (`PairingLink` is only the format). A kind never changes once published. A
  computer is shown by `PairedMachine.Reach`, never `User@Host`. **A device says it arrived, whatever
  the way in** (`DeviceArrival`): once connected it writes core document `peguwire.dev.<pairing id>`
  (its first arrival, Unix ms) if the core has none, and *Give access* polls for it
  (`CoreDeviceArrivals`, this machine's own core) to turn the code into "paired". The name is frozen
  once published; a device from an older build writes nothing, and *Done* still closes. **A computer
  dialled directly and not reached throws `UnreachableException`** (`Unreachable.Explain`: no answer,
  refused, unknown name, each with what to check), never `HerdrCoreUnavailableException`: the
  supervisor reads that one, after a first connection, as *Herdr Core stopped* and offers to start it.
- **The web gateway** (`Fili.Peguwire.Transport.Web.Host`: `WebGateway`, `WebPairingMethod`) listens
  only while the app runs and a device is let in that way (offering the first starts it, unpairing the
  last stops it; a hosted service starts it again with the app), on one port for all of them. Every
  socket needs a device's token (`?token=`: a browser's WebSocket cannot set headers), which leaves
  the computer only in the link; settings keep its SHA-256 (`WebDevices`), compared in constant time.
  It runs nothing but `hc connect` and logs no token, no query and no bytes. Unpair ends that
  device's open sockets, closing each with status 4001 (`WebCode.UnpairedCloseStatus`, frozen once
  published) first: the carrier hears it (`IUnpairingCarrier`) and `ComputerPairing` forgets the
  computer, as the token is dead. Never forget on any other close: a computer asleep looks the same. TLS only, no plain listener: a self-signed certificate made once
  (`ComputerCertificate`, the relay's too) and kept in the same secret store as the joining keys (no store, no web
  way: `Pair_WebNoStore`); the code carries its SHA-256 (`PairedMachine.HostKey`), and `WebCarrier`
  accepts that certificate and no other, refusing a different one as SSH refuses another host key.
  Store the PKCS#12 bytes as made: a key loaded back is not exportable on Windows. **Tests bind 127.0.0.1 only** (the
  internal constructor's `listen`, `WebGateway.StartAsync(IPAddress.Loopback, …)`): binding every
  interface makes Windows ask for firewall permission, which a test run must never do.
- **The relay** (ADR-0019, step 3): `Fili.Peguwire.Transport.Relay.Server` stands alone (it references
  nothing of the app; `RelayProtocol` and the client's `RelayAddress` spell the same paths, and the
  tests run one against the other). It listens plain on 127.0.0.1 by default (`Relay__Key`, at least
  16 characters, `Relay__Listen`, `Relay__Port`) behind the person's reverse proxy, and logs no key,
  room or byte. `/wait` and `/accept` need the key (`Authorization: Bearer`), `/join` does not.
  `RelayCarrier` (`Fili.Peguwire.Transport.Relay`, every head) runs TLS to the computer inside the
  joined sockets through its `IRelayTls` seam, pinned like the gateway, then sends its token: the
  apps with `SslRelayTls` (the platform's), the browser with `ManagedRelayTls`
  (`.Relay.Browser`: BouncyCastle in managed code and non-blocking mode, as a page has no
  `SslStream`, AES-GCM or ChaCha20; only the browser head references it). A page cannot block: its
  stream is closed with `DisposeAsync`, never `Dispose`, and BouncyCastle's protocol object is called
  only under a lock, its records sent in order through an async gate; `RelayListener`
  and `RelayPairingMethod` (`.Relay.Host`, desktop) wait on the relay only while a device is let in
  that way. Shared with the gateway, in `Fili.Peguwire.Transport`: `ComputerCertificate`, `DeviceTokens`, `StreamBridge` (the QR code stays in each `.Host`: QRCoder brings System.Drawing.Common, which no phone or page should carry).
  The relay's address and key are set in the dialog (`IPairingSetup`), the key in the secret store.
  Shipped with each release (docs/relay.md): self-contained single-file binaries (`build/relay.cs`:
  win-x64, linux-x64, linux-arm64; **not trimmed**: trimming removes a type Kestrel loads at start,
  with no warning) on the release page, and an image (`ghcr.io/filiarrochada/peguwire-relay`,
  linux/amd64 and linux/arm64, from its Dockerfile, the build stage compiling for the target so arm64
  needs no emulation) that build.yml builds on every push and release.yml pushes after the approved
  publish job (owner, 2026-11-18: "push to ghcr, x64 and arm64"). **The relay serves the browser
  head** (owner, 2026-11-18) from `browser/` beside it, as the gateway does (`SitePages`, in
  `Fili.Peguwire.Site`, which both reference): `relay.cs --site` puts pack.cs's page in every
  archive and leaves it in `artifacts/relay/browser`, which the image takes as build context
  `site` (build.yml passes an empty folder). The offer names the page's address
  (`RelayAddress.Page`). Whoever serves the page holds its token: the person's own relay.
- **Remote Desktop** (ADR-0019, step 4; Windows on both ends, registered only there): the computer
  (`Fili.Peguwire.Transport.Rdp.Host`: `RdpPairingMethod`, `RdpListener`, `RdpChannels`) keeps one
  dynamic virtual channel (`Peguwire::Core`) open to its session's mstsc only while the app runs
  there and a device is let in that way (`RdpDevices`, token hashes as the gateway's), its first
  message naming the computer (`RdpComputer`, random, made once). mstsc's plug-in
  (`Fili.Peguwire.Transport.Rdp.Plugin`, a NativeAOT DLL, `PeguwireRdp.dll`; `RdpWire` and
  `RdpPipeBridge` are compiled into it from `Fili.Peguwire.Transport.Rdp`, so keep them free of
  anything but the base library) offers each channel on pipe `peguwire-rdp-<id>`, current user only;
  `RdpCarrier` connects, sends its token and reads one byte, as through the relay. As soon as a
  channel is taken the next opens. `RdpPlugin` copies the DLL from `rdp/` beside the app (only
  `pack.cs` puts it there, linking with the C++ build tools through vswhere) to a folder named by its
  hash under local app data, and points `HKCU\…\Terminal Server Client\Default\AddIns\Peguwire` at
  the copy, whenever an RDP computer's carrier is made: an update must never find its DLL locked by
  an open mstsc. A development build has no plug-in and says so. The plug-in logs only when
  `PEGUWIRE_RDP_LOG` names a file (events and counts). Live: a Windows VM as the Remote Desktop
  target (the workspace's notes on the test VMs), the product's listener in its session with an echo
  core, `RdpCarrier` here, mstsc started with `Start-Process` (from a hidden shell its window stays
  hidden); remove the add-in key, the saved credential and the copies afterwards.
- **The gateway serves the browser head** (`SitePages`, `Fili.Peguwire.Site`) from `browser/` beside
  the desktop app, which only `build/pack.cs` puts there (most files kept only as `.br`, `index.html`
  too, served as is or decompressed for a browser without `br`); a build without it serves no page
  and the offer names no address. Only files
  inside that folder with a known type are served, `/connect` stays the socket's. A browser cannot pin
  the fingerprint: the person accepts the certificate warning once (owner, 2026-11-17; a real
  certificate comes with the relay's domain). The page keeps its token in the site's storage
  (`SiteSecretStore`, `Peguwire.secret.<id>`), the only store a page has. Live: publish the browser
  head, copy its `wwwroot` as pack.cs does, serve it with a loopback `WebGateway` and drive headless
  Chrome (`--ignore-certificate-errors` stands in for accepting the warning).
- **Pairing over SSH (ADR-0014, docs/design/17): any device, one dialog, and a paired device's key may only
  run `hc connect`.** *Pair* has two sides: *Give access* (`IPairingMethod`s; SSH's needs a computer
  with a core and an SSH server) and *Get access* (`IComputerPairing` on a phone,
  `IComputerJoining`/`JoinedComputers` on the desktop). The key line Peguwire writes is
  `restrict,command="<hc> connect --session <s>"`, written last (after every step that can fail),
  tagged `peguwire-device:<id>:<name>`; never touch a line without that tag. **An administrator's
  line on Windows runs the helper instead** (ADR-0022): `restrict,command="<local app data>\PeguwireBridge\Fili.Peguwire.HcConnect.exe
  --hc <hc> --session <s>"` (never through the `current` junction, which sshd's elevated login may
  not follow: `BridgeCopy.HelperExecutable`, put there from `hcconnect/`, where `pack.cs` builds it as
  one NativeAOT file), a console program (`src/Fili.Peguwire.HcConnect`, referenced by the
  desktop so it ships beside it) that starts a missing core on an unelevated copy of sshd's elevated
  token, then relays `hc connect` started on such a token too (`Unelevated.Start`: pipes it owns,
  only those three handles inherited); only the relay itself stays elevated. A core started
  elevated locks the desktop out (its pipe is labelled High). When that happens anyway, `ICoreLockout` (`ElevatedCoreLockout`, Windows) makes
  the banner offer *Restart Herdr Core here*, confirmed, one UAC step that also rewrites older device
  lines (`AdminKeysScript.SetCommand`). An administrator on Windows
  gets the line in `administrators_authorized_keys` through one elevated step (UAC, the person's
  to accept; `AdminKeysScript`), recorded in settings `AdminDevices` to be listed. The private key leaves
  the computer only in the pairing link, and on the joining device lives only in `ISecretStore`
  (Keystore, Keychain; on the desktop `DesktopSecretStores`: DPAPI, or `secret-tool` on Linux, and
  no joining where there is none), never in settings or logs. A joined computer is a
  `ConnectionProfile` with `Paired` and no command, carried by its kind's transport (`SshCarrier`); every SSH failure is a
  `HerdrConnectionException` in words. The joining device accepts only the server key from the link. A
  link only fills in the dialog: pairing waits for *Pair*.
- **Every user-facing string is in `Fili.Peguwire.Translations`** (`IMessages`, `Area_Thing` keys,
  one file per initial letter, the same split per language): views bind `{loc:Localize Key}`
  (`xmlns:loc="using:Fili.Peguwire.Localization"`); code uses `using static
  Fili.Peguwire.Localization.Texts;` and `Tr.Key`, `Fmt(Tr.Key, …)`, `Count(n, Tr.One, Tr.Many)`,
  never a literal. A test that switches `Localizer.Instance` joins the `LanguageSwitch` collection
  (it runs alone). Adding a key means adding it to all four
  languages (the compiler insists); a format string keeps English's placeholders (tested).
  Portuguese is European (definições, separador, ecrã, ficheiro); French puts a no-break space
  (` `) before `:` `;` `?` `!`. Never translated: the wordmark, Herdr Core's words (reported
  status, terminal names, its errors), commands and paths. No placeholder on a field that is
  usually filled: the theme floats it as a label.
- **App chords are taken in a tunnel `KeyDown` on the main view** (`MainView.OnChord`), marked
  handled so the program never sees them. Everything else goes to the terminal. The
  bindings are `ChordMap` (defaults plus `settings.json` overrides); every one needs Ctrl or Alt,
  and ending or removing a terminal is never an action there.
- **What differs per OS lives in `PlatformDefaults`** (terminal font, macOS): on macOS the
  shortcuts default to Cmd, and Cmd counts as a command modifier only there. Code and tests that
  depend on the platform take it as a parameter (`mac:`) so they pass on every OS.
- **A sheep is a logical agent** (ADR-0024, design 23 §P): its id rides on label `peguwire.sheep`,
  what it is lives in core document `peguwire.flock` (`FlockDocument`, `FlockStore`, one per
  `Machine`); both names are frozen once published. A new id is derived from the terminal (address
  and start time), so every viewer agrees and none races; *Start again* carries the label
  (`AgainOptions`). A sheep with no terminal is retired, not deleted at once: the newest
`FlockDocument.RetiredKept` (100) are kept. Numbers, ids and the person's
  own words only (a sheep's name and look, the workspace's quests, G16; a keepsake keeps an event id,
  never its title); never anything an agent said or may have written.
  Every field and look word in it is frozen once published.
- **Display names live in the layout document** (`names`, by address): the core cannot rename
  (0.1.18). `MainViewModel.Refresh` applies them to the rows; blank drops the override.
- **Unread clears on focus, not on attach** (P8): `SeenTracker` marks read after 1 s of keyboard
  focus in the active window; a pane merely visible in a split stays unread.
- **Live runs use a scratch `--session`**, never the person's own core. For looking at the UI,
  `--demo` (the *Demo* launch profile, debug builds only) is the ready one: `DemoRun` fills session
  `peguwire-demo` with an agent in every state (the system's shell printing text built in C#: running
  the app's own files would lock the build output while the agents live) and keeps its settings in gitignored
  `artifacts/demo/`. Start terminals there for
  tests (`HC_SESSION=<scratch> hc run --name ... --no-parent`; with no program it attaches to the
  new shell and waits, so run it in the background) and leave everything else alone.
- **Never log terminal bytes or call parameters.** Addresses, sizes, timings and counts only.
- **Status comes only from what the program reported** (OSC 7501) and the `herdr.seen` /
  `herdr.pinned` labels (`TerminalDisplayRules`, ADR-0007). No status is "no status", never "idle".
  To test it live without a real agent, print reports from a script in a scratch terminal:
  `ESC ] 7501 ; state=working:progress=40:msg=<base64> BEL` (fields `:`-separated; `kind` when
  blocked; `msg` and `title` are base64, and a value that doesn't decode to UTF-8 drops the whole
  report). The turn rises when the state leaves `working`.
- **Agents report through the `peguwire` command** (`src/Fili.Peguwire.Command`, assembly `peguwire`,
  ADR-0023, design 22): `peguwire report <agent> [<event>]`, run by an agent's hooks (and
  `--statusline -- <the person's command>` for Claude), puts label `peguwire.agent` (base64 JSON,
  `AgentRecord` v1, names frozen once published) on `HC_TERMINAL_ID` through `hc label`, only when
  something changed. **The formats live in `src/Fili.Peguwire.Agents`** (references nothing,
  AOT-compatible): `AgentRecord` (`ToLabel`/`FromLabel`), `HistoryDocument`/`HistoryEntry`,
  `Origins`, `SessionRef`, `ProjectId` (the reporter makes the salt; the app only reads it, to name
  this computer's projects in the *Agents* window, design 25), one source-generated `AgentJson`. The reporter writes and the app reads
  through these types only; never spell a field name by hand in either. Reading is tolerant per field
  (`Lenient.cs`: a field not of its type is "not reported", the rest still read), writing is the
  built-in bytes (pinned by `AgentContractTests`); a field is added there, never renamed or retyped. **Numbers and ids only**: never a prompt, message, title or path (tested); a
  session or model that is not id-shaped is dropped (`Reporter.Id`). A hook call **always exits 0 and
  prints nothing**, an agent it does not know included, within `Program.HookDeadline` (agents read
  hook output as instructions, and a failing or slow hook holds one up); the status line form prints
  the wrapped command's bytes unchanged and ends a status line that hangs. Each terminal's record is
  kept by `RecordStore` (on Linux in `$XDG_RUNTIME_DIR` or `~/.cache`, never the shared `/tmp`),
  written whole through a temporary file under a lock held only for file work; the label goes on
  after, under a lock of its own, always the newest record (`Publish`), so a failed `hc label` loses
  no count and is tried again. `Seq` rises across sessions in a terminal. A fresh start passes the
  session it replaces in `PEGUWIRE_FROM` (`<agent>:<session>`, frozen once published), set on the new
  terminal through `terminal.run`'s `env` and kept as the history's `origin`/`from`. A session's
  `project` is an id, never a path (`ProjectId`: HMAC of its folder under `project.salt` beside the
  reporter, D24), and so is its `tree` (the same of the working tree's root, found by looking for
  `.git` upwards, never running `git`; on the label only), which marks agents sharing a tree (design 26). A failed tool call (`IAgentAdapter.FailedCall`, only
  from a failure the agent's payload states: Claude's `PostToolUseFailure`, Gemini's
  `tool_response.error`, which a command's non-zero exit does not set; never Codex's or output text;
  the agent's own `description` of a call is left out of its key) is counted per turn under a key
  (`IAgentFiles.KeyOf`, HMAC under the same salt) kept beside the record in the store file, never on the
  label; the label carries only `sameFails`, the highest count (design 27). Peguwire replaces its own reporter copy on a computer where an agent was set up
  whenever it connects and the stamp beside it (`peguwire.sha256`) differs (`ReporterRefresh`,
  silently, D23); never an agent's settings, and nothing where no agent was set up. It
  is **NativeAOT** (a status line runs on every update: +7 ms against +45 ms framework-dependent):
  source-generated JSON, no reflection, and `PublishTrimmed` set back on in its own project. One
  adapter per agent (`IAgentAdapter`); an agent with no 7501 of its own (Gemini, OpenCode) gets its
  state reported by the command, written to the terminal device. Gemini's `PreCompress` fires every
  turn: never count it.
- **Set up reporting changes an agent's own settings only by inserting text** (`AgentSetup/`,
  Settings › Agents, design 22 step 3, D9/D18): never a rewrite or a reformat, so Remove undoes
  each insertion (`Undo`, recorded on that computer in Peguwire's folder) and the file comes back
  byte for byte. A file in a shape that would need rewriting is refused, and the person sets it up by
  hand. A setup an older build made (`SetupState.Outdated`) is updated by taking Peguwire's pieces out
  and planning afresh on the person's file (`AgentSetupService.UpdateOf`), never by inserting into an
  older piece, whose undo would then fail; the first backup is kept. A file it writes whole (OpenCode's plugin, Copilot's hooks file) says so in its opening
  lines and is deleted only if it still does. The change is shown and confirmed first; the edit
  carries the whole file as read, so a file changed since is not overwritten. Everything goes
  through that computer's core (`file.*`, `machine.exec`), the reporter included: NativeAOT builds
  only on its own system, so each comes from `build/reporters.cs` on that system (the release has a
  job per system), and a copy arrives on Unix without execute permission (`chmod` through the core).
- **Alerts speak in the window first, and through the system only while it is out of sight** (design
  22 step 4, D15). `AgentAlertWatch` finds a terminal that came to need the person and a usage limit
  whose reset time passed, each said once and only when seen happening (a terminal first seen
  needing you, or a stop first seen after its reset, is not announced: opening the app or a computer
  coming back announces nothing). `AgentAlertWatch.Route` puts a reset in the
  window's notice, and each alert into a system notification of its own (keyed by terminal and
  kind, `AgentAlertWatch.SystemKey`) only while the window is not in
  front (`MainViewModel.WindowActive`, the phone's background through `IActivatableLifetime`) and
  notifications are on: **off by default on a computer, on on a phone** (`ISystemNotifications.OnByDefault`).
  A terminal seen to stop needing the person (`AgentAlertWatch.Answered`) has its notification
  withdrawn (`ISystemNotifications.Withdraw`); one merely gone from view is not. A head whose
  service fails tries again after `RetryGate.Wait`, never giving up for the run.
  A click opens the terminal it names through `NotificationLink` (scheme `filiarrochada-peguwire`,
  frozen once published): anyone can open such a link, so it may only bring the window forward and
  open a terminal already listed, and the desktop takes `--open <link>` only as its whole command line.
  "Rate limited until" comes only from the agent's own numbers (`AgentReport.RateLimitedUntil`: the
  fullest window resetting after the stop), never a guess. Heads: `WindowsNotifications` (WinRT
  called as COM, no projection; app id `FiliArrochada.Peguwire`, registered under HKCU at the first
  notification), `LinuxNotifications` (`org.freedesktop.Notifications` over D-Bus),
  `AndroidNotifications` (channels `agents` and `background`) and `KeepRunningService` (a
  special-use foreground service, only while *Keep running in the background* is on). The app id
  and channel ids are frozen once published: the system keeps the person's choices by them.
- **Agent sessions are kept in core document `peguwire.history`, written only by the reporter**
  (design 22 step 5, D14; the name and entry fields frozen once published): one entry per agent and
  session id, updated at each turn's end (`IAgentAdapter.TurnEnds`, which set-up must deliver,
  tested), numbers and ids only. `hc` has no document command, so the reporter connects to the core
  itself (`CoreHistory`) and writes with the version read, again on a conflict; past
  `History.Budget` (768 KiB, the core refuses over 1 MiB) the sessions that ended longest ago go.
  The app never writes it: `Sessions/HistoryArchive` copies every entry it sees into
  `history/<core id>.json` beside the settings (`SettingsStore.Folder`), so rotation loses nothing a
  device saw. The archive keys an entry by agent, session **and start**: a session the document
  dropped and the reporter began again is a second entry, never written over the first; whoever reads
  the archive adds a session's entries up.
- **Peguwire logs its own advice, on this device only** (design 28, D29): `Terminals/AdviceWatch` (run
  from `CheckAlerts`) sees *start fresh*, *may be stuck* and *shared tree* start and stop, and
  `Sessions/AdviceLog` keeps them in `advice/<core id>.json` beside the archive, numbers and ids only.
  It only records; never let it change what any advice does. New advice is logged by adding a kind
  to `AdviceKinds` and a flag to `AdviceWatch.Seen`; the *Advice* tab joins outcomes from the archive
  and never calls acted and not acted comparable.
- **The app types into an agent only after a confirmation that says what it will type** (design 22
  D11, D19: `Terminals/StartFresh`): the confirmation shows its `Plan` word for word, and the run
  follows that plan. A command typed into a shell goes through `MainViewModel.CommandLine`, which
  refuses an argument the shell would read as more than text (null) rather than escape it by guess. The agent writes the handoff itself, into a new file in its own
  folder; Peguwire checks only that the file is there (`ITerminalActions.FileExistsAsync`, which
  returns no text) and never reads, copies or keeps what it says. Never `force` a send: a program
  asking something is the person's to answer. A companion's answer to such a program (design 29,
  phases 2–3) types nothing: it is shown word for word beside the terminal, and its dialog's button
  (`ConsentGate`) checks the terminal again live (`AnswerCheck`) and gives its pane keyboard focus for
  the person to answer (`MainViewModel.GoAnswerAsync`). Never type or press a key in an agent's prompt:
  Claude Code's prompts are menus whose Enter takes the highlighted option, whatever was typed. Success is the file, never the turn's end (an agent may
  decline). The fresh terminal takes the old one's place wherever it was shown (`TakePlaceAsync`, as
  *Start again*), and the old one is ended only once the fresh agent is ready (see the first rule).
  Nothing happens at compaction: Claude
  gives the agent no turn at `PreCompact`.
- **The companion is behind `--companion` in debug builds** (design 29, phase 3; the *Demo with
  companion* launch profile). Without it there is no panel, no button and no chords (`CompanionOptions`
  unregistered, `MainViewModel.Companion` null). Its store lives in `CompanionSetup.DesktopRoot`
  (`%LocalAppData%\Peguwire\companion`, beside the logs, never roaming), made user-only by the head;
  if that fails, there is no companion. Only the person writes notes. A conversation keeps words,
  answers, tool names, outcomes and plan ids, never a tool's arguments or results. Claude Code is
  offered as a brain only after the self-test the person starts. Every real Claude turn is counted.
  `--companion-script <file>` (debug builds) adds a scripted brain answering the file's lines in order,
  for acceptance runs that must tell a brain's answer from BR5's without a real turn.
  Driving the panel by UI Automation: *Invoke* on its asynchronous commands returns only after
  automation's 2 s timeout, so time a step with a posted click.
- **A terminal's state looks the same everywhere**: its pixel art (`Icons/StateArt`, a `PixelIcon`
  coloured by `ShellConverters.StateBrush`), never a grey chip. Each state has a shape of its own, so
  colour is never the only cue, and the word is always its tooltip and in the row's accessible name.
  Dense places show the picture alone (`StateTag`: tree, agents); the pane header shows the word
  beside it (`StateTagWord`). Only working and needs-you move, stepped by `PixelMotion` (no more than
  three changes a second), and motion follows the system unless Settings › Motion says otherwise
  (owner, 2026-11-16): Windows' animation effects, or on Linux the desktop's switch
  (`PlatformDefaults.LinuxAllowsMotion`); macOS is not read yet. Visual work is logged in `docs/design/14-ui-refinement.md`.
- **Sizes, radii and the scrim are tokens** (`Themes/Tokens.axaml`, classes in `Themes/PeguStyles.axaml`)
  or the theme's (`FiliCornerRadius`, `FiliCaptionFontSize`, type classes): no literal font size,
  corner radius or scrim colour in a view. Stale and ended rows dim through the `stale`/`ended`
  classes (secondary text), never `Opacity` on text. The audit behind them is `docs/design/18`.
- **Colour that tells workspaces and computers apart comes from `IdentityPalette`**, never a status
  colour (error, warning, success, info mean states); its count stays `MachineBadge.Accents`.
- **Width and input are separate** (`MainView`): `compact` (< 760 px) is the drawer and one pane at a
  time (`MainViewModel.OnePane`, which never edits the layout document); `touch` (a phone head, or the
  last press was a finger) is target sizes, the key row and always-shown row menus. A touch press
  never starts a drag.
- **Icons are `PathIcon`s with `Data="{icons:PeguIcon Kind}"`** (`Icons/PeguIcon.cs`, Material
  Design path data from `Material.Icons`; `PeguIcons.Get` in code), so the theme's classes size and
  colour them (`Button.icon small` in bars). **An icon-only button always has `ToolTip.Tip` and
  `AutomationProperties.Name`** in words (`IconTests` checks every view). **Pixel art is for states
  only** (owner, 2026-11-16), for the Pasture (ADR-0021, `docs/design/20`), where every
  picture shows a state or a workspace, and for the companion's mascot, the Pasture's shepherd (owner,
  2026-12-09: `Companion/ShepherdPicture`, the chat icon in High Contrast; design 29/07 § The avatar): `StateArt` in a `PixelIcon` (`Icons/PixelIcon.cs`), which sizes itself so
  each art pixel is a whole number of screen pixels (a 12-pixel picture stays 12 at 125 %, not a
  blurred 15); every other icon is a Material `PathIcon`. A count shown as a picture and a number
  keeps its words as the tooltip and accessible name.
- **The Pasture or the panes, never both** (owner, 2026-12-01; design 20, D2): there is no Pasture
  window. `MainView` shows the Pasture in place of the panes (`PaneArea`/`PastureHost`,
  `ShowPastureOrPanes`) while `MainViewModel.ShowsPasture`, the same on every head. The app bar's
  sheep, the palette and Ctrl+Shift+H switch (`SwitchPastureCommand`); Back and Escape go back; any
  `Show`/`ShowLoose` (a terminal or workspace opened, from a sheep or elsewhere) brings the panes back.
  The sidebar, status bar, palette, notices and banner stay. Never add a second window for it.
- **The Pasture is a sprite scene** (ADR-0024, design 23 §Q): free CC0 sheets only, each catalogued in
  `PastureSprites` and credited in `ASSET_CREDITS.md` (both tested) and through `build/notices.cs`;
  drawn nearest-neighbour at whole-pixel scales (`PastureScene`) in every theme but High Contrast,
  which keeps the code-drawn art. A sheep's button is its whole spot and stays put; facts are drawn
  at the spot's middle at once, and only idle and no-status sheep amble (`SheepLife`), never in a
  fact's pose, on `PixelMotion`'s clock (motion off stops them). Its state picture is `StateArt` on a
  bubble of the theme's background. Never add to the code-drawn Pasture beyond what High Contrast needs.
  Looks and fleece stages are made from the sheets themselves, once per sheet and look
  (`PastureDyes` palette swaps, `PastureWool` growth and curls, pure over RGBA bytes and unit-tested),
  never new art per combination; they swap only listed colours, so outline, face and eyes stay as
  drawn. A look is never said to a screen reader; a fact always is.
- **Attach at the measured size** (ADR-0008): `TerminalSession` measures the view before attaching;
  never attach at a default and resize after.
- **Input is routed by source** (ADR-0005): `ITerminalView.Typed` → DATA, `Replied` →
  AUTOMATIC_INPUT, `FocusChanged` → FOCUS, `Resized` → RESIZE. One ordered queue for typed and
  replied bytes.
- **Credit follows the screen.** `TerminalSession` calls `AdvanceTo` only after `FeedAsync`
  returns, and `DevolutionsTerminalView.FeedAsync` yields to the UI thread every 64 KiB: the
  control's redraw drain would otherwise starve the UI under a flood (ADR-0004).
- Mirror changes arrive off the UI thread; view models only mark dirty and sync once per UI turn
  (`TerminalListViewModel`).
- **The layout is core document `peguwire`, and the screen follows it** (ADR-0006, 0012, 0018, 0020; `WorkspaceDocument`).
  Every layout action is a `WorkspaceStore.UpdateAsync` edit (a pure function of the document: it is
  re-applied after a conflict); `MainViewModel.Refresh` then makes tree and panes match. Keep
  unknown fields (`Extra`) on every record. Membership is label `peguwire.workspace`, never the
  document. **A workspace's split holds only its own terminals** (owner, 2026-11-17): a terminal in no
  workspace dropped into one's panes joins it (`JoinIfLooseAsync`); leaving a workspace
  empties its pane there (`MoveToWorkspaceAsync`). **A terminal in no workspace opens on
  its own** (owner, 2026-11-20: `ShowLoose`): a one-pane view outside every workspace, never stored,
  with no layout to edit (`IsLoose`); the workspace on screen is left as it is and comes back when that
  pane is closed, a workspace is opened or the terminal joins one. One started in *No workspace* shows
  that way at once. Another computer's does the same (owner, 2026-11-20), as its pane value here
  (`@core:address`); one whose core was never reached switches to its own computer to show it.
  Another computer's terminal in a pane is exempt (its label could not name this core's workspace).
  **Opening a terminal never swaps out one on screen in a split** (owner, 2026-11-17): every pane
  full, `LayoutPlanner.Place` splits the focused pane along its longer side (`PaneAreaAspect`, set
  by the view); only a lone pane is replaced, and at `MaxPanes` the focused one, with a notice. Which workspace a window shows is local (`settings.json`, per core id).
- **A workspace is one layout, with no workspace tabs** (ADR-0018, owner 2026-11-16: everything in
  the main window must have a purpose, and the sidebar already switches workspaces). The document
  still stores a workspace's layout as its first entry in `tabs` (`WorkspaceTab`, a name left from
  then); later entries (from builds with a tab strip) are read, kept and never shown, and `Locate`
  looks only at the first.
- **A pane may hold several terminals as tabs** (ADR-0020, owner 2026-11-20): its *stack*, in code
  (`StackAt`, `AddToPane`, `ShowInPane`, `CloseInPane`), so it is never confused with `WorkspaceTab`.
  `panes[i]` stays the terminal on screen, so a build without tabs reads the layout as before;
  `stacks` (parallel, null where a pane has one terminal, absent when none has tabs) holds the rest,
  and a stack without its `panes[i]` is stale (an older build moved panes) and read as that terminal
  alone. Only the shown tab is attached. A hidden tab shows its state and unread mark, so a terminal
  needing the person is never out of sight (the reason 0018 removed tabs). `Locate` finds hidden tabs
  too; anything that takes a terminal out of panes takes it out of stacks (`Without`).
- **Only the shown workspace is attached**: `MainViewModel` holds pane slots for its layout alone.
- **A workspace's layout is a split tree** (ADR-0012): `panes[i]` is pane `i`'s terminal, `split` (preset
  `split`) places the panes; presets are trees too. Edits are pure (`SplitPane`, `RemovePane`,
  `WithRatio`, `GrowPane`); at most `LayoutPresets.MaxPanes` (8). **Indices are identities, not
  positions**: anything a person sees or hears (focus moves, first empty pane, "pane n of
  m") follows `Tree.Leaves()` or `SplitGeometry`. A slot follows its terminal when indices move
  (`SyncSlots`), and `UnitPanel` places slots by rectangle, so a terminal view never changes parent.
- **A workspace's `scheme`** (terminal colours) is applied when a pane attaches; changing it
  reattaches the shown panes, like a font change.
- **The desktop shows every computer** (docs/design/16, ADR-0015): without `--profile`/`--local`/`--session`,
  this computer's core is the primary and each saved connection is a `Machine` of its own
  (`MachineRegistry`, `MachineFactory`), made and started on the UI thread. **A remote comes back
  only on request** (ADR-0011): its command runs by itself only before its first connection, at most
  `MachineFactory.FirstAttempts` (3) times, then it waits for *Reconnect*; after a loss it waits too.
  `--profile`/`--local`/`--session` are one-computer runs, used by every live test (never the
  person's own computers). A phone keeps one computer at a time and switches in place
  (`ComputerPairing.Switch`, HerdrNet's `ConnectionSupervisor.Reconnect`). **The one exception**
  (owner, 2026-11-18): a carrier that can see its computer without dialling
  (`Transport.IReachableCarrier`; `RdpCarrier` lists the pipes, never opens one, which would take the
  channel) gets a `CarrierWatch` (`MachineFactory`), which dials once more when the computer goes from
  unreachable to reachable while the supervisor waits for the person; reachable all along and still
  failing, it waits for *Reconnect* like any other. **A second exception** (owner, 2026-11-30): a phone
whose connection was lost in the background dials each waiting computer once when it comes back to
the front (`Connection/ResumeReconnect`). The last view is restored
  per core id. **A pane may show another computer's terminal** as `@<coreId>:<address>` in the shown
  computer's document (`PaneRef`); resolve pane values through `MainViewModel.Resolve`/`ItemOf`, never
  `Terminals.Find` on the current computer. A computer's badge (Settings: `LocalBadge`/`LocalAccent`,
  a connection's `Badge`/`Accent`) applies through `Machine.SetBadge`; a connection is made again only
  when its name or command changes (`ConnectionProfile.SameReach`). Machines are shown and dialled again on request (`machine.connect`), never added,
  renamed or removed by the app.
- **ssh asks through the app** (ADR-0016): a saved connection's command gets `SSH_ASKPASS` (this
  executable) and `SSH_ASKPASS_REQUIRE=force` through `HerdrOptions.CommandEnvironment` only
  (`MachineFactory.AskThrough`), never in the app's own environment, which a core `hc connect`
  starts and its terminals would inherit. `Program.Main` checks `SshAskpass.IsHelperRun` before
  anything else. ssh's words are shown untranslated; an answer is never kept or logged (only the
  connection, the kind and the outcome). A declined question stays declined for that connection
  until `ConnectionViewModel.Retry` (`SshQuestions.Reset`).
- **App updates never restart on their own** (ADR-0010): download in the background, apply on
  *Restart to update* or quietly after the window closes; Velopack's apply-at-start stays off. An
  update closes the window the normal way first (panes detach). Herdr Core is never updated,
  installed or started by the app or its installer. **Every head checks and updates** (owner,
  2026-12-06; `IUpdateClient.Apply` says how and names the button): Android `ApkUpdateClient` (the
  feed's latest release, `Peguwire-android-<arch>.apk` checked against GitHub's size and SHA-256, then
  Android's `PackageInstaller` on *Install update*; the release's APK build must get
  `-p:PeguwireUpdateUrl`), the browser `PageUpdateClient` (`peguwire-version.json`, written by its
  publish, then *Reload to update*), iOS `StoreUpdateClient` (the App Store's lookup, *Open the
  store*). Only the desktop applies after close. A live Android test needs no release: two APKs of the
  same signing key with `-p:PeguwireUpdateUrl=http://127.0.0.1:<port>/latest.json`, a loopback server
  answering GitHub's release shape, and `adb reverse`.
- **Build scripts are C# file apps** (`build/*.cs`, run with `dotnet run <file>`), never PowerShell or
  shell scripts (owner, 2026-11-17). Each stands alone (no shared file: .NET 10 has no `#:include`), takes
  `--name value` options and prints its header on `--help`; a package one needs is `#:package` with its
  version in `Directory.Packages.props`.
- **CI is GitHub Actions** (`.github/workflows/`): `build.yml` tests every push to master and every
  pull request on Windows and Linux; `release.yml`, on a pushed tag `v<Version>`, tests again, checks
  the tag is on master and matches `<Version>`, waits for approval in environment `release`, packs
  Windows and Linux on a Windows runner and publishes one release with both channels' feeds (`vpk
  upload github`, Linux merged in), then writes the notes (`build/release-notes.cs`: the tagged
  commit's version page, then which file to download; the test job checks the page before approval)
  and deletes `RELEASES`, the legacy Squirrel feed vpk uploads too. After it, the `android` job attaches
  `Peguwire-android-arm64.apk`, signed with the release key from four repository secrets
  (`PEGUWIRE_ANDROID_*`; without them it warns and attaches nothing), and renders the notes again with
  its Download row (`release-notes.cs --android true`). The APK's `versionCode` is made from `<Version>`
  (major × 10000 + minor × 100 + patch): never set it by hand, and never sign a release with another key,
  or installed phones cannot update. The `.nupkg` and
  `releases.<os>.json` files must stay: installed copies update from them. Both use the published terminal control package
  (2026.3.8 or later, ADR-0004; no fork, no clone). Every action is pinned
  to a commit, its release in a comment. The tag is the human's to push; never move or reuse a
  published one: installed copies follow it.
- **Release notes live in `docs/versions/`, one page per version, and nowhere else** (owner,
  2026-11-18; the rules are its `README.md`). A change to `src/` adds its line to `unreleased.md` in
  the same commit, under `### Added`, `### Improved` or `### Fixed` (a bold headline, then what it
  means for the person), and anything a person must do first under `## Before you update` (Herdr
  Core needed, codes or devices that stop working, the relay). A change nobody using Peguwire would
  notice carries a line `no-release-note` in its commit message (or the `no-release-note` label on
  its pull request) instead; build.yml's *Release note*
  job checks one or the other. Markdown only, no HTML: the notes are shown as Markdown, and Velopack's
  `NotesHTML` copy is not sanitised, so the app must only ever show `NotesMarkdown`. Only
  `build/release-notes.cs` reads a page; it renders the GitHub release's notes and, through
  `pack.cs`, the update's (`vpk --releaseNotes`, into the feed) the same way. `build/bump.cs` makes a
  version (all checks first, every file put back if a write fails); never write a version page or
  the index row by hand, and never commit or tag for the person. Write only what the history shows.
- **`THIRD-PARTY-NOTICES.md` is generated** (`build/notices.cs`, run by `pack.cs` from the build
  it packs); never edit it by hand. Each head has its own: the desktop's at the root (beside the
  executable), the others in their project folder, embedded with `LICENSE` for About
  (`AboutView.ReadShipped`), as a phone or a page has no files beside an executable.

## Things that will bite you

- **Avalonia logs to Trace, which nobody reads**: when something graphical silently doesn't happen
  (an `OpenGlControlBase` never initialising), a throwaway build with
  `.LogToTextWriter(Console.Error, LogEventLevel.Debug, "OpenGL")` says why. It is how we learnt that
  Avalonia refuses Mesa's llvmpipe for GLX after loading it, so a Linux machine without a GPU draws
  on the processor anyway, carrying ~70 MB of GL libraries; *Rendering: Automatic* records that
  (`Rendering`, `App`) and skips the load from the next start. `AvaloniaLocator.Current` is gone in
  Avalonia 12: ask the compositor (`TryGetCompositionGpuInterop`) instead.
- **SIGTERM and Ctrl+C reach the host, not Avalonia**: `App` closes the main window on
  `ApplicationStopping`, so panes detach and the app exits. Testing on Linux, `pkill -x` sends
  SIGTERM; before this fix the window ignored it. A tar made on Windows drops the executable bit:
  `chmod +x Fili.Peguwire` after unpacking.
- **The terminal control draws nothing until `ITerminalView.StartAsync`**: fed bytes before it are
  lost silently. A finished terminal (attach answers `finished`) shows its `terminal.read` text after
  a start; that text goes through `TerminalSession.LastScreenBytes`, which strips control characters.
- **`status_ms` goes stale after a live status change**: `terminal.list`/`get` give it, the
  `status` event does not, so the mirror keeps the old time beside the new word.
  `TerminalItemViewModel` dates a word seen changing at its arrival; never show the mirror's
  `StatusMs` raw.
- **A `Run`'s `Text` binds two-way by default**: with a `StringFormat` it writes the formatted text
  back into the view model, which formats it again, until the stack overflows at start (no log
  line; run the exe in a console to see it). Bind runs `Mode=OneWay`.

- **On Windows the bar over the panes is the title bar** (`PlatformDefaults.ExtendIntoTitleBar`):
  anything clickable in it needs `WindowDecorationProperties.ElementRole="User"` (the bar's style
  gives it to every `Button`), and a `User` element must not stretch (the bar's `DockPanel` has
  `LastChildFill="False"`), or the empty bar stops dragging the window. Check with `WM_NCHITTEST` (2 caption, 1 client), which
  needs no mouse.

- **`Dispatcher.UIThread` must not be touched from another thread before Avalonia starts**: it binds
  to whichever thread touches it first, and the app then exits during startup with no window.
  Anything that posts to the UI from a timer starts in `App.OnFrameworkInitializationCompleted`.
- **`Process.GetCurrentProcess().WorkingSet64` costs ~300 ms on Windows** (it snapshots every
  process); use `Environment.WorkingSet`.
- **Automating input**: `SendKeys` from another process is blocked by the foreground lock; post
  `WM_KEYDOWN` + `WM_CHAR` + `WM_KEYUP` to the window handle. The control encodes keys itself
  (win32-input-mode when the program asks), so `WM_CHAR` alone types nothing. A window restored
  from minimized has no keyboard focus until clicked.
- **PSReadLine redraws from a stale row** in a terminal whose size changed while nobody viewed it
  (the core sets 200×120 when unviewed). It is the shell's screen, not the viewer's: check with
  `hc read` before blaming the control.
- **Every desktop run keeps a small log** even without `--log`: `%LocalAppData%\Peguwire\logs`
  (`~/.local/share/Peguwire/logs` on Linux), `peguwire-<start>-<process>.log`, kept 7 days
  (`Common/AppLog.cs`). Look there first when a run misbehaved.
- Settings live in `%AppData%\Peguwire\settings.json` (`~/.config/Peguwire/settings.json` on Linux;
  folder name frozen once published); in the
  browser, in `localStorage` key `Peguwire.settings` (`SiteStorageMedium`; the page's file system is
  in memory). A file from an older build reads missing collections as null: `SettingsStore.Load`
  fills them in.
- **System.Text.Json cannot fill `[JsonExtensionData]` through `init`**: it throws at first use.
  Those properties are `set`.
- **The source generator passes null for an `init` field the JSON leaves out**, over the
  initializer's default. A layout document without `names` (another client, a hand edit) crashed
  the first refresh until `WorkspaceDocument.Parse` filled the gaps (`Filled`); anything read from
  the core or disk needs the same.
- **Don't move keyboard focus from a pointer-press handler around buttons**: an Avalonia `Button`
  that loses focus while pressed never clicks (the pane × did nothing until the tunnel handler
  stopped focusing the terminal).
- **On Windows Herdr Core's `foreground` is always the shell** (no process groups; 0.1.21), and its
  `cwd` is the folder at the last prompt, so `cd x; claude` reports the folder before the `cd`. What an
  agent ran (*Start again*) comes from the processes under the shell on this computer
  (`ILocalProcesses`, `WindowsLocalProcesses` in the desktop head, read-only); another computer's
  terminal falls back to the reporting app's name in the shell's folder. A Claude is recorded as
  `--resume <id>` (`ClaudeSessions`): `claude --resume` picked from its list leaves no id in the
  command line. First choice is the file Claude keeps while it runs, `sessions\<pid>.json` in its
  `CLAUDE_CONFIG_DIR` (else `~\.claude`), trusted only when its `procStart` is the process's
  creation time (a reused pid's leftover says nothing); it is there while Claude sits idle. Failing
  that, Claude gives `CLAUDE_CODE_SESSION_ID` to the programs it starts, the newest of which says
  the conversation. This computer's terminals are looked at again every 30 s at a sync
  (`RecheckEvery`) even without a fresh report, counting only an agent found running under the shell. Never Claude's own environment: that is inherited, and a core started
  from inside a Claude hands that Claude's id to every terminal (2026-11-21: a new conversation was
  recorded as the old one). A plain `claude` keeps a recorded id only while it is the same process
  (its start time). That variable and `CLAUDE_CONFIG_DIR` are the only ones the reader keeps.
- **`terminal.run` with no `cwd` starts in the folder of whatever connected** (through `hc connect`,
  the app's own folder): the new-terminal dialog always sends one.
- **Automating text boxes**: a posted `WM_KEYDOWN` gets translated into a second `WM_CHAR`, so text
  boxes double every letter; post `WM_CHAR` alone there (the terminal needs all three). Ctrl/Shift
  chords can be posted after sharing keyboard state with the app's UI thread (`AttachThreadInput` +
  `SetKeyboardState`). Popups and dialogs are their own top-level windows.
- `dt.sh` doesn't list Avalonia XAML errors or warnings (`AVLN…`): on `exit=1` with no errors
  shown, grep the log it names; build with `dotnet build -v q` once to see AVLN warnings
  (`Watermark` is obsolete in Avalonia 12: `PlaceholderText`).
- **The theme floats a text box's `PlaceholderText` above it as a label once it has text**: don't
  use a placeholder as an "empty means X" hint on a box that is usually filled.
- **A right press selects a `TreeView`/`ListBox` item**, and selecting a row opens it here: the
  tree swallows right presses in a tunnel handler so a context menu moves nothing.
- **Velopack restarts without the command line** unless `WaitExitThenApplyUpdates` gets it back
  (`VelopackUpdateClient` passes this run's arguments): without them an updated `--session` run
  comes back on the person's default core.
- **`vpk pack` refuses a version `artifacts/releases` already holds**: raise `<Version>` or delete
  the folder (`pack.cs` says so first).
- **The supervisor reads `HerdrOptions.HcPath` on every attempt**, and `IOptions<HerdrOptions>`
  is the instance it holds: *Choose hc…* sets it there and calls `RetryNow`, no restart.
- A window started by the updater is not in the foreground: posted test keys go astray until it is
  activated by hand (they once opened *New terminal* twice through the palette's first entry).
- **Driving a Linux desktop over SSH** (`DISPLAY=:0 xdotool type ...` from Git Bash): non-ASCII
  text arrives double-encoded, so the screen looks garbled when the app is fine. Type ASCII only
  (`printf '\303\274'` for ü) and check the bytes with `hc read` before blaming the control.
- **Views are tested in `tst/Fili.Peguwire.ViewTests`, a process of its own** (the real `App` on
  Avalonia's headless platform, one app for the assembly): `Dispatcher.UIThread` binds to the first
  thread that touches it, and in the unit tests' process that is any test making a brush, so the
  headless app could not touch the app's static brushes (`IdentityPalette`). A view test fails on any
  error Avalonia logs, as a broken binding is only logged. A binding's `FallbackValue` is the
  target's type, not the converter's input (`False` for a `Geometry` logs an error). xUnit counts a
  cleanup failure as an *error*, which `dotnet test` reports as passed: run the test exe to see them.
  They draw for real (Skia): set `PEGUWIRE_CAPTURE` to a folder and a run saves each view as a PNG
  (main view, both sides of the pairing dialog, per theme) and `spoken-main.txt`, the automation
  tree a screen reader reads. No button, picture, field, menu item, tree row or list may be
  nameless there (tested), and a theme part with no words of its own is left out
  (`AutomationProperties.AccessibilityView` Raw), as the tree's expand arrows are.
- **A `Panel` or `Border` has no automation peer**: `AutomationProperties.Name` on one never
  reaches a screen reader. Name the element that has a peer: the `TreeViewItem` (a style), the
  terminal control itself (`TerminalPaneViewModel.SetAccessibleName`), the button.
- **A terminal dropped on the sidebar goes where it lands** (`MainViewModel.SidebarDropTarget`): on a
  workspace or a terminal in it, into that workspace; on a terminal in no workspace or the tree's
  empty area, out of its workspace. Never across computers; where it already is, nothing is sent.
  **Where it lands sets the group, never the place in it**: the list keeps its own order (pinned,
  live, then by number), so a drag draws one outline (`DropHighlight`, over the tree) round the whole
  destination: the workspace with all its terminals, or from the first terminal in no workspace to the
  list's end. No drop zone and no message (owner). After the drop the moved row is scrolled to and
  marked for a moment (`justMoved`), not selected: selecting opens it in a pane. A drag held near the
  list's top or bottom edge scrolls it (`ScrollWhileDragging`), so a small screen reaches a workspace
  out of sight; the row under a drag is hit-tested at the pointer, never taken from the event's
  source, which is stale once the list has scrolled under a still pointer.
- **A sidebar row opens on release, not on press** (`OnTreePointerPressed` holds the press back so
  it can become a drag); a `Thumb`'s drag vector is measured from the press, so don't move the thumb
  while dragging: a dragged divider moves the panes live (`MainViewModel.PreviewRatio`, slots' rects
  only) and leaves `Dividers` alone until it is let go and stored. The place held is kept in
  `_heldRatio` until then, so a refresh mid-drag (every resize makes terminals report) does not
  put the panes back: that was a jitter. A double-click resets: a divider to the middle
  (`SplitNode.DefaultRatio`, caught in a tunnel handler before the thumb starts a drag), the
  sidebar to its default width. The sidebar's edge
  (`SidebarGrip`) measures against the root for the same reason; its width is `settings.json`
  `SidebarWidth`, within `SidebarWidths`, and the drawer on a narrow view keeps the default.
- **Several windows share `settings.json`** (one process per core): `SettingsStore.Update` re-reads
  the file before applying a change; keep it that way, or one window's stale copy overwrites
  another's settings.
- **Over SSH, `hc` is often not on the PATH** of a non-interactive login (`~/.local/bin` comes from
  `~/.profile`, which `ssh host cmd` does not read): a profile names it by path
  (`.local/bin/hc connect`). A Linux core started that way stops when the login ends unless
  `loginctl enable-linger` is on.
- **Windows OpenSSH refuses a key file others can read** ("UNPROTECTED PRIVATE KEY FILE"): a key
  made from Git Bash needs `icacls <key> /inheritance:r /grant:r "%USERNAME%:F"`.
- **Test keys posted to a window you did not just start go nowhere** while someone works at the
  machine: Windows keeps the foreground with them. Check typing with `hc read`, never by pressing
  Alt or stealing focus; UI Automation's Invoke and Select work without the foreground.
- **A Debug APK installed by hand (`adb install`) dies at start** ("No assemblies found … Fast
  Deployment"): Debug builds leave the assemblies out of the APK for `-t:Install` to push. To hand
  an APK over, build with `-p:EmbedAssembliesIntoApk=true` (or install with `dotnet build
  src/Fili.Peguwire.Android -t:Install`).
- **A second Release `dotnet publish` of the Android head on top of the first can ship an APK that
  dies at launch** (`UnsatisfiedLinkError … AvaloniaAndroidApplication_1.n_onCreate`): delete its
  `obj/Release` and `bin/Release` before publishing an APK to hand over. A phone that hides logcat
  (Honor) still keeps the trace: `adb shell dumpsys dropbox --print data_app_crash`. BlueStacks runs
  an `android-arm64` APK through its ARM translation, which segfaults before .NET starts: give it an
  `android-x64` build.
- **`adb shell input tap` is not a finger on an old Android** (BlueStacks' 7.1): Avalonia gets a
  hover with no button, so nothing clicks (a tooltip may show). Write touchscreen events instead
  (`getevent -p` for the device and its 0–32767 axes; `sendevent` position, `SYN_MT_REPORT`,
  `SYN_REPORT`, then an empty report to lift). `input text` and `input keyevent` work. A pairing link
  reaches the app as `am start -a android.intent.action.VIEW -d '<link>'`; from Git Bash set
  `MSYS_NO_PATHCONV=1` or device paths turn into Windows ones.
- **Android's Back arrives as Escape at the focused element**, not as `BackRequested` (seen on
  Android 7.1): anything that must close on Back closes on Escape, in the view's top-level tunnel
  handler, or a focused row's own Esc takes it first.
- **A rule in `MainView`'s styles never matched the tree's rows** (`MainView.touch TreeViewItem`
  stayed at the theme's height though the view had the class): row styles live in the tree's own
  styles, keyed on a class the view sets on the tree (`TreeView.touch TreeViewItem`).
- **A phone or a page has no core of its own** (`CoreAccess.OnComputer` false), so `ActiveConnection`
  is remote there even without a profile: never offer this device's folders or pickers for a core.
- **sshd runs a key's command through the account's shell, which may be PowerShell**
  (`HKLM\SOFTWARE\OpenSSH\DefaultShell`): PowerShell neither waits for a GUI-subsystem program (the
  app is `WinExe`) nor gives it the session's pipes, so the login ends at once and nothing runs. A
  key's command must be a console program (`Fili.Peguwire.HcConnect`). A GUI-subsystem .NET process
  also hands a child it does not redirect no usable standard handles: relay through pipes you own.
- **Unelevating sshd's token takes `CreateRestrictedToken` with `LUA_TOKEN`** (ADR-0022): an admin's
  SSH token has elevation type *default* and no linked token, and a Safer "normal user" token still
  reports `TokenIsElevated`, so Herdr Core asks for a High pipe label a Medium token may not set
  (`core.log`: ERROR_PRIVILEGE_NOT_HELD). Testing it needs a real elevated SSH login: a throwaway
  key in `administrators_authorized_keys` (the person's UAC) whose forced command runs the dev
  build's helper on a scratch session; remove it afterwards.
- **An administrator's key on Windows goes to `administrators_authorized_keys`** (sshd's default
  `Match Group administrators`); sshd never reads their `~/.ssh/authorized_keys`.
  `IsInRole(Administrator)` is false unelevated (UAC keeps the group deny-only): check the SID in
  the token's claims, group or deny-only (`SshPairingMethod.AdministratorKeysElsewhere`).
- **The AppImage needs FUSE's `fusermount`** (`fuse3`): a minimal Linux install lacks it and the
  AppImage stops with its own FUSE message, not ours.
- **Ending ssh does not end its askpass helper** (on Windows not at all, on Linux it is orphaned):
  the helper watches its parent (`ParentProcess`) and exits with it, which closes the dialog. Keep
  that, or a timed-out attempt leaves a question open that nothing will read.
- **Testing ssh's questions**: give the profile's ssh `-o UserKnownHostsFile=<scratch file>
  -o PubkeyAuthentication=no` so it must ask for both. In the VM, `pkill -f <path>` in an
  `ssh vm '…'` command that also contains that path kills its own shell (exit 255): run a script.
- **Paste goes through the control** (`TermControl.PasteAsync`, bracketed when the program asked);
  a paste it flags (several lines without bracketed paste, or large) is dropped unless
  `ConfirmPasteAsync` says yes, which the window's confirmation does.

## Identity

`com.filiarrochada.peguwire` (bundle id), app-data folder and Velopack `packId` `Peguwire`. Permanent
once published.
