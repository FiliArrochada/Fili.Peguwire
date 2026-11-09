# 02 — Baseline architecture and first improvement pass

Deliverable 2 (initial architecture) plus the first Progressive Improvement Analysis (PIA) pass for
each product. Built only on what [01-research.md](01-research.md) confirms; tags as there
(**[C]** confirmed, **[V]** to verify, **[SDK]** ours, **[EXT]** needs core changes).

Two products:

- **Herdr.NET** — MIT SDK, UI-free, NuGet. Its own repo.
- **Peguwire** — the Avalonia desktop app, all rights reserved, consumes Herdr.NET as a package.

## 1. Baseline (Stage 1)

**Requirements that shape everything**

1. One duplex byte stream per connection: newline JSON-RPC, then binary frames after `hello`. Not
   HTTP. [C]
2. Concurrent calls on channel 0, plus N terminal streams and an event stream multiplexed on the
   same connection, each with credit-based flow control. [C]
3. Core owns persistence; a client is a disposable viewer. Restart = reconnect + snapshot +
   reattach. [C]
4. Agent = terminal + optional OSC 7501 status. No separate entity. [C]
5. Workspaces/layouts do not exist in core; documents (`doc.get`/`doc.set`) are the shared place
   to keep them. [C]

**Simplest feasible solution:** one SDK assembly that owns connection → framing → JSON-RPC →
typed calls → streams/events; one Avalonia app that shows a terminal list (from the event mirror)
and one attached terminal at a time.

## 2. Initial design (Stage 2)

### 2.1 SDK, as first hypothesised

```mermaid
flowchart TB
  subgraph Herdr.Client
    HC[HerdrClient]-->TS[ITerminalService]
    HC-->AS[IAgentService]
  end
  subgraph Herdr.Protocol
    RPC[JsonRpc dispatcher]-->DTO[DTOs]
  end
  subgraph Herdr.Transport
    T[ITransport: pipe / socket / process]
  end
  Herdr.Client-->Herdr.Protocol-->Herdr.Transport
```

Three assemblies (Client / Protocol / Transport) as in the brief, `IHerdrClient` with
`Terminals` and `Agents` services.

### 2.2 Desktop, as first hypothesised

```mermaid
flowchart TB
  V[Views] --> VM[ViewModels]
  VM --> S[App services: ConnectionService, SessionService, AgentService]
  S --> SDK[Herdr.NET]
  VM --> TC[Terminal control]
  TC --> SDK
```

Layered MVVM with Clean-Architecture-style app services wrapping the SDK.

## 3. Critical evaluation (Stage 3) and improvements (Stage 4–5)

### 3.1 SDK — iteration 1

| # | Finding | Improvement | Benefit | Trade-off | Decision |
|---|---|---|---|---|---|
| S1 | Protocol and Transport assemblies have no consumer except Client; three packages to version for one protocol | **One package `HerdrNet`**, internal namespaces `Transport`, `Framing`, `Rpc`, `Model` | One version, one install, internals stay `internal` | Can't take the framing layer alone (nobody needs to) | Accept |
| S2 | `IAgentService` duplicates terminals: core has no agent entity | Status is a property of `Terminal`; drop `Agents` | No invented model, no drift from core | "Agent" vocabulary moves to the app | Accept |
| S3 | `ITerminalService`-style services hide the fact that streams need a framed connection | Connection always goes framed right after `hello` (plain mode only for diagnostics) | One code path; attach and events always available | Can't talk to a hypothetical plain-only relay | Accept |
| S4 | Codegen from OpenRPC: 35 methods, ~35 schemas, API only grows additively | **Hand-written** DTOs (System.Text.Json source-gen) + a **contract test** that diffs our coverage against `released.openrpc.json` and the live `rpc.discover` | Idiomatic names/types (enums with an `Unknown` fallback, `DateTimeOffset` for `*_ms`), no generator to maintain | New fields need a manual PR; the test tells us | Accept (revisit if methods > ~80) |
| S5 | Refit-like DX wanted without HTTP | Typed methods on small grouped clients over one internal `CallAsync<TParams,TResult>`; public `RawCallAsync(JsonElement)` escape hatch for methods we don't model | Refit's ergonomics, no HTTP | Grouping is written by hand | Accept |
| S6 | Race: core sends the attach reply, then immediately stream frames; if the reader loop hands the reply to an awaiting task and keeps reading, frames for the new channel may arrive before the channel is registered | Reader loop **buffers frames for unknown channels** (bounded) and the channel is registered *by the reader* when it parses a result shaped like `AttachResult`/`SubscribeResult` for a pending attach/subscribe call | No lost first paint | Reader knows which pending ids open channels | Accept; unit test with a scripted fake core |
| S7 | One slow terminal consumer must not stall the reader loop | Per-channel `Pipe` with `pauseWriterThreshold`; reader writes stream DATA into the channel's pipe without awaiting the consumer beyond core's credit window (core never sends more than credited, so the pipe is bounded by our credit) | Backpressure is end-to-end: consumer `AdvanceTo` → CREDIT | Memory up to credit size (256 KiB default) per stream | Accept |

