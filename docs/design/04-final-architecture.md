# 04 — Final architecture (Deliverable 4)

> **Status: built.** The layers stand; the detail is as of M3: window "tabs" became workspaces
> with one layout each (ADR-0018) and terminal tabs in a pane (ADR-0020), the app is a library with
> a head per platform (ADR-0013), ended terminals can be started again, and the "sized by another
> viewer" hint was replaced by refitting when you type. Current map: the repo's `CLAUDE.md` and
> [built.md](../built.md). The pages cited below as `02`, `03` and `05` were retired on 2026-12-04
> (git history keeps them).

Status: **accepted for the MVP (2026-11-08)**, built on the baseline (`02`), proven by M0 (protocol,
`02` §9) and M1 (terminal control, `03`). The hands-on M1 checklist passed on the chosen control
with the upstream PR's fixes (2026-11-15, `03`); IME and Codex are still to try. Decisions are
recorded as ADRs in `../adr/`.

## 1. Shape in one picture

```mermaid
flowchart LR
  subgraph Desktop[Fili.Peguwire · Avalonia 12 · CommunityToolkit.Mvvm]
    Shell[Shell<br/>window, sidebar, tabs] --> TL[Terminals<br/>list + rules]
    Shell --> WS[Workspaces<br/>doc 'peguwire' + labels]
    Shell --> TP[TerminalPane<br/>TerminalSession + ITerminalView]
    TP --> DV[DevolutionsTerminalView<br/>patched TermControl]
    TL --> Mirror
    TP --> Stream
  end
  subgraph SDK[HerdrNet · MIT · net10.0]
    Conn[HerdrConnection<br/>handshake, calls, reader loop] --> Mux[Channels<br/>pipes, credit, close]
    Mirror[TerminalMirror<br/>snapshot + events] --> Conn
    Stream[TerminalStream] --> Mux
    Sup[ConnectionSupervisor<br/>reconnect, transport fallback] --> Conn
    Conn --> T[Transports<br/>pipe/socket · hc connect]
  end
  T --> Core[(herdr-core hc<br/>owns every program)]
```

Three rules hold the shape together:

1. **The core owns the programs; the app only views them.** Nothing in the app kills, stops or
   restarts anything except an explicit, confirmed user action (ADR-0009).
2. **Input is routed by where it comes from, never by inspecting bytes**: keys → DATA, the view's
   engine replies → AUTOMATIC_INPUT, focus → FOCUS frame, size → RESIZE (ADR-0005).
3. **State the app shows comes from the core**: terminal facts from the mirror, status only from
   OSC 7501 reports, layout from the core document (ADR-0006, ADR-0007).

## 2. SDK (`HerdrNet`)

Layering, inner to outer, each depending only on the one below:

| Layer | Types | Status |
|---|---|---|
| Transport | `IHerdrTransport`: `EndpointTransport` (named pipe / Unix socket), `HcConnectTransport` (stdio, also over SSH), `StreamTransport` (tests); `HerdrEndpoint.Resolve`, `HcLocator` | built; Windows pipe verified on hc 0.1.18 |
| Framing | `FrameCodec`, `ChannelEndpoint` (per-channel pipe, credit returned on `AdvanceTo`, CLOSE handshake) | built |
| Connection | `HerdrConnection`: plain → framed handshake, id-correlated calls, reader loop that registers a channel the moment its reply is parsed | built |
| Typed API | `Terminals`, `Events`, `Documents`, `Server`, `Templates`, `Machines` clients; `TerminalStream` (with `resize_notifications` ordered against output); `EventSubscription` with typed payloads | built (20 of 32 methods) |
| Live state | `TerminalMirror`: subscribe, apply events by `seq`, resync on `missed`, expose a read-only dictionary plus a change feed | built; matches `terminal.get` live |
| Lifetime | `ConnectionSupervisor`: connect, watch `Completion`, reconnect with backoff (0.5, 1, 2, 5 s), fall back from the direct endpoint to `hc connect` on `HerdrCoreUnavailableException` (costs ~8 ms, M0), re-create the mirror; `AddHerdr()` for DI | built; live on both transports |

What the SDK will not do: stop or restart a core, derive agent state from screen text, encode
keys, or log terminal bytes and call parameters.

## 3. Desktop (`Fili.Peguwire`)

One app project, feature folders (baseline D2):

| Folder | Responsibility |
|---|---|
| `Shell/` | `MainWindow`, `MainViewModel`, connection indicator, commands, keybindings |
| `Connection/` | wraps `ConnectionSupervisor` for the UI: states *Connecting, Connected, Reconnecting, NotInstalled, Incompatible, Stopped* (`05` §6) |
| `Terminals/` | `TerminalListViewModel` over the mirror (changes coalesced once per frame, D5); `TerminalDisplayRules` (status, unread turns via `herdr.seen`, pinned via `herdr.pinned`) |
| `TerminalPane/` | `TerminalSession` (binds one `TerminalStream` to one `ITerminalView`), `ITerminalView`, `DevolutionsTerminalView` |
| `Workspaces/` | document `peguwire` (versioned; retry on `conflict`), membership by label `peguwire.workspace=<id>` |
| `Settings/` | local: fonts, theme, window bounds, keybindings, hc path, in `%AppData%\Peguwire` |

### 3.1 The terminal seam

