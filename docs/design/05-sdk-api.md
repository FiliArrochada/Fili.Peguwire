# 05 — SDK API (Deliverable 5)

`HerdrNet` 0.1.18 (= herdr-core API 0.1.18, protocol generation 1), `net10.0`, MIT. This document
describes the API **as built**: 113 tests, and the probe passing on hc 0.1.18 over both transports,
including the MVP additions (built 2026-11-08). Source of truth for the protocol: the vendored OpenRPC document in the
SDK's `api/` folder and herdr-core's `schema/README.md`.

## 1. Connecting

```csharp
// Resolves the endpoint the way hc does: HC_SOCKET, then `socket` in config.toml, then
// \\.\pipe\herdr-core-<user>-<session>.sock (Windows) or $XDG_RUNTIME_DIR/herdr-core/<session>.sock.
await using var core = await HerdrConnection.ConnectAsync(session: null);   // HC_SESSION, else "default"

// Or any transport: hc connect over stdio (also `ssh host hc connect`), or a test stream.
var hc = HcLocator.Find() ?? throw new InvalidOperationException("hc is not installed");
await using var viaCli = await HerdrConnection.ConnectAsync(new HcConnectTransport(hc, session: "work"));
```

| Member | Meaning |
|---|---|
| `Hello` | `HelloResult`: `Generation`, `Version`, `Core { Id, Name }`, `Framed`, `Methods`, `Features` |
| `Supports(feature)` | e.g. `"automatic_input"`, `"resize_notifications"` |
| `Completion` | completes when the connection ends; faulted on loss |
| `IsConnected` | false once ended |
| `Terminals`, `Events`, `Documents`, `Server`, `Templates`, `Machines` | typed clients (below) |
| `RawCallAsync(method, params)` | any method not modelled yet, as `JsonElement` |
| `DisposeAsync()` | closes streams with CLOSE, then the transport; never stops the core |

`HerdrConnectionOptions`: `ProtocolGeneration` (1), `HandshakeTimeout` (10 s), `RequiredMethods`
(the handshake fails with `HerdrIncompatibleException` when any is missing from `hello.methods`).

## 2. Terminals

```csharp
var list = await core.Terminals.ListAsync(all: false, labels: new Dictionary<string, string> { ["peguwire.workspace"] = "w1" });
var t    = await core.Terminals.GetAsync("t7");                      // t7, a name, or machine/t7
var run  = await core.Terminals.RunAsync(new TerminalRunOptions
{
    Argv = ["claude"], Name = "api-agent", Cwd = repo,
    Labels = new Dictionary<string, string> { ["peguwire.workspace"] = "w1" },
    Size = new InitialSize { Cols = 132, Rows = 40 },
    Env = new Dictionary<string, string> { ["COLORTERM"] = "truecolor" },
});
await core.Terminals.LabelAsync("t7", new Dictionary<string, string> { ["herdr.pinned"] = "1" });
var text = await core.Terminals.ReadAsync("t7", lines: 200);        // screen + history as text
await core.Terminals.KillAsync("t7");                                // only on an explicit user request
await core.Terminals.RemoveAsync("t7");                              // a finished record; explicit request only
await core.Terminals.KeepAsync("t7", keep: true);                    // a lost program comes back as a shell
var sent = await core.Terminals.SendAsync("t7", "run the tests", new TerminalSendOptions { Wait = true });
await core.Terminals.KeysAsync("t7", ["esc"]);                        // named keys, encoded by the core
var stop = await core.Terminals.InterruptAsync("t7");                // Esc or Ctrl+C, never escalates
var done = await core.Terminals.WaitAsync(new TerminalWaitOptions { Terminal = "t7" });
var roles = await core.Templates.ListAsync();                        // name, description, command
var machines = await core.Machines.ListAsync();                      // machine/tN addresses come from these
```

`Terminal` keeps open word sets as strings with constants alongside (`TerminalStates`,
`TerminalCloseReasons`, `HerdrEventTypes`, `HerdrErrorKinds`): the core adds words without a new
generation. `Terminal.Status` is whatever the program reported through OSC 7501; nothing is
inferred.

