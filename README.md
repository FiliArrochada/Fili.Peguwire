# Peguwire

A desktop viewer for [Herdr Core](https://github.com/herdrdev/herdr-core) (`hc`), the runtime that
keeps terminals and coding agents alive after their windows close. Peguwire lists every terminal
the core runs, with the status its program reported, and shows any of them live: type into it,
close the app, open it again, and the same programs are still there, mid-task.

Not affiliated with the herdr project; "Herdr" names the software Peguwire talks to.

**Status:** pre-alpha. Vertical slice 1 works against hc 0.1.18 on Windows and on Linux (Debian 13,
X11): connect, list, select, show, type, close, reopen and reattach (`docs/design/07-mvp-scope.md`).

## Run

Peguwire needs Herdr Core installed (it never bundles, starts, stops or updates a core of its own).

```sh
dotnet run --project src/Fili.Peguwire                                  # your default hc session
dotnet run --project src/Fili.Peguwire -- --session scratch             # another session, this run only
dotnet run --project src/Fili.Peguwire -- --log peguwire.log            # debug log: attaches, input sizes, UI lag
dotnet run --project src/Fili.Peguwire -- --transport hc-connect        # auto (default), direct or hc-connect
dotnet run --project src/Fili.Peguwire -- --profile box                 # a saved connection (Settings → Connections)
dotnet run --project src/Fili.Peguwire -- --local                       # this machine's core, whatever Start with says
```

Closing the window only detaches; every program keeps running in the core.

**Layouts**: split any pane right or down (toolbar, `Alt+Shift+Plus`/`Minus`, the command palette),
up to eight per tab; drag a terminal from the sidebar or a pane's title onto a pane (its middle swaps,
an edge splits), drag the dividers, close a pane with its ×. The layout lives in the core, so another
Peguwire on the same core shows the same tabs. A workspace's menu sets its terminal colours.

**Another machine's core**: add a connection in *Settings → Connections*, a name and a command that
speaks hc's protocol on its input and output, such as `ssh box hc connect --session work`. SSH has
to log in without asking (a key or an agent). Each connection opens in a window of its own (*Open …
in a new window* in the command palette). If the line drops, Peguwire waits for *Reconnect*: from
here a dropped line and a stopped core look the same, and reconnecting starts Herdr Core there.
Machines the core itself added (`hc machine add`) show at the foot of the sidebar, and their
terminals in the list as `machine/tN`.

## Build and test

```sh
dotnet build Fili.Peguwire.sln
dotnet test --solution Fili.Peguwire.sln
```

The terminal control is Devolutions.Terminal.Control. Its published package works, but for input
routed by source (the control's own replies and focus kept apart from typing, ADR-0004) build
against a clone of `devolutions-terminal` carrying the input-source hooks:

```sh
dotnet build Fili.Peguwire.sln -p:DevolutionsTerminalSrc=<path to the clone>
```

or set `DevolutionsTerminalSrc` in the environment. The build prints which one it used.

HerdrNet, the protocol library, is built from its repository beside this one until it is on
nuget.org.

## Package

```powershell
pwsh build/pack.ps1 -UpdateUrl <GitHub repository URL or Velopack feed>   # -TerminalSrc <clone> for the patched control
pwsh build/pack.ps1 -Runtime linux-x64 -UpdateUrl <same>                   # AppImage, made from Windows too
pwsh build/notices.ps1                                                     # THIRD-PARTY-NOTICES.md only
```

The AppImage runs through FUSE: the machine needs `fusermount` (package `fuse3`, on every full
desktop) and `libfuse2` (`libfuse2t64` on Debian 13 and Ubuntu 24.04).

macOS packages (`-Runtime osx-arm64`/`osx-x64`) are made on a Mac: Velopack cannot build, sign
or notarise an app bundle elsewhere.

`pack.ps1` publishes a self-contained win-x64 build, regenerates `THIRD-PARTY-NOTICES.md` from
what that build ships, and packs it with Velopack (`vpk`, pinned in `dotnet-tools.json`) into
`artifacts/releases`: `Peguwire-win-Setup.exe` (per-user install, no admin), a portable zip, full
and delta packages, and the feed files to upload. The version is `<Version>` in
`Directory.Build.props`; the folder keeps earlier versions so deltas can be made. The installer
never installs, starts or updates Herdr Core. Builds are unsigned until a code-signing
certificate is set up (`vpk pack --signParams`).

## Layout

| Path | What |
|---|---|
| `src/Fili.Peguwire` | the app: `Shell/`, `Connection/`, `Terminals/`, `TerminalPane/`, `Workspaces/`, `NewTerminal/`, `Settings/`, `Updates/`, `Common/` |
| `tst/Fili.Peguwire.UnitTests` | view models, layout document, settings, shortcuts, updates |
| `build/` | `pack.ps1` (installer and update packages), `notices.ps1` (third-party notices) |
| `docs/design/` | research, architecture, SDK API, UX, MVP scope, roadmap, blueprint, scorecard |
| `docs/adr/` | decisions |
| `spikes/` | throwaway M0/M1 code; deleted before the first release |

## Licence

All rights reserved; see [LICENSE](LICENSE). Third-party components keep their own licences, listed
in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) (generated; shipped with the app and shown in
*About*).
