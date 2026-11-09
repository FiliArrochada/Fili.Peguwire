# 09 — Implementation blueprint (Deliverable 9)

Status: **draft (2026-11-08)**. How to build the MVP (`07`) on the final architecture (`04`): repo
layout, types per folder, wiring, the code paths that are easy to get wrong, and the order of work.

## 1. Repos

| Repo | Contains | Licence |
|---|---|---|
| `Herdr.NET` | package `HerdrNet` (net10.0), tests, probe sample, vendored OpenRPC | MIT |
| `Fili.Peguwire` | the app, its tests, design docs, ADRs, spikes (deleted before the first release) | all rights reserved |

The app consumes `HerdrNet` as a package (a local feed or a `ProjectReference` while both move
together, switched by an MSBuild property; never a copied source folder). The patched
Devolutions control is consumed as a pinned private package build until upstream merges the patch.

### 1.1 `Fili.Peguwire` layout

```
Directory.Build.props          shared block, then net10.0, nullable, version, Company FiliArrochada
Directory.Packages.props       CPM: Avalonia 12, CommunityToolkit.Mvvm, M.E.Hosting, HerdrNet,
                               Devolutions.Terminal.Control, Fili.Theme.MudAvalonia, Velopack, xunit.v3
Fili.Peguwire.sln
src/Fili.Peguwire/             the app (WinExe), feature folders below
tst/Fili.Peguwire.UnitTests/   view models, TerminalSession, display rules, workspace document
tst/Fili.Peguwire.UiTests/     Avalonia.Headless smoke tests
docs/  spikes/
LICENSE  README.md  CLAUDE.md  .gitignore (generated)  .gitattributes
```

Identities: `ApplicationId` `com.filiarrochada.peguwire`, Velopack `packId` and `%AppData%`
folder `Peguwire`, display name **Peguwire**.

## 2. App structure (`src/Fili.Peguwire`)

| Folder | Types | Notes |
|---|---|---|
| `App/` | `Program` (host builder), `App.axaml`, `AppServices` | one `IHost`; Avalonia started from it |
| `Shell/` | `MainWindow`, `MainViewModel`, `ConnectionBannerViewModel`, `CommandPalette`, `KeyBindings` | app chords handled before the terminal sees the key |
| `Connection/` | `ConnectionViewModel` over `ConnectionSupervisor`; `HcInstallGuidance` | UI states from `04` §4 |
| `Terminals/` | `TerminalListViewModel`, `TerminalItemViewModel`, `TerminalDisplayRules`, `SeenTracker` | mirror changes coalesced once per frame |
| `TerminalPane/` | `ITerminalView`, `TerminalSession`, `TerminalPaneViewModel`, `DevolutionsTerminalView`, `DevolutionsConnectionAdapter` | the seam and its only implementation |
| `Workspaces/` | `WorkspaceDocument` (record, versioned JSON), `WorkspaceStore` (get/set with conflict retry), `WorkspaceTreeViewModel`, `LayoutPreset` | membership label `peguwire.workspace` |
| `NewTerminal/` | `NewTerminalViewModel`, dialog | templates from `templates.list` |
| `Settings/` | `AppSettings`, `SettingsStore` (JSON in `%AppData%\Peguwire`) | never in the core |
| `Common/` | `UiDispatcher` abstraction (testable), `FrameCoalescer` | — |

### 2.1 Wiring

```csharp
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHerdr(o =>
{
    o.Session = settings.Session;          // null → HC_SESSION, else "default"
    o.HcPath  = settings.HcPath;           // null → HcLocator
    o.Transport = HerdrTransportPreference.DirectThenHcConnect;
    o.Connection = new HerdrConnectionOptions { RequiredMethods = ["terminal.attach", "events.subscribe", "doc.get", "doc.set"] };
});
builder.Services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
builder.Services.AddSingleton<TerminalListViewModel>();
builder.Services.AddSingleton<WorkspaceStore>();
builder.Services.AddTransient<TerminalSession>();
builder.Services.AddSingleton<ITerminalViewFactory, DevolutionsTerminalViewFactory>();
// MainViewModel, ConnectionViewModel, … as singletons; panes created per layout cell.
```

`ConnectionSupervisor` is started by the host (`IHostedService` from `AddHerdr`) and stopped on
exit: stopping disposes the current connection (CLOSE on every stream), nothing else.

## 3. The code paths that matter

### 3.1 `TerminalSession` (one pane)

```csharp
public sealed class TerminalSession(ConnectionSupervisor supervisor, ILogger<TerminalSession> log) : IAsyncDisposable
{
    public async Task RunAsync(string terminal, ITerminalView view, CancellationToken ct)
    {
        var (cols, rows) = view.MeasureCells(view.Control.Bounds.Size);   // ADR-0008: real size first
        var core = supervisor.Current ?? throw new InvalidOperationException("not connected");
        await using var stream = await core.Terminals.AttachAsync(terminal,
            new TerminalAttachOptions { Cols = cols, Rows = rows, History = 500,
                                        Resumed = _reattachAfterLoss, ResizeNotifications = true }, ct);
        view.Reset();
        using var input = new InputQueue(stream);                         // one ordered queue: Typed + Replied
        view.Typed        += input.Typed;
        view.Replied      += input.Replied;
        view.FocusChanged += input.Focus;
        view.Resized      += input.Resize;
        try
        {
            while (true)
            {
                var r = await stream.Output.ReadAsync(ct);
                view.Feed(r.Buffer);                                      // bounded: blocks when the view's queue is full
                stream.Output.AdvanceTo(r.Buffer.End);                    // credit follows what the view accepted
                if (r.IsCompleted) break;
            }
        }
        finally { /* unhook view events first, then dispose the stream (detach) */ }
        Ended?.Invoke(await stream.Completion);                           // exited / killed / lost / connection_lost
    }
}
```