### 3.2 SDK — iteration 2 (after applying iteration 1)

| # | Finding | Improvement | Benefit | Trade-off | Decision |
|---|---|---|---|---|---|
| S8 | Every consumer must reimplement the event-application table (`created`, `lost`, `missed`, seq filtering…) — it is protocol knowledge | **`TerminalMirror`** in the SDK: subscribes, applies events per the documented table, handles `missed`/seq, re-snapshots after reconnect, exposes an immutable `IReadOnlyDictionary<string, Terminal>` plus a change stream | The app gets correct state for free; easily unit-tested from recorded event logs | One opinionated helper in a "low-level" SDK | Accept (optional; raw `SubscribeAsync` stays public) |
| S9 | Reconnection: `seq` restarts per core process, attach channels die with the connection | `HerdrConnection` exposes `State` (`Connecting, Connected, Reconnecting, Disconnected, Incompatible`) and a `Reconnected` notification carrying the new `core.id`/version; streams complete with `TerminalStreamClosed { Reason = ConnectionLost }`; **re-attaching is the caller's choice** (with `resumed: true`) | No hidden resubscription magic; the mirror re-snapshots itself | The app writes ~20 lines of reattach logic | Accept |
| S10 | Endpoint discovery reimplements core's path rules (XDG, `/run/user`, Windows pipe prefix) and can drift | Two transports behind one `IHerdrTransportFactory`: **direct** (pipe/Unix socket, path computed per docs, `HC_SOCKET` honoured) and **`hc connect`** (process stdio; zero discovery, works over SSH). Default: direct, falling back to `hc connect` when the endpoint isn't found [V: U1, U2] | Fast path plus a path that can't drift | Two transports to test | Accept, pending M0 measurements |
| S11 | Terminal identity and display facts are easy to forget and break agents' rendering | `AttachOptions`/`RunOptions` carry `Display` and identity env with defaults supplied by the caller's renderer | Correct query answers from the first byte | Renderer must report its colours/cell size | Accept |
| S12 | Feature negotiation (`automatic_input`, `resize_notifications`) is per path, confirmed twice | `TerminalStream.Capabilities` reflects the attach reply; `SendAutomaticInputAsync` falls back to DATA when unconfirmed | Can't lose input on old cores | — | Accept |

Remaining SDK weaknesses after two passes: everything in U1–U3, U6, U7 is unmeasured. That is a
validation gap, not a design gap; the M0 spike closes it.

### 3.3 Desktop — iteration 1

