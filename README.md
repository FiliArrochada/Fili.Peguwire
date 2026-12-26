<div align="center">

<h1>
  <img src="src/Fili.Peguwire.GUI/Assets/fili-icon.png" alt="" width="96"><br>
  Peguwire
</h1>

[![License: All rights reserved](https://img.shields.io/badge/License-All_rights_reserved-5b4fe0.svg?style=for-the-badge)](LICENSE)
[![.NET 10](https://img.shields.io/badge/.NET-10-512bd4.svg?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![UI: Avalonia 12](https://img.shields.io/badge/UI-Avalonia_12-8b44ac.svg?style=for-the-badge)](https://avaloniaui.net/)
[![Herdr Core 0.1.22](https://img.shields.io/badge/Herdr_Core-0.1.22-2e7d32.svg?style=for-the-badge)](https://github.com/herdrdev/herdr-core)
[![Platforms: Windows, Linux, Android, browser](https://img.shields.io/badge/Platforms-Windows_%7C_Linux_%7C_Android_%7C_browser-0078d4.svg?style=for-the-badge)](#layout)
[![Testing: xUnit](https://img.shields.io/badge/Testing-xUnit-ad1457.svg?style=for-the-badge)](https://xunit.net/)
[![Status: released](https://img.shields.io/badge/Status-released-2e7d32.svg?style=for-the-badge)](docs/built.md)

[Run](#run) · [Build and test](#build-and-test) · [Package](#package) · [Layout](#layout) · [Licence](#licence)

</div>

<p align="center">
  <em>Not affiliated with the herdr project; "Herdr" names the software Peguwire talks to.</em>
</p>

A desktop viewer for [Herdr Core](https://github.com/herdrdev/herdr-core) (`hc`), the runtime that
keeps terminals and coding agents alive after their windows close. Peguwire lists every terminal
the core runs, with the status its program reported, and shows any of them live: type into it,
close the app, open it again, and the same programs are still there, mid-task.

**Using Peguwire:** the [guide](docs/guide/README.md) covers installing, terminals, agents, layouts,
pairing a phone, reaching a computer from anywhere, shortcuts and troubleshooting.

**Status:** released and in use (latest [0.5.0](docs/versions/0.5.0.md)) on Windows and Linux,
Android and in a browser; iOS and macOS are not run yet. What it does today, area by area, is
[docs/built.md](docs/built.md); what is left is [docs/plan.md](docs/plan.md).

## Run

Peguwire needs Herdr Core installed (it never bundles, starts, stops or updates a core of its own).

```sh
dotnet run --project src/Fili.Peguwire.Desktop                                  # your default hc session
dotnet run --project src/Fili.Peguwire.Desktop -- --session scratch             # another session, this run only
dotnet run --project src/Fili.Peguwire.Desktop -- --log peguwire.log            # debug log: attaches, input sizes, UI lag
dotnet run --project src/Fili.Peguwire.Desktop -- --transport hc-connect        # direct, hc-connect, or (default) direct then hc connect
dotnet run --project src/Fili.Peguwire.Desktop -- --settings scratch.json      # another settings file, this run only
dotnet run --project src/Fili.Peguwire.Desktop --launch-profile Demo            # debug builds: a demo core with an agent in every state
dotnet run --project src/Fili.Peguwire.Desktop -- --profile box                 # one saved connection alone (Settings → Connections)
dotnet run --project src/Fili.Peguwire.Desktop -- --local                       # this machine's core alone
```

Closing the window only detaches; every program keeps running in the core. Every run also keeps a
small log of its own (Settings › General › *Open log folder*; *Copy diagnostics* for a bug report).

**Layouts**: split any pane right or down (toolbar, `Alt+Shift+Plus`/`Minus`, the command palette),
up to eight per workspace; drag a terminal from the sidebar or a pane's title onto a pane (its middle
swaps, an edge splits), drag the dividers, close a pane with its ×. A pane can hold several terminals
as tabs. The layout lives in the core, so another Peguwire on the same core shows the same layout. A workspace's menu sets its terminal colours.

**Another machine's core**: pair it, or add a connection. *Pair* (the + beside
*Computers*, or the palette) has two sides. On the machine to be reached, *Give access* makes a
key that may run only `hc connect` there, adds it to that machine's SSH server (one Windows prompt on
an administrator account) and shows a code, as a QR code and as text, with the address and port to
offer. On the other device, *Get access* takes the code and keeps the key in the system's
secret store (Windows DPAPI, the Linux desktop keyring, a phone's Keystore or Keychain). *Unpair*
and *Forget* undo each side. For a machine reached another way (a jump host, WSL, a script), add a
connection in *Settings → Connections*: a name and a command that speaks hc's protocol on its input
and output, such as `ssh box hc connect --session work`. When ssh asks for a password, a key's
passphrase or whether to trust a computer it has not met, Peguwire shows the question with ssh's own
words and keeps no copy of the answer; with a key or an agent nothing is asked. Paired and typed
computers show in the same window, connected
at start: each computer in the sidebar with its workspaces under it (or every workspace in one list,
a Settings choice), one *Agents* list for all, and a badge (short name and colour, set in Settings)
on whatever comes from which computer. A workspace's panes may show terminals from several computers side by side.
A computer that does not answer at start is tried three times, then waits. After that, or if the
line drops, Peguwire waits for *Reconnect*: from
here a dropped line and a stopped core look the same, and reconnecting starts Herdr Core there.
Machines the core itself added (`hc machine add`) show at the foot of the sidebar, and their
terminals in the list as `machine/tN`.

## Build and test

```sh
dotnet build Fili.Peguwire.sln
dotnet test --solution Fili.Peguwire.sln
```

The solution builds every head, so it needs the `android`, `ios` and `wasm-tools` workloads
(`dotnet workload install android ios wasm-tools`). Without them, test as CI does:
`dotnet test --project tst/Fili.Peguwire.CoreTests` (the UI-free libraries alone),
`dotnet test --project tst/Fili.Peguwire.UnitTests` and `dotnet test --project tst/Fili.Peguwire.ViewTests`
(these two build the desktop app and everything it references).

The terminal control is the published Devolutions.Terminal.Control package (2026.3.8 or later:
the first with the control's replies and focus kept apart from typing, ADR-0004). Only to work on
the control itself, build against a clone of `devolutions-terminal`:

```sh
dotnet build Fili.Peguwire.sln -p:DevolutionsTerminalSrc=<path to the clone>
```

or set `DevolutionsTerminalSrc` in the environment; the build then says it used the clone. Clone it
beside this repo, not inside it, or its projects pick up this repo's `Directory.Build.props`.

HerdrNet, the protocol library, comes from nuget.org like every other package.

## Package

The build scripts are C# file apps (.NET 10, `dotnet run <file>`; `-- --help` lists each one's options):

```sh
dotnet run build/pack.cs -- --update-url <GitHub repository URL or Velopack feed>   # --terminal-src <clone>: the control from a local clone
dotnet run build/pack.cs -- --runtime linux-x64 --update-url <same>                  # AppImage, made from Windows too
dotnet run build/notices.cs                                                          # THIRD-PARTY-NOTICES.md only
dotnet run build/relay.cs                                                            # the relay's binaries (docs/relay.md); -- --site none skips the browser page (no wasm-tools)
dotnet run build/reporters.cs                                                        # the agents' reporter for this system (a dev build offers no agent set-up without it)
```

On Windows, `pack.cs` needs Visual Studio's C++ build tools: the Remote Desktop plug-in and the
`hc connect` helper are NativeAOT.

**Releases are made by GitHub.** `.github/workflows/build.yml` tests every push to master and every
pull request on Windows and Linux. **What changed is written in [docs/versions/](docs/versions/README.md)** as
each change lands: a change to `src/` adds its line to `unreleased.md` (build.yml checks it), or
carries `no-release-note` in its commit message (or as its pull request's label). `dotnet run build/bump.cs -- --version <version>` makes that page the
version's and moves `<Version>` in `Directory.Build.props`. Pushing a tag `v<Version>` (on master,
matching `<Version>`, with its page, or the release refuses) runs `release.yml`: the tests again,
then, once approved in the `release` environment, it packs Windows and Linux with `build/pack.cs`
and publishes both, with the update feeds and delta packages against the previous release, as that
tag's GitHub release; then it attaches the signed Android APK and pushes the relay's image. The version's page is that release's notes and, packed into the update, the
notes installed copies read. Installed copies update from those releases. One-time setup is in the
header of `release.yml`.

The AppImage runs through FUSE: the machine needs `fusermount` (package `fuse3`, on every full
desktop) and `libfuse2` (`libfuse2t64` on Debian 13 and Ubuntu 24.04).

macOS packages (`--runtime osx-arm64`/`osx-x64`) are made on a Mac: Velopack cannot build, sign
or notarise an app bundle elsewhere.

`pack.cs` publishes a self-contained win-x64 build, regenerates `THIRD-PARTY-NOTICES.md` from
what that build ships, and packs it with Velopack (`vpk`, pinned in `dotnet-tools.json`) into
`artifacts/releases`: `Peguwire-win-Setup.exe` (per-user install, no admin), a portable zip, full
and delta packages, and the feed files to upload. The version is `<Version>` in
`Directory.Build.props`; the folder keeps earlier versions so deltas can be made. The installer
never installs, starts or updates Herdr Core. Builds are unsigned until a code-signing
certificate is set up (`vpk pack --signParams`).

## Layout

| Path | What |
|---|---|
| `src/Fili.Peguwire` | the shared app (library): `Shell/`, `Connection/`, `Terminals/`, `TerminalPane/`, `Workspaces/`, `NewTerminal/`, `Templates/`, `Pairing/`, `AgentSetup/`, `Sessions/`, `Pasture/`, `Settings/`, `Updates/`, `Icons/`, `Themes/`, `Localization/`, `Common/`; `PeguwireServices` registers what every head shares |
| `src/Fili.Peguwire.Translations` | every user-facing string, in four languages |
| `src/Fili.Peguwire.Transport` | what every way to pair shares (ADR-0019), no UI: the contracts, the code format, the computer's certificate, device tokens; `.Ssh`, `.Web`, `.Relay`, `.Rdp` each reach a computer one way (their `.Host` lets devices in, `Relay.Server` is the relay a person deploys: [docs/relay.md](docs/relay.md); `Relay.Browser` is a page's TLS through it; `Rdp.Plugin` is mstsc's plug-in) |
| `src/Fili.Peguwire.Site` | the browser head's files as the web gateway and the relay serve them |
| `src/Fili.Peguwire.Command` | `peguwire`, the reporter agents' hooks run (NativeAOT, design 22) |
| `src/Fili.Peguwire.Agents` | the formats the reporter writes and the app reads |
| `src/Fili.Peguwire.HcConnect` | the console helper an administrator's SSH key runs on Windows (ADR-0022) |
| `src/Fili.Peguwire.Desktop` | the desktop head (Windows, Linux, macOS): arguments and host, Velopack updates, notifications, `bridge` |
| `src/Fili.Peguwire.Android`, `.iOS`, `.Browser` | single-view heads: the same app in one view. A phone reaches a computer by joining it (ADR-0014); the browser is served by a computer's web gateway or the person's relay and reaches its core through it (ADR-0019) |
| `tst/Fili.Peguwire.CoreTests` | the UI-free libraries (`Fili.Peguwire`, `.Layout`, `.Agents`) with no Avalonia, no GUI and no transport host: view models, documents, layout, the companion; where mutation testing runs |
| `tst/Fili.Peguwire.UnitTests` | the rest below the views: what needs the GUI library, the transports, the reporter command, the brains |
| `tst/Fili.Peguwire.ViewTests` | the views built with the app's theme on Avalonia's headless platform, in every theme variant |
| `build/` | C# file apps: `pack.cs` (installer and update packages), `notices.cs` (third-party notices), `release-notes.cs` (a version's notes, from its page), `bump.cs` (the next version), `relay.cs` (the relay), `reporters.cs` (the reporter per system) |
| `.github/workflows/` | `build.yml` tests every push to master and every pull request; `release.yml`: a pushed `v*` tag packs and publishes the GitHub release |
| `docs/` | [README.md](docs/README.md) maps them: [built.md](docs/built.md), [plan.md](docs/plan.md), the guide, designs, decisions, release notes |
## Licence

All rights reserved; see [LICENSE](LICENSE). Third-party components keep their own licences, listed
in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) (generated; shipped with the app and shown in
*About*).
