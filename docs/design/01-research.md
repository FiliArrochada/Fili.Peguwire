# 01 — Research report: Herdr Core

Phase 1 of the Peguwire / Herdr.NET design (Deliverable 1). Checked 2026-11-07 against
`herdrdev/herdr-core` at commit `cd12ddd` (tags up to `v0.1.18`, schema `info.version` 0.1.18) and
`herdrdev/herdr-app` 0.1.13. No `hc` is installed on the design machine yet, so nothing below has
been confirmed at runtime; the first spike (M0 in [02](02-baseline-architecture.md)) does that.

Every claim is tagged:

- **[C]** confirmed from the official repository (docs, schema or source),
- **[V]** needs runtime or deeper source verification,
- **[SDK]** an abstraction proposed by us,
- **[EXT]** would need a change to Herdr Core.

## 1. Sources

| Source | What it is | Authority |
|---|---|---|
| [herdrdev/herdr-core](https://github.com/herdrdev/herdr-core) | `hc`, the core: Rust, Apache-2.0, pushed daily | Primary. The org's own repo; the README calls it the base for "your own app". |
| `schema/hc.openrpc.json` in it | OpenRPC 1.3.2 document of the whole request/response API, generated from the Rust types; `hc schema` and `rpc.discover` return the same at runtime | Primary for methods, params, results |
| `schema/README.md` in it | Connection modes, framing, attach streams, events, documents, status | Primary for what OpenRPC cannot describe |
| `docs/security.md`, `docs/commands.md`, `docs/machines.md` in it | Endpoints, state, trust, CLI | Primary |
| [herdrdev/herdr-app](https://github.com/herdrdev/herdr-app) | The official desktop app (Rust, Apache-2.0, libghostty renderer, JS "mods") | Reference for client conventions (`docs/labels.md`), not for our code |
| [herdrdev/herdr](https://github.com/herdrdev/herdr) | The terminal UI product (Rust, Apache-2.0) | Context only |

The core is young (first commit in this clone's window 2026-11-02, release `v0.1.18`) and moves
fast. **The installed core's `rpc.discover` output is the final authority**, not this report.

## 2. What Herdr Core is

- **[C]** `hc` runs programs and coding agents in terminals that outlive their viewers. "Core draws
  nothing." Holder processes own the PTYs, so a core restart or `hc update` leaves programs running.
- **[C]** Platforms: Linux and macOS on x86_64 and aarch64 (Linux builds static), Windows x86_64.
  On Windows, templates and quoted shell lines need `sh` on PATH (Git for Windows). ConPTY is used
  and its licence ships with the build.
- **[C]** Licence: **Apache-2.0** (core, app, TUI). Redistribution of binaries is allowed with the
  licence and NOTICE/third-party notices (`hc --licenses` prints them). Apache-2.0 grants no
  trademark rights: "Herdr" may be used descriptively ("for Herdr Core"), not as our brand.
- **[C]** Install: `releases.herdr.dev` installer scripts (sh / PowerShell), Homebrew, nix, mise or
  a system package; `hc update` self-updates (SHA-256 against a manifest, no separate signing key;
  Windows signing conditional).

## 3. Concepts (and what is *not* there)

| Concept | Status | Notes |
|---|---|---|
| **Terminal** | [C] | The unit. Address `t7` (forever on this core) or `machine/t7`; optional unique `name` (1–32 of `a-z0-9-_.`). `state`: `live` / `finished`. Carries `argv`, `cwd`, `labels`, `status`, `turn`, `title`, `cols`/`rows`, `foreground`, `parent`, `keep`, `exit_code`, `reason`, `screen` (`exact`/`inexact`). |
| **Session** | [C] — but not what the brief means | `HC_SESSION` selects a *separate core* with its own state dir and endpoint (default `default`). Useful for tests; not a security boundary. There is **no "session" grouping of terminals**. |
| **Agent** | [C] — not a separate entity | An agent is a terminal whose program reports status. Core "does not recognize agent brands". |
| **Status** | [C] | Program-reported via **OSC 7501** (Program Status Protocol): `state` ∈ `idle, working, done, blocked, error, …` plus `kind` (`permission`/`question`/`auth` when blocked), `msg`, `title`, `progress` 0–100, `app`. Extra records by id in `records`. `reported` says whether it ever reported. **Never inferred from screen text.** |
| **Turn** | [C] | Counter that rises each time status leaves `working`. |
| **Labels** | [C] | Free-form `key=value`, never interpreted by core; filterable in list/subscribe. |
| **Documents** | [C] | `doc.get`/`doc.set`: opaque JSON ≤ 1 MiB, optimistic versioning (`conflict` on stale write), persisted in core state, survive restart. API-only. |
| **Workspace / layout / tab** | **not in core** | Ours [SDK/app]. The official app keeps its layout in document `herdr-app`. |
| **Machines** | [C] | `machine.add` dials another core over SSH (or custom `via`); its terminals join the same list and event stream as `machine/t7`. |
| **Templates** | [C] | Named agent roles (`templates.list`); `terminal.run` with a template name in `argv[0]`. |
| **Parent/child** | [C] | Terminals started from a terminal become children; children end with their parent unless `outlive_parent`. |
| **Keep** | [C] | `keep: true` replaces a lost program with a fresh shell in place (never re-runs the command). |

## 4. Transport and protocol

### 4.1 Endpoints [C]

| OS | Endpoint |
|---|---|
| Unix | Unix socket `<session>.sock` under `$XDG_RUNTIME_DIR/herdr-core/`, else `/run/user/<uid>/herdr-core/` if it exists, else the session state dir `~/.local/state/herdr-core/<session>/` |
| Windows | Named pipe in `\\.\pipe\` with prefix `herdr-core-<USERNAME, ASCII alphanumerics only>-` then `<session>.sock` — **[V]** exact final name to be confirmed at runtime |
| Override | `HC_SOCKET`, else `socket` in `config.toml` (`~/.config/herdr-core/` or `%APPDATA%\herdr-core\`, `XDG_CONFIG_HOME` honoured) |
| Any | **`hc connect`**: the same protocol over stdin/stdout. `ssh box hc connect` is a remote core. |

Access control is the OS account: socket dirs mode 0700, pipe ACL = current user + SYSTEM, integrity
label blocks lower-integrity callers. No API password. **Anyone who can connect can run commands as
the user.**

[V] Whether connecting to the endpoint auto-starts a stopped core (the CLI "starts a background core
when it needs one"; whether `hc connect` does too, and how a third-party client should start one —
probably by running `hc` itself).

### 4.2 Plain mode [C]

JSON-RPC 2.0, **one message per line** (newline-delimited). Errors are JSON-RPC errors with
`code: -32000` and `data: { kind, hint }`. Stable kinds seen in the schema: `not_found`,
`unavailable`, `conflict`, `invalid_params`, `name_taken`, `needs_framed`, `incompatible`,
`unsupported_generation`, `needs_update`, `spawn_failed`, `unreachable`, `machine_unknown`, `io`,
`internal`, … (full list is in the schema; treat the set as open).

### 4.3 Framed mode [C]

`hello { framed: true, generation: 1 }` switches the connection to framed mode **after its reply**.
Attach and per-subscription event channels need it.

```
[channel u32 LE][kind u8][len u32 LE][payload ≤ 16 MiB]
```

| kind | name | payload |
|---|---|---|
| 0 | DATA | channel 0: one JSON-RPC message; other channels: stream bytes |
| 1 | CREDIT | u32 LE: bytes the receiver consumed |
| 2 | CLOSE | channel over; from core, a JSON reason |
| 3 | RESIZE | u16 LE cols, u16 LE rows (viewer→core; core→observer when negotiated) |
| 4 | FOCUS | viewer→core: 1 gained, 0 lost |
| 5 | FACTS | viewer→core: JSON `Display` (fg, bg, cursor colours, cell px size) |
| 6 | AUTOMATIC_INPUT | viewer→core: terminal-generated replies, not human activity (only if negotiated) |

- Channel 0 calls "run side by side": **concurrent requests, correlated by `id`**.
- **Flow control:** each stream starts with 256 KiB of credit; the viewer returns CREDIT for bytes
  it has written out; > 4 MiB behind → fresh repaint instead of backlog. A stalled stream never
  blocks channel 0 or other streams.
- **Ordering:** "The attach reply precedes stream frames" — the client must be ready to route
  frames for a channel as soon as it has read the reply (see design note R-3 in 02).

### 4.4 Handshake and versioning [C]

`hello` → `HelloResult { generation, version, core { id, name }, framed, methods[], features[] }`.

- **Protocol generation 1**, status "preview (version 0.x)". The API "only grows": a test in core
  fails on any change that would break a client of `released.openrpc.json` (removed method/field,
  new required input, narrower input, new kind of value in an answer). A real break means a new
  generation.
- Feature flags gate newer behaviour: `automatic_input`, `resize_notifications` (must be in
  `hello.features` *and* confirmed in the `terminal.attach` reply).
- `core.id` is permanent until state is wiped; `seq` (events) restarts with each core process.

### 4.5 Methods (35, schema 0.1.18) [C]

| Area | Methods | Used by the MVP |
|---|---|---|
| Handshake/server | `hello`, `server.status`, `server.stop`, `server.restart`, `rpc.discover` | `hello`, `server.status` |
| Terminals | `terminal.run`, `.list`, `.get`, `.kill`, `.rm`, `.keep`, `.label`, `.read`, `.attach`, `.send`, `.wait`, `.keys`, `.interrupt`, `.put` | run, list, attach, kill, label |
| Events | `events.subscribe` | yes |
| Documents | `doc.get`, `doc.set` | yes (workspaces) |
| Templates | `templates.list` | should-have |
| Machines | `machine.add`, `.list`, `.connect`, `.rename`, `.rm` | deferred |
| Files/exec | `file.read`, `file.write`, `file.edit`, `machine.exec` | deferred |

The official app's whole surface is 9 methods: `terminal.run, terminal.list, terminal.kill,
terminal.label, terminal.attach, terminal.keep, doc.get, doc.set, events.subscribe`. That is a good
sizing hint for our MVP.

### 4.6 Attach streams [C]

`terminal.attach { terminal, cols, rows, history?, observe?, display?, resumed?,
resize_notifications? }` → `AttachResult { channel, terminal, resize_notifications,
automatic_input }`.

1. Core sends the **first paint** on the channel: current screen, optional `history` lines,
   latest status and title, and `CSI ?9001h`/`l` (whether the program asked for **win32-input-mode**,
   as ConPTY does). Then raw program output, minus queries core already answered.
2. Viewer sends keys as DATA (bytes; **core never encodes keys** — a viewer that honours 9001 must
   send win32-input-mode key events itself), RESIZE/FOCUS/FACTS as they change.
3. The last *active* viewer (attached, typed, resized, focused) owns the size; `observe` viewers
   never type or resize.
4. Detach: viewer sends CLOSE, core answers an empty CLOSE. Program end: CLOSE with
   `{"reason":"exited","exit_code":0,"signal":null}`. Loss of a kept terminal closes the stream;
   wait for `restarted` and attach again. `resumed: true` = back after a dropped line.

**This is a byte stream for a full VT emulator, not lines.** Terminal output must be fed to a
VT parser; the viewer must answer terminal queries (tagged AUTOMATIC_INPUT where negotiated).

### 4.7 Events [C]

`events.subscribe { terminal?, children_of?, labels? }` → snapshot `{ seq, terminals, channel? }`,
then notifications `event { seq, type, terminal, data }`, `heartbeat { seq }` every 15 s, and
`missed { seq, terminals }` (fresh snapshot; drop events whose `seq` ≤ it). Plain mode: the
connection carries only notifications afterwards; framed mode: a dedicated channel (JSON lines,
with credit).

Event types and how to apply them are specified in a table (`created`, `lost`, `restarted`, `keep`,
`finished`, `removed`, `status`, `turn`, `title`, `labels`, `size`, `foreground`, `doc`). After a
reconnect: take a fresh snapshot, then re-read documents ("subscribe before reading").

### 4.8 Other clients' conventions [C, herdr-app `docs/labels.md`]

Herdr clients share two pieces of state through labels: `herdr.seen=<turn>` (last turn a person
looked at; drives "done/unread") and `herdr.pinned=1`. Derived display state: `blocked`/`error` →
needs you; `working` → working; otherwise **done** when `turn > herdr.seen`, else **idle**.
Honouring this convention makes Peguwire interoperate with the official app and TUI for free. It is
a written spec, not code, so following it copies nothing.

## 5. Capability matrix against the brief

| Brief requirement | Verdict |
|---|---|
| Talk to core without its desktop app | **[C]** documented public API, "build your own client" |
| Async, concurrent requests, notifications | **[C]** |
| Interactive terminals | **[C]** attach stream, keys as bytes |
| Terminal history | **[C]** `history` on attach, `terminal.read` (text) |
| Resize | **[C]** RESIZE frames; last active viewer wins |
| Lifecycle events | **[C]** `events.subscribe` |
| Reattach after app restart | **[C]** terminals belong to holders; attach again by address |
| Closing the app doesn't kill sessions | **[C]** by design (closing a viewer ends nothing) |
| Agent status | **[C]** only what OSC 7501 reports; unknown = no status |
| Backpressure | **[C]** CREDIT protocol |
| Protocol versioning | **[C]** generation + additive schema + feature flags |
| "Sessions" as a grouping | **[SDK/app]** — use labels + a document; `HC_SESSION` is a different core |
| Workspaces, layouts, tabs | **[app]** stored in a core document (shared) and/or locally |
| Remote connections | **[C]** via core's own machines, or `ssh host hc connect` |
| Per-client auth / permissions / audit | **[EXT]** none in core; out of scope |
| Semantic agent states beyond 7501 | **[EXT]** — and explicitly rejected by core's design |

## 6. Dependencies for our side

| Need | Candidates | Status |
|---|---|---|
| Transport | .NET `NamedPipeClientStream`, `Socket` with `UnixDomainSocketEndPoint`, `Process` stdio for `hc connect` | built in |
| Framing/IO | `System.IO.Pipelines` | built in, fits CREDIT = consumed bytes |
| JSON | `System.Text.Json` source generation | built in |
| VT engine + Avalonia control | Iciclecreek.Avalonia.Terminal (XTerm.NET, Avalonia 12), AgentSpace.Avalonia.XTerm (VtNetCore-derived), XtermSharp (alpha), or **libghostty-vt** (C API, used by both herdr-core and herdr-app) behind our own Avalonia renderer | **[V]** — the largest open risk; spike M1 |

Sources for the terminal-control candidates:
[Terminal.Emulation](https://www.nuget.org/packages/Terminal.Emulation/0.4.0),
[AgentSpace.VtDotNet](https://packages.nuget.org/packages/AgentSpace.VtDotNet),
[MTerminal/Iciclecreek.Avalonia.Terminal](https://www.nuget.org/packages/MTerminal.Avalonia.Terminal/),
[AgentSpace.Avalonia.XTerm](https://feed.nuget.org/packages/AgentSpace.Avalonia.XTerm/),
[XtermSharp.Wpf](https://www.nuget.org/packages/XtermSharp.Wpf),
[libghostty docs](https://libghostty.tip.ghostty.org/),
[libghostty announcement](https://mitchellh.com/writing/libghostty-is-coming),
[Ghostling (heise)](https://heise.de/-11222728). Licences, activity and byte-source support of each
are **not yet checked**.

## 7. Unknowns (each with a way to close it)

| # | Unknown | How to close |
|---|---|---|
| U1 | Exact Windows pipe name; whether connecting starts a stopped core | M0 spike: install `hc`, connect directly and through `hc connect` |
| U2 | `hc connect` overhead vs direct endpoint (latency, throughput under a flood) | M0: measure both with `yes`-style output |
| U3 | Whether the framed `events.subscribe` channel needs CREDIT like attach | M0 + read `events.rs` |
| U4 | Which Avalonia VT control accepts an external byte source, handles win32-input-mode, alt screen, mouse, OSC 8/52, and keeps 60 fps under a flood | M1 spike with the candidates above against Claude Code and Codex |
| U5 | Which terminal identity (`TERM`, `TERM_PROGRAM`) to pass on `terminal.run` `env` | Follow what the chosen VT engine implements; test agents' rendering |
| U6 | Behaviour across `hc update` (core restart): does our connection see EOF, and do attaches resume with `resumed: true`? | **Closed (2026-11-08, M3):** EOF, then reconnect and attach with `resumed` work; programs keep running (`05` §6) |
| U7 | Schema drift between 0.1.18 and whatever is installed | `rpc.discover` at connect time in a test; compare against our DTOs |
| U8 | "Herdr" trademark policy for an SDK named Herdr.NET | Ask upstream / check their site before the first NuGet push |

## 8. Technical risks

| Risk | Impact | Mitigation |
|---|---|---|
| Terminal rendering fidelity (agents use alt screen, truecolor, synchronized output, kitty keyboard) | Product is unusable if wrong | M1 spike before any UI work; fallback to libghostty-vt (same engine core uses for first paints) |
| Protocol still 0.x / preview | Breakage | Feature negotiation; contract test against `rpc.discover`; pin a minimum core version |
| Throughput under floods (build logs) | UI freeze | Credit-based backpressure, render coalescing per frame, off-UI-thread parsing |
| Windows key input (win32-input-mode) | Broken keys in ConPTY programs | Explicit item in M1; core tells us via `CSI ?9001h` in the first paint |
| Single connection carries everything | One slow consumer stalls others | Core guarantees streams never block channel 0; our demux must not either (per-channel pipes) |
| Security: socket = shell access | Privilege leak | Never forward the raw API; validate the `hc` path; no TCP listener of our own |
| Apache-2.0 bundling obligations | Licence breach | Ship LICENSE + `hc --licenses` output if we ever bundle |