| # | Finding | Improvement | Benefit | Trade-off | Decision |
|---|---|---|---|---|---|
| D1 | `SessionService`/`AgentService` wrappers re-wrap SDK calls 1:1 | ViewModels depend on the SDK's `HerdrConnection` and `TerminalMirror` directly (behind the SDK's own interfaces for tests); app services only for things the SDK doesn't do (workspaces, settings, seen/pinned rules) | Less code, no duplicated logic | ViewModels see SDK types (they are plain records, not protocol details) | Accept |
| D2 | Clean Architecture's domain/application/infrastructure split has no domain to protect | **Feature folders** in one app project: `Connection/`, `Terminals/`, `Agents/`, `Workspaces/`, `Settings/`, `Shell/` (main window), plus `Controls/` and `Themes/` | Navigable, cohesive | Less ceremony for future multi-project splits | Accept |
| D3 | "Agent status" UI could drift into guessing | Display states only from: 7501 `status.state` (+ `kind`), `turn` vs `herdr.seen`, `state`/`reason`. No status → shown as "no status", never "idle" | Truthful dashboard; interop with other Herdr clients through the labels convention | Programs that don't report look plain | Accept |
| D4 | Terminal control choice blocks all UI work | **M1 spike first**, with an `ITerminalView` seam (feed bytes, raise input/resize/focus/automatic-input) so the control can be swapped | De-risks the product early | One adapter layer | Accept |
| D5 | Event-driven list updates from a background reader thread | Mirror changes are marshalled once per frame (`DispatcherTimer`/`Dispatcher.UIThread.Post` coalescing) into `ObservableCollection`s | No cross-thread exceptions; bounded UI work under event storms | ≤ 16 ms latency on list updates | Accept |

### 3.4 Desktop — iteration 2

| # | Finding | Improvement | Benefit | Trade-off | Decision |
|---|---|---|---|---|---|
| D6 | Where do workspaces live? Local file loses them on another device; core document is shared and survives app reinstalls | **Core document `peguwire`** (versioned, ≤ 1 MiB) for workspaces/layout; local settings (fonts, window bounds, keybindings) in `%AppData%\Peguwire` | Same layout from any machine reaching that core; restore-on-start comes from core | Conflict handling on `doc.set` (retry on `conflict`) | Accept |
| D7 | Workspace membership needs to survive terminals started elsewhere | Membership by **label** `peguwire.workspace=<id>` set on run; the document keeps only names, order and layout | Terminals stay grouped whoever starts them; label filter on subscribe | Labels are visible to other clients (harmless, prefixed) | Accept |
| D8 | Closing the app must never kill terminals | No call to `terminal.kill`/`server.stop` outside explicit, confirmed user actions; app shutdown sends CLOSE on streams only; integration test covers it | Mandatory scenario guaranteed by construction | — | Accept |
| D9 | Multiple attached terminals each hold 256 KiB credit and a parser | MVP attaches only **visible** terminals; hidden tabs detach (or observe) and reattach with `history` on show | Bounded memory and CPU with many agents | Reattach latency when switching (target < 150 ms locally, M2 measures) | Accept, measure |
| D10 | Hosting: `Microsoft.Extensions.Hosting` justified? | Yes, lightly: one `IHost` for DI, logging, options and the connection's `IHostedService`-style lifetime | Standard lifetime and logging | Small startup cost | Accept |

## 4. Refined baseline

### 4.1 SDK (`HerdrNet`, one package)

```mermaid
flowchart LR
  subgraph HerdrNet
    direction TB
    Conn[HerdrConnection<br/>state, hello, reconnect] --> Rpc[RpcDispatcher<br/>ids, pending calls, notifications]
    Rpc --> Mux[FrameMux<br/>reader/writer loops, channels, credit]
    Mux --> Tr[IHerdrTransport<br/>NamedPipe · UnixSocket · hc connect]
    Conn --> Clients[Terminals · Events · Documents · Templates · Server]
    Clients --> Rpc
    Clients --> Stream[TerminalStream<br/>PipeReader output, input, resize, focus, facts]
    Stream --> Mux
    Mirror[TerminalMirror] --> Clients
  end
```

Dependency direction: public API → Rpc → Mux → Transport. Nothing depends upward; only
`Microsoft.Extensions.*.Abstractions` (DI, Logging, Options) outside the BCL.

Public surface, first cut (proposed abstractions, **[SDK]**; method names map 1:1 to verified
methods **[C]**):