```csharp
interface ITerminalView
{
    Control Control { get; }
    // Measured before attaching, so the attach carries the real size (ADR-0008).
    (ushort Cols, ushort Rows) MeasureCells(Size available);
    void Feed(ReadOnlySequence<byte> output);           // any thread; the view queues and parses on its own schedule
    void Reset();                                        // before a reattach's first paint

    event Action<ReadOnlyMemory<byte>>? Typed;           // keys, paste, mouse   -> DATA
    event Action<ReadOnlyMemory<byte>>? Replied;         // engine's own replies -> AUTOMATIC_INPUT
    event Action<bool>? FocusChanged;                    //                      -> FOCUS
    event Action<ushort, ushort>? Resized;               //                      -> RESIZE
}
```

`TerminalSession` owns the loop for one pane: attach with the measured size and `history`, read
`Output` and feed the view, call `AdvanceTo` after `Feed` returns so credit follows what the view
accepted (a view with an unbounded queue defeats flow control: the adapter must bound it), send one queue of
`Typed`/`Replied` in arrival order (the core serializes both), and on `Completion` show *exited*,
*killed* or *lost* without closing the pane. Detach = dispose the stream.

`DevolutionsTerminalView` adapts the patched `TermControl` (ADR-0004): its connection's `Write` →
`Typed`, `WriteResponse` → `Replied`, `ReportFocus` → `FocusChanged` (returns true, so no `CSI I`
is ever typed), `Resize` → `Resized`.

### 3.2 Attach policy

- Only **visible** panes are attached (D9). Hiding a tab detaches; showing it reattaches with
  `history` and the pane's measured size.
- **Attach at the real size.** Never attach at a default and resize afterwards: on Windows,
  PSReadLine redraws from a stale cursor after size churn (M1 follow-up). The core resizes an
  unviewed terminal to 200×120; the first attach sets it back.
- A second viewer elsewhere (another Peguwire, `hc attach`, herdr-app) is normal: the last
  active viewer sets the size; the pane shows a "sized by another viewer" hint on unsolicited
  RESIZE (`resize_notifications`, in the SDK since 2026-11-08: `Resized` is raised in order with
  the output, which closes `02` S16).

### 3.3 Threads

Reader loop (SDK, background) → per-channel pipes. `TerminalSession` reads on a background task
and calls `Feed`; the Devolutions control parses on the calling thread (its engine ~295 MiB/s, M1)
and renders on the UI thread. Mirror changes are coalesced into one UI update per frame. Nothing
blocks the UI thread on the network: all SDK calls are awaited from view models.

**Measured (2026-11-08, `03` "Flood and reattach"):** the control has no output queue:
`OnOutput` parses synchronously under its output lock, so `AdvanceTo` after `Feed` returns credit
only for parsed bytes and a flood backs up into the core's credit (59 MiB flood: working set flat
at 223–242 MiB). Reattach to a drawn first paint: p50 2.8–6.8 ms, max 15 ms. **But the UI thread saturates under
a sustained flood** (dispatcher lag grew to ~2 s at 1.4–3.4 MiB/s, back to 0 when it ended): the
control's redraw drain re-runs at Render priority for as long as output keeps arriving. Mitigation
in `DevolutionsTerminalView`: pace `Feed` to the frame (at most one feed batch per rendered frame,
holding `AdvanceTo` meanwhile), which moves the backlog into the core's credit; and report the drain
loop upstream.

## 4. Lifecycles

Connection (supervisor): *Locating → Connecting → Handshake → Connected*; on loss *Reconnecting*
with backoff and transport fallback; *Incompatible* when `generation ≠ 1` or a required method is
missing; *NotInstalled* when no `hc` is found. Streams end with `connection_lost`; the panes
reattach after the reconnect (with `resumed: true`, which keeps the size until the viewer is active).

Pane: *Measuring → Attaching → Live → (Detached | Ended: exited/killed/lost)*. *Ended* keeps the
last screen. A kept terminal that lost its program waits for the shell the core starts in its place
(*WaitingForShell*); core 0.1.18 has no method to restart an ended one, so the app offers none.

App start restores the layout from the `peguwire` document and attaches only visible panes; app
exit disposes streams (CLOSE), never more. Proven so far by the probe (terminal survives a client
restart, M0) and by the M1 window (close → exit 0, terminal live).

## 5. Packaging and dependencies

- **External core** (ADR-0003): detect `hc` (configured path, PATH, the installer's folder), show
  install guidance when missing; never bundle while core self-updates.
- **Devolutions.Terminal.Control** from a patched build until the input-source hooks are merged
  upstream (ADR-0004); the app references the package, the patch ships as a pinned private build.
- Licences: the app is all rights reserved; HerdrNet MIT; Devolutions MIT; herdr-core Apache-2.0
  (not shipped). No copyleft code.

## 6. Risks carried into the MVP

| Risk | Mitigation |
|---|---|
| Upstream rejects or reshapes the input-source patch | the patch is small (+29/−3) and isolated; carry it, or move to the libghostty-vt view (ADR-0004 fallback) |
| Emoji width drift between Devolutions and the core (grapheme clustering, M1) | rare, cosmetic; the core's repaints position explicitly; revisit if agents use ZWJ/skin-tone emoji in their UI |
| Single maintainer of the control | same fallback |
| Keyboard fixes live only in the patched build (dead keys, Alt+letter; checklist 2026-11-15, `03`) | in Devolutions/devolutions-terminal#73 with the input-source patch; the pinned private build carries them until merged |
| IME and Codex not tried by hand | both need installing on the test machine; the IME path is the control's own |
| PSReadLine redraw after size churn | attach-at-real-size rule; nothing more the viewer can do |
| UI thread saturated by the control's redraw drain under a flood (measured, §3.3) | fixed upstream in #73 (issue #72); frame-paced feeding in the adapter meanwhile; Ctrl+C got through a flood by hand (2026-11-15) |