Rules: unhook view events **before** disposing the stream (closed-stream sends fault, but don't
rely on it); never `Resize` before the first paint; on `connection_lost` wait for the supervisor's
next `Connected` and run again with `Resumed = true`.

### 3.2 `DevolutionsTerminalView`

- Adapter implements the patched `ITerminalConnection`: `Write` → `Typed`, `WriteResponse` →
  `Replied`, `ReportFocus` → `FocusChanged` and returns `true`, `Resize` → `Resized`.
- **Frame-paced feed** (M2b finding, `03`): the control parses synchronously in `OnOutput`, so
  memory is already bounded by credit, but a sustained flood keeps its Render-priority redraw drain
  looping and starves the dispatcher. `Feed` therefore hands the control at most one batch (e.g.
  64 KiB) per rendered frame: emit, then await the next frame (`TopLevel.RequestAnimationFrame` or
  a Render-priority post) before returning, so `AdvanceTo` and the core's credit wait with it.
  Throughput drops to ~3.8 MiB/s at 60 fps per pane, far above what ConPTY delivers (~2–4 MiB/s
  measured), and the backlog stays in the core, which repaints a viewer that falls 4 MiB behind.
- `MeasureCells` uses the control's font metrics; the pane attaches only after the first layout pass.

### 3.3 Mirror → list

`TerminalMirror.Changed` fires on the SDK's thread. `TerminalListViewModel` collects changed ids in
a set and, once per frame (`FrameCoalescer` on a 16 ms `DispatcherTimer`), applies them to its
`ObservableCollection`: insert, update in place, move for pin/sort, remove on `removed`. A `missed`
resync arrives as a `Reset` change: rebuild from `mirror.Terminals`.

### 3.4 Display rules (`TerminalDisplayRules`, pure, unit-tested)

```
state finished                         → Ended (dim, exit code)
status.state in {blocked, error}       → NeedsYou
status.state == working                → Working
turn > labels["herdr.seen"]            → Done (unread)
status present                         → Idle
otherwise                              → NoStatus
unread = turn > herdr.seen (independent of the chip)
```

### 3.5 Workspace document

`peguwire` holds `{ "v": 1, "workspaces": [{ "id", "name", "tabs": [{ "id", "name"?, "preset",
"panes": ["t7", null] }] }], "names": { "t7": "api" } }`. Presets are `single`, `columns` (two side
by side), `rows` (two stacked) and `grid` (2×2); an unknown preset shows as one pane and stays
stored. `panes` has one entry per pane in reading order, `null` for an empty one. Ids are random
(`w-…`, `t-…`); a workspace id is also the value of label `peguwire.workspace`.
`WorkspaceStore.UpdateAsync(Func<Doc, Doc>)` reads, applies, writes with the read version, and on
`conflict` re-reads and re-applies (3 retries). The mirror's `doc` event with a newer version, a
`missed` resync and every new connection re-read it. Unknown fields are kept at every level
(`[JsonExtensionData]`); a document whose `v` is newer than the build shows but is never written.

Built (M4) as `Workspaces/`: `WorkspaceDocument` (records, pure edits), `WorkspaceStore`,
`LayoutPlanner` (where a terminal opens: already visible → focus; shown in another tab → go there;
else its labelled workspace, the current one or a new one, filling an empty pane before replacing
the focused one) and `WorkspaceTreeViewModel`. Which workspace and tab a window shows is per device
(`settings.json`, per core id); the layout itself is in the core. `MainViewModel` keeps one
`PaneSlotViewModel` per pane of the visible tab only, so a tab switch detaches the old panes.

## 4. Tests

| Level | What | Tool |
|---|---|---|
| SDK unit | mirror (event table, seq, missed), supervisor (backoff, fallback, re-creation), new methods | `FakeCore`, xUnit v3 |
| SDK live | probe: VS1 path, mirror, reconnect after the core is stopped *by the person running it* | `HerdrNet.Probe`, scratch `HC_SESSION` |
| App unit | `TerminalSession` (frame kinds, credit after feed, unhook before dispose, resumed reattach), display rules, workspace merge/retry, list coalescing | fake `ITerminalView`, `FakeCore`-backed connection |
| App UI | window opens, list shows a terminal, pane attaches | Avalonia.Headless |
| Manual | M1 checklist, VS1 acceptance, flood and latency numbers | checklist in `03` / `07` |

## 5. Order of work

1. ~~SDK: typed event payloads → `TerminalMirror` → new methods → `ConnectionSupervisor` →
   `AddHerdr` → `resize_notifications`.~~ Done 2026-11-08.
2. ~~Measure: Devolutions pump bound and reattach latency in the M1 window (M2b).~~ Done; adds the
   frame-paced feed (§3.2) to step 4.
3. App repo skeleton (root files copied, not hand-written), host, theme, empty window.
4. VS1: connection footer → list → pane with `TerminalSession` → close/reopen restore from settings.
5. VS1 acceptance live; then M4 onward per `08`.

## 6. Definition of done per feature

Tests at the levels above; no new warnings; logs carry no terminal bytes or parameters; no
`kill`/`rm`/`stop`/`restart` reachable except through the confirmed UI path; docs (`04`–`09`, ADRs)
updated when a decision changes.