```csharp
public interface IHerdrConnection : IAsyncDisposable
{
    HerdrConnectionState State { get; }
    HelloResult? Hello { get; }                       // core id, version, methods, features
    event EventHandler<HerdrConnectionStateChanged>? StateChanged;
    Task ConnectAsync(CancellationToken ct = default);

    ITerminalsClient Terminals { get; }               // run, list, get, kill, rm, keep, label, read, send, keys, interrupt, attach
    IEventsClient Events { get; }                     // subscribe → snapshot + IAsyncEnumerable<HerdrEvent>
    IDocumentsClient Documents { get; }               // get/set with version
    ITemplatesClient Templates { get; }
    IServerClient Server { get; }                     // status (stop/restart exposed but never called by the app)
    Task<JsonElement> RawCallAsync(string method, JsonElement? @params, CancellationToken ct = default);
}

public interface ITerminalStream : IAsyncDisposable   // DisposeAsync = CLOSE, awaits core's CLOSE
{
    string Terminal { get; }
    PipeReader Output { get; }                        // AdvanceTo(consumed) returns CREDIT
    ValueTask WriteInputAsync(ReadOnlyMemory<byte> bytes, CancellationToken ct = default);
    ValueTask WriteAutomaticInputAsync(ReadOnlyMemory<byte> bytes, CancellationToken ct = default);
    ValueTask ResizeAsync(ushort cols, ushort rows, CancellationToken ct = default);
    ValueTask FocusAsync(bool focused, CancellationToken ct = default);
    ValueTask SetDisplayAsync(Display display, CancellationToken ct = default);
    Task<TerminalStreamClosed> Completion { get; }    // exited / killed / lost / connection_lost / detached
}
```

Errors: `HerdrRpcException { Kind, Hint, Code }` with `Kind` as a string-backed type plus
well-known constants (`NotFound`, `Unavailable`, `Conflict`, …) so unknown kinds don't break us;
`HerdrConnectionException` for transport loss; `HerdrIncompatibleException` when
`generation != 1` or a required method is missing from `hello.methods`.

### 4.2 Desktop (`Fili.Peguwire`)

```mermaid
flowchart TB
  subgraph App[Fili.Peguwire]
    Shell[Shell: MainWindow + MainViewModel] --> Side[Sidebar: Workspaces · Agents]
    Shell --> Tabs[TerminalTabs]
    Tabs --> TV[TerminalViewModel] --> Seam[ITerminalView seam] --> Ctrl[chosen VT control]
    Side --> AL[AgentListViewModel]
    AL --> Rules[AgentDisplayRules: 7501 + turn/seen]
    Side --> WS[WorkspaceService: doc 'peguwire' + labels]
    Shell --> ConnVM[ConnectionIndicator]
  end
  App --> SDK[HerdrNet: HerdrConnection, TerminalMirror]
  SDK --> Core[(hc core: holders own processes)]
```

### 4.3 Connection lifecycle

```mermaid
stateDiagram-v2
  [*] --> Locating: start
  Locating --> Connecting: hc found / endpoint known
  Locating --> NotInstalled: no hc
  Connecting --> Handshake: transport open
  Handshake --> Incompatible: generation ≠ 1 / missing method
  Handshake --> Connected: hello ok, framed
  Connected --> Reconnecting: EOF / IO error
  Reconnecting --> Handshake: backoff 0.5,1,2,5 s (cap 5 s)
  Connected --> Disconnected: app closes (CLOSE streams only)
  Disconnected --> [*]
```

### 4.4 Terminal stream lifecycle (the first vertical slice)

```mermaid
sequenceDiagram
  participant UI as Peguwire
  participant SDK as HerdrNet
  participant C as hc core
  UI->>SDK: ConnectAsync
  SDK->>C: hello {generation:1, framed:true}
  C-->>SDK: HelloResult (then framed)
  UI->>SDK: Mirror.StartAsync
  SDK->>C: events.subscribe {}
  C-->>SDK: {seq, terminals, channel}
  UI->>SDK: Terminals.AttachAsync("t7", cols, rows, history)
  SDK->>C: terminal.attach
  C-->>SDK: {channel: 5, ...}
  C-->>SDK: DATA ch5 (first paint, ?9001h/l)
  SDK-->>UI: Output (PipeReader) → VT control
  UI->>SDK: WriteInputAsync(keys)
  SDK->>C: DATA ch5
  UI->>SDK: AdvanceTo(consumed)
  SDK->>C: CREDIT ch5 n
  Note over UI,C: App closes
  UI->>SDK: DisposeAsync(stream)
  SDK->>C: CLOSE ch5
  C-->>SDK: CLOSE ch5 (empty)
  Note over C: program keeps running in its holder
  Note over UI,C: App reopens → connect, subscribe, attach t7 again
```