### Attach

```csharp
await using var stream = await core.Terminals.AttachAsync("t7",
    new TerminalAttachOptions { Cols = 132, Rows = 40, History = 500, ResizeNotifications = true });
stream.Resized += (cols, rows) => view.Resize(cols, rows);   // raised inside Output's read, before the bytes after it

stream.Attach.AutomaticInput;        // the path accepts AUTOMATIC_INPUT frames
var r = await stream.Output.ReadAsync();          // first paint, then the program's raw output
view.Feed(r.Buffer);
stream.Output.AdvanceTo(r.Buffer.End);            // returns credit (batched, 16 KiB)

await stream.WriteInputAsync(keys);               // DATA: what the person typed
await stream.WriteAutomaticInputAsync(reply);     // AUTOMATIC_INPUT, or DATA when not negotiated
await stream.ResizeAsync(140, 42);
await stream.FocusAsync(true);
await stream.SetDisplayAsync(display);            // colours and cell size for display queries

var closed = await stream.Completion;             // Reason: detached, exited, killed, connection_lost, ...
closed.TerminalMayStillRun;                       // true for detached / connection_closed / connection_lost
```

Rules the API encodes:

- The first paint carries `CSI ?9001h` or `l`; a viewer that honours it encodes keys in
  win32-input-mode itself (the SDK never encodes keys).
- Every send on a closed stream returns a **faulted task, never a synchronous throw** (UI events
  race detaches).
- `DisposeAsync` detaches: CLOSE, wait briefly for the core's empty CLOSE. The program keeps running.
- Credit follows `AdvanceTo`: a consumer that stops reading stops the core from sending, without
  affecting other streams or calls.

## 3. Events

```csharp
await using var sub = await core.Events.SubscribeAsync(labels: new Dictionary<string, string> { ["peguwire.workspace"] = "w1" });
Apply(sub.Seq, sub.Terminals);                                   // snapshot
await foreach (var n in sub.ReadAllAsync(ct))
    switch (n)
    {
        case HerdrEvent { Type: HerdrEventTypes.Status } e: ...; break;   // e.Terminal, e.Data (JsonElement)
        case HerdrMissed m: Apply(m.Seq, m.Terminals); break;             // fresh snapshot after a gap
        case HerdrHeartbeat: break;                                       // every 15 s
        case HerdrUnknownNotification u: break;                           // future methods, kept not dropped
    }
```

Event types: `created, lost, restarted, keep, finished, removed, status, turn, title, labels, size,
foreground, doc`. `Data` stays a `JsonElement`; typed readers: `AsTerminal()` (created, restarted),
`AsEnded()` (lost, finished), `AsKeep()`, `AsStatus()`, `AsTurn()`, `AsTitle()`, `AsLabels()`,
`AsSize()`, `AsForeground()`, `AsDoc()`. They follow herdr-core's `schema/README.md`, which the
OpenRPC document does not cover, so no contract test checks them.

### Mirror

```csharp
var mirror = new TerminalMirror(core, labels: null);       // null: all terminals, plus doc changes
mirror.Changed += c => ui.Post(() => Apply(c));             // on the mirror's task, in order
await mirror.StartAsync();                                  // first change: Reset (the snapshot)
IReadOnlyDictionary<string, Terminal> now = mirror.Terminals;   // immutable snapshot, any thread
```

`MirrorChange { Kind: Reset | Added | Updated | Removed | DocumentChanged, Address, Terminal, Event }`.
It applies the documented table (lost keeps the record live and clears `pid` and `foreground`;
finished sets `state`; a labels event under a filter can add or remove), drops events whose `seq` is
not above the last, and turns `missed` into a `Reset` (re-read documents then). A handler that
throws is logged and does not stop it. It ends with its connection: the supervisor starts a new one
per connection.

## 4. Documents and server

```csharp
var doc = await core.Documents.GetAsync("peguwire");                  // Version 0 + null when never written
try { await core.Documents.SetAsync("peguwire", json, doc.Version); }
catch (HerdrRpcException e) when (e.Kind == HerdrErrorKinds.Conflict) { /* read again, merge, retry */ }

var status = await core.Server.StatusAsync();                          // no stop, no restart: by design
```

