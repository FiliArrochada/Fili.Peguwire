# M1 spike — terminal control bake-off

Throwaway code. The conclusion is ADR-0004 (`../../docs/adr/0004-terminal-control-devolutions.md`).
Both projects take the HerdrNet package and expect a herdr-core session to talk to
(default `herdrnet-probe`; start it with `HC_SESSION=herdrnet-probe hc ls`).

## M1.Bakeoff (headless, four VT engines)

```sh
dotnet run --project M1.Bakeoff -- modes                       # DECRQM / DSR / width probes
dotnet run --project M1.Bakeoff -- record --out <dir> [--repo <git repo for a git-log recording>]
dotnet run --project M1.Bakeoff -- compare --in <dir>         # each engine vs the core's terminal.read
dotnet run -c Release --project M1.Bakeoff -- bench --in <dir>
```

Recordings hold real terminal output (paths, user names); keep them out of any repository.

## M1.Window (one control per run, live)

```sh
dotnet run --project M1.Window -- --control devolutions   # or iciclecreek, royal
dotnet run --project M1.Window -- --control royal --terminal t7
```

It takes the published Devolutions control; to try a patched clone with the input-source hooks,
add `-p:DevolutionsTerminalSrc=<clone>` to the `dotnet run`.

Without `--terminal` it starts (or reuses) a shell named `m1-window-<control>` in the session.
Closing the window only detaches. The status bar shows bytes/s and the UI thread's worst lag per
second. Each run appends to `m1-window.log` next to the executable (input sizes only, plus a
`stats` line per second: bytes/s, working set, GC heap, UI lag).

```sh
dotnet run --project M1.Window -- --control devolutions --reattach 20 --exit-after 90 --type "cmd /c type <big file>\r"
```

`--reattach N` detaches and attaches again N times and logs the time to a drawn first paint;
`--type` types once attached (after the reattach runs); `--exit-after S` closes the window.

Checklist to run by hand in each control: Ctrl/Alt/function keys in pwsh and vim, mouse in vim
(`:set mouse=a`), paste (bracketed), select and copy, IME, resize the window, a flood
(`1..200000 | % { "line $_" }`), and Claude Code and Codex running live.