## 5. Packaging position (baseline)

- **MVP: external core (Option A).** Detect `hc` (configured path → PATH → known install
  locations), validate it by running `hc --version` with an argument list (never a shell string),
  and show install instructions when missing. Reason: `hc` self-updates, installs its own service,
  and serves the user's CLI and agents too; a second bundled copy would split state and versions.
- **Later: guided install**, running the official installer only on explicit consent. Bundling
  (Option B) is *permitted* by Apache-2.0 (ship LICENSE and `hc --licenses` output) but not
  recommended while core self-updates.

## 6. Validation of the baseline (Stage 6)

| Criterion | Status |
|---|---|
| Uses only verified protocol | Yes: every SDK call maps to a schema method; workspaces/agents views are documented app-side abstractions |
| First vertical slice expressible | Yes (4.4); every step is [C] |
| Mandatory restart scenario | Supported by protocol [C]; guaranteed by D8; to be proven by integration test in M3 |
| Testability | Mux, RPC and mirror are pure over a duplex `Stream`: fake core over `System.IO.Pipelines` in-memory pipes |
| Simplicity | One SDK package, one app project, no event bus, no HTTP |
| Not yet validated | Terminal control (U4), endpoint/transport behaviour (U1–U3), core restart behaviour (U6) — **not production-ready until M0–M3 pass** |

## 7. Decision log (so far)

| # | Decision | Why |
|---|---|---|
| DL-1 | No Refit, no HTTP, no StreamJsonRpc | Native transport is newline JSON-RPC then a custom multiplexed frame format; StreamJsonRpc would not own channel 0 framing or channel registration ordering (S6), and a ~300-line dispatcher is simpler than adapting it |
| DL-2 | One SDK package | S1 |
| DL-3 | No agent entity in the SDK | S2; core has none |
| DL-4 | Hand-written models + schema contract test | S4 |
| DL-5 | `TerminalMirror` in the SDK | S8 |
| DL-6 | Workspaces in core document `peguwire`, membership by label | D6, D7 |
| DL-7 | Interoperate via `herdr.seen` / `herdr.pinned` | Shared state with other Herdr clients at no cost |
| DL-8 | External core for the MVP | §5 |
| DL-9 | Terminal control chosen by spike, behind a seam | D4, U4 |

## 8. Next: spikes before more design

| Spike | Goal | Done when |
|---|---|---|
| **M0 — protocol probe** (console, no UI) | Install `hc` in a scratch `HC_SESSION` with scratch XDG dirs; connect direct and via `hc connect`; `hello` framed; `terminal.list`; `events.subscribe`; attach to a `bash`/`pwsh` terminal, echo input, resize, detach; measure throughput with a flood | U1–U3 answered with numbers; a recorded frame log becomes the first fake-core fixture |
| **M1 — terminal control bake-off** | Feed each candidate an attach stream (not its own PTY); run Claude Code and Codex in it | One control (or libghostty-vt + own renderer) chosen against a written checklist: alt screen, truecolor, mouse, bracketed paste, OSC 8/52, win32-input-mode, selection/clipboard, 60 fps under flood |

After M0/M1, the next documents are: final architecture and SDK API (Deliverables 4–5), UX
wireframes and PIA (6), MVP scope (7), roadmap (8), implementation blueprint (9), ADRs (10) and
the scorecard (13).

**Superseded where they overlap** by `04-final-architecture.md`, `05-sdk-api.md` and the ADRs in
`../adr/` (2026-11-08). This document stays as the record of the improvement passes.