## 5. Errors

| Exception | When |
|---|---|
| `HerdrRpcException` | the core answered with an error: `Method`, `Code`, `RpcMessage`, `Kind` (`not_found`, `conflict`, `unavailable`, …), `Hint` |
| `HerdrCoreUnavailableException` | nothing listening at `Endpoint` (with the endpoint, so the UI can say where it looked) |
| `HerdrConnectionException` | the transport failed or the connection ended mid-call |
| `HerdrIncompatibleException` | wrong generation, not framed, or a required method missing |
| `HerdrProtocolException` | malformed frames or JSON from the core |

## 6. Lifetime: supervisor and DI

```csharp
builder.Services.AddHerdr(o =>
{
    o.Session = null;                                           // HC_SESSION, else "default"
    o.HcPath = null;                                            // PATH, then the installer's folder
    o.Transport = HerdrTransportPreference.DirectThenHcConnect; // or Direct, HcConnect
    o.Connection = new HerdrConnectionOptions { RequiredMethods = ["terminal.attach", "events.subscribe"] };
    o.MirrorTerminals = true;                                   // a fresh TerminalMirror per connection
    o.MirrorLabels = null;
});
var supervisor = services.GetRequiredService<ConnectionSupervisor>();   // started by the host
supervisor.StateChanged += s => ...;   // State, Error, Attempt, NextAttemptIn
var core = await supervisor.WaitForConnectionAsync(ct);                // supervisor.Mirror is ready too
supervisor.RetryNow();                                                 // skip the wait; leave Incompatible
```

| State | When | Next |
|---|---|---|
| `Connecting` | first attempts, before any success | `Connected`, or waits 0.5/1/2/5 s |
| `Connected` | handshake done and the mirror has its snapshot | `Reconnecting` on loss (or when the mirror's subscription ends) |
| `Reconnecting` | after a loss; streams ended with `connection_lost` | `Connected`: reattach with `Resumed = true` |
| `NotInstalled` | nothing listens and no `hc` found (`HcNotFoundException`) | retries every 5 s, or `RetryNow` |
| `Incompatible` | generation ≠ 1, not framed, required method missing | waits for `RetryNow` only |
| `CoreStopped` | after a loss, nothing listens: the core was stopped | keeps trying the endpoint, never starts a core; `RetryNow(startCore: true)` may (the person asked) |
| `Stopped` | not started, or disposed | — |

Fallback: the direct endpoint first; on `HerdrCoreUnavailableException` (and only then) `hc connect`,
which starts the session's core, so only before the first connection or on `RetryNow(startCore:
true)` (ADR-0009 amendment). Across `hc server restart` (U6, measured): the connection ends with
EOF, the supervisor reconnects after its first backoff, and attaching again with `resumed` works;
programs keep running. A kept terminal's stream closes on a stop with the stop's reason; attach
answers `unavailable` until its new shell runs. Disposing the supervisor (or stopping the host) disposes the
mirror and the connection: CLOSE on every stream, nothing else. Live on hc 0.1.18: connected with
its mirror in 5 ms direct, 27 ms through `hc connect`.

Measured with the probe (hc 0.1.18, Windows, both transports): reattach to first paint p50 0.4 ms
over 20 runs; an observer with `resize_notifications` received 200×120 → 90×28 → 96×30 as another
viewer attached and resized; the mirror matched `terminal.get` after the run; `terminal.send`
reached the shell.

Deliberately not offered: `server.stop`, `server.restart` (ADR-0009). Reachable through
`RawCallAsync` but not modelled until needed: `terminal.put`, `machine.exec`, `file.*`,
`machine.add/connect/rename/rm`, `rpc.discover`.

## 7. Versioning

Package version = herdr-core API version; a fourth component is a client-only revision against
the same API. A new API release adds its OpenRPC document beside the old one (never overwrites),
bumps the contract test's schema file, and the version. The client keeps working against newer
cores of the same generation: unknown fields are skipped, unknown words stay strings, unknown
notifications are kept.