## 9. M0 status (2026-11-08)

The protocol slice of the SDK exists in the `Herdr.NET` repo (package `HerdrNet`, uncommitted):
framing, plain→framed handshake, concurrent calls, attach streams with credit, event
subscriptions, endpoint resolution, socket/pipe and `hc connect` transports, and the
`HerdrNet.Probe` console. 77 unit tests pass against a scripted in-memory core, including the S6
race (reply and first paint in one write), S7 (a stalled stream doesn't block another or calls),
cancellation of an attach whose reply arrives late, and connection loss.

**Run against a real core (hc 0.1.18, Windows 11, scratch session `herdrnet-probe`)**: every
step of the first vertical slice passes on both transports.

| Step | Direct named pipe | `hc connect` |
|---|---|---|
| connect + hello (framed) | 43.5 ms | 51.9 ms |
| server.status / terminal.list / events.subscribe | 13 / 17 / 8 ms | 15 / 18 / 10 ms |
| terminal.run (machine shell, pwsh) | 181 ms (first, cold) | 72 ms |
| terminal.attach | 5.6 ms | 10.8 ms |
| first paint | 306 bytes, win32-input-mode on | 294 bytes, on |
| input â†’ echoed output | 69 ms | 45 ms |
| detach | 3 ms, terminal stays live | 2 ms, live |
| reattach, same connection | 0.6 ms, paint still shows earlier output | 0.6 ms, same |
| reconnect after disposing the connection | 1.6 ms; terminal survived; paint shows earlier output | 20.6 ms; same |
| flood, 200 000 lines (1.4 MiB) | 22.7 s, exited 0 | 23.4 s, exited 0 |
| events | created, foreground, sizeÃ—4 | same |

Closed and opened by it:

- **U1 closed**: the Windows pipe is `\\.\pipe\herdr-core-<user>-<session>.sock` as derived from
  source; `hc ls` with `HC_SESSION` starts the core for that session. Features offered:
  `framed, attach, events, status, shell, resize_notifications, automatic_input`; every modelled
  method exists.
- **U2 closed**: `hc connect` costs about 8 ms more to connect and ~20 ms per reconnect (a process
  start); per-call cost is the same. Direct pipe stays the default; `hc connect` is the fallback
  and the remote path.
- **U3 partly**: events flowed and credit was returned without stalls, but the event channel was
  never pushed near its credit limit.
- **Throughput not measured yet**: both transports gave the same ~0.06 MiB/s, so the bound is the
  producer (PowerShell writing 200 000 lines through ConPTY), not the client. M1 needs a fast
  producer (a native `cat` of a large file) to measure the stream itself.
- **New: size after detach.** With no viewer attached the terminal reports 200Ã—120, not the
  120Ã—40 the probe last sent; the core apparently picks its own size when nobody views. The
  desktop must always send its size on attach (it does: `cols`/`rows` are attach parameters) and
  must not treat `size` events after a detach as the user's choice.
- The shell the core starts is `pwsh.exe` with a prompt hook that keeps the working directory in
  sync, and identifies as `ghostty` (U5: TERM identity is ghostty's).

Changes against the baseline found while building it:

| # | Finding | Change |
|---|---|---|
| S13 | Registering a channel by "buffering unknown channels" (S6) is unnecessary: the reader loop parses replies in order, so it registers the channel itself before reading the next frame | Done that way; no buffer |
| S14 | The model `ReadResult` collides with `System.IO.Pipelines.ReadResult`, which every stream consumer imports | Renamed `TerminalReadResult` |
| S15 | Automatic fallback from the direct endpoint to `hc connect` (S10) hides which path is in use and doubles connect time on a stopped core | Not automatic yet: the caller picks the transport. M0: `hc connect` is only ~8 ms slower, so a fallback on `HerdrCoreUnavailableException` is cheap; add it with the reconnection state machine |
| S16 | `resize_notifications` needs RESIZE ordered against stream bytes, which a plain `PipeReader` cannot express | Not requested yet; size comes from `size` events, as the protocol allows |
