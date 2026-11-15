# 07 — MVP scope (Deliverable 7)

Status: **draft (2026-11-08)**. What the first usable Peguwire does, what it leaves out, and the
first vertical slice that proves the shape end to end.

## 1. MVP in one sentence

On Windows, against a local Herdr Core, Peguwire lists every terminal with its reported status and
unread state, shows any of them in tabs with up to four split panes, lets the person type into them
and start new ones, and after closing and reopening (or losing the connection) shows exactly the
same terminals in the same layout, with every program still running.

## 2. The first vertical slice (VS1)

**launch → connect → list → select → show terminal → send input → close → reopen and reattach.**
No workspaces, no splits, no dialogs: one window, a flat list, one pane.

| Step | Behaviour | Proven by |
|---|---|---|
| Launch | Host starts; window shows within 1 s with the connection state *Locating* | manual + startup timing log |
| Connect | `ConnectionSupervisor` finds the endpoint (direct pipe; `hc connect` fallback), handshake framed, generation 1, required methods present; footer shows core name and version | SDK tests (`FakeCore`); live smoke test |
| List | `TerminalMirror` snapshot + events; list shows address, name, argv[0], status chip, unread dot, finished dimmed | mirror unit tests from recorded event logs; view-model tests |
| Select | Click or Enter on a row: the pane measures its cells, attaches at that size with `history: 500` | `TerminalSession` tests with a fake `ITerminalView` |
| Show terminal | First paint fed to the Devolutions view; output follows with credit returned after `Feed` | live smoke test; PrintWindow capture compared with `terminal.read` (bottom-aligned) |
| Send input | Keys as DATA (win32-input-mode when `?9001h`), engine replies as AUTOMATIC_INPUT, focus as FOCUS, resize as RESIZE | patched control tests; session tests assert frame kinds |
| Close | Window close disposes streams (CLOSE, core's empty CLOSE), then the connection; process exits 0 | live: terminal still `live` in `hc ls` afterwards |
| Reopen and reattach | Restores the last selected terminal (local settings in VS1) and attaches at the measured size; first paint shows the earlier output | live: same terminal id, screen matches; reattach latency logged |

**Built 2026-11-08** (`src/Fili.Peguwire`), run live against hc 0.1.18 on Windows in a scratch
session: the list fills from the mirror and follows new terminals; selecting one attaches at the
measured size (111×39) in 15–18 ms and focuses it; typed keys reach the program as win32-input-mode
events and its output shows; closing exits 0 with the terminal still live; reopening restores the
same terminal and its screen. A 59 MiB flood with the frame-paced feed kept UI input lag at
32–69 ms (no growth) and memory flat. Tab switch, 20 alternating selections: pane opened to first
paint fed p50 31 ms, max 76 ms (new control, first layout, attach, paint; the attach to paint part
11–41 ms). Connection lost (the app's own `hc connect` process killed; the core untouched):
reconnected after the 0.5 s backoff and the pane reattached with `resumed` in 5.5 ms, first paint
13 ms later, terminal live throughout. That run found the connection banner resizing the terminal
(it took layout space; now it floats over the pane). Core restarted (`hc server restart`, the
`hc update` path): reconnected 0.5 s later, reattached in 1.1 ms, program untouched. Core stopped
(`hc server stop`) with a kept terminal shown: the pane says it waits for the new shell, the banner
says the core was stopped and offers *Start Herdr Core*; nothing starts it for 30 s; started by
hand or by the button, the app reconnects and the pane attaches to the fresh shell about 1 s
later. Two defects found and fixed on the way: the app restarted a stopped core through its
`hc connect` fallback (now ADR-0009's amendment), and a kept terminal's pane ended on the stop
instead of waiting for its new shell. **VS1 acceptance: met.**

### 2.1 Workspaces, tabs and splits (M4)

**Built 2026-11-08.** The layout lives in core document `peguwire` (`09` §3.5); the screen follows
the document, so every action is a document edit and another viewer's edit shows at once. Run live
against hc 0.1.18 in the scratch session:

- First start on an empty document: clicking a terminal created *Workspace 1* with one tab and
  attached it (doc write 3–5 ms, attach 1–17 ms).
- Preset *two side by side* then a second terminal: it filled the empty pane (attached at 55×33);
  typing went only to the focused pane (`hc read` of both).
- New tab with a third terminal: the first tab's two panes detached; switching back reattached
  both. *Two by two* kept both terminals and added two empty panes (RESIZE, no reattach).
- `hc label t17 peguwire.workspace=<id>` from the CLI moved the row from *Unassigned* into the
  workspace group without a refresh.
- Restart of the app: the same workspace, tab and preset came back and only that tab's panes
  attached (2×2: two attaches at 55×16, 14–16 ms). Closing a pane and closing a tab each detached
  (logged), and nothing else: every terminal stayed live, and the client logs hold no
  `terminal.kill`/`rm` or `server.stop`/`restart`.

Unit-tested (`WorkspaceTests`): unknown fields at every level survive a write; a conflicting write
re-reads and re-applies keeping the other writer's change; three retries then give up; a document
with a newer `v` shows but is never written; a value that is not a layout reads as empty; placement
rules; grouping.

Not driven live: the context menus (*Move to workspace*, *Rename…*, *Remove workspace*) open as
popup windows the capture helper does not reach; they call the same store and label paths. Not
built yet: renaming a tab or a terminal (`names`), app chords (`Ctrl+Tab`, pane focus by arrow),
drag between groups.

### 2.2 Daily use (M5, part)

**Built 2026-11-08:** mark read, pin, confirmed end and remove, the new-terminal dialog, the command
palette and the app chords of `06` §5. Run live in the scratch session:

- `Ctrl+Shift+P` opened the palette over the panes; "layout two" filtered to the three layouts;
  Down and Enter applied *two stacked*.
- `Ctrl+Shift+T` opened the new-terminal dialog; a shell named `m5-new` in *Workspace 1*, opened
  in the focused pane: the core started it with label `peguwire.workspace`, and it filled the empty
  pane and took focus. Found: with no folder, the core starts it in the folder of whatever
  connected (the app's `bin`); the dialog now starts at the home folder.
- *Pin* from the row's menu set `herdr.pinned=1` and moved the row to the top of its group.
- *End terminal…* opened a confirmation naming the program and folder, Cancel the default; Esc
  left the terminal live; *End it* ended it (`finished`, `killed`). *Remove from list…* (enabled
  only once ended) removed the record and emptied its pane through the document. The client log has
  `terminal.kill` and `terminal.rm` once each, both after a confirmed click.
- `Ctrl+Shift+Up` moved pane focus up; `Ctrl+Tab` cycled tabs and typing then reached the
  terminal (`hc read`).

Unit-tested only: mark read after 1 s of keyboard focus in the active window (`SeenTracker`), as
no program in the scratch session reports OSC 7501 turns.

**Rest of M5, built the same day** (settings, copy and paste, renaming, `keep`), run live:

- `Ctrl+Shift+V` pasted a one-line clipboard into pwsh as typed input. A two-line paste into a
  program that had not asked for bracketed paste opened *Paste 2 lines into t17?* with Cancel the
  default: Enter pasted nothing, *Paste* sent both lines. A drag selection then `Ctrl+Shift+C` put
  the text on the clipboard; neither chord reached the program.
- *Rename…* on a row stored the name in the document's `names`: sidebar row and pane title changed
  and the name came back after a restart; a blank name showed the core's name again. *Rename…* on a
  tab did the same for the tab.
- *Keep after loss* set `keep` (`hc get`), the row says "kept"; *Stop keeping* cleared it.
- Settings: font size 14 reattached both visible panes at their new size in cells (110×16 →
  90×13, detach then attach, programs untouched); clearing it went back to 110×16. A shortcut box
  recorded `Ctrl+Shift+K`, *Default* restored it, and only changed shortcuts are stored. Light theme
  applied at once (terminals keep their own dark scheme).
- Found and fixed: a right-click on a sidebar row selected it, and selecting opens, so the context
  menu also moved the terminal into a pane; right presses no longer select in the tree or the tab
  strip.

*Restart as shell* is dropped: core 0.1.18 has no method for it. A kept terminal whose program is
lost gets its new shell from the core itself (the pane already waits for it, `07` §2); an exit with
a code or an end closes it for good.

### 2.3 Packaging (M6, part)

**Built 2026-11-08:** `build/pack.ps1` (self-contained win-x64 publish, Velopack `vpk` pinned in
`dotnet-tools.json`, packId `Peguwire`), app self-update (ADR-0010), install guidance when no `hc`
is found, `THIRD-PARTY-NOTICES.md` generated from what the build ships (`build/notices.ps1`) and
shown in *About*. Run in the scratchpad from the portable package (nothing installed on the
machine):

- No core and no `hc` (`--hc` pointing at nothing): the banner says Peguwire needs Herdr Core and
  offers *Install instructions* (herdr-core's page), *Choose hc…* and *Retry*. A chosen file is
  checked (it must exist and be `hc` or `herdr-core`), kept in the settings and tried at once.
- *About* shows the version, the licence and the notices; *Check for updates* in a build with no
  feed says so.
- Updates against a local feed: 0.1.0 found and downloaded 0.1.1 after 20 s; *Restart to update*
  detached both panes, 0.1.1 started with the same `--session` and reattached them (about 23 s,
  mostly the updater). 0.1.1 then found 0.1.2; closing the window applied it with no relaunch.
  No terminal ended; no `terminal.kill`/`rm`/`run` or `server.*` in the logs.
- Found and fixed before the first live restart: Velopack relaunches without the command line
  unless given it, so an updated `--session` run would have come back on the default core; and
  its default apply-at-start would restart the app unasked (now off, ADR-0010).
- Found: the notices must follow the build actually packed. A patched control clone ships its own
  projects and `THIRD-PARTY-NOTICES-CONPTY.txt`; `notices.ps1` restores with the same control
  source and also collects notice files found in the publish folder.

Not done (rest of M6): installing `Peguwire-win-Setup.exe` on a clean Windows VM (no Windows
Sandbox on the build machine); code signing (no certificate; Velopack warns, SmartScreen will);
an app icon (the installer uses Velopack's default); a release feed (the repository has no remote
yet, so no `PeguwireUpdateUrl`). The first start of an unsigned copy took about 10 s (Defender
scanning 267 files); measure again once signed.

### 2.4 Linux and macOS (M7, part)

**Done on Windows, 2026-11-08** (no Linux or macOS machine, no WSL on the build machine):

- The SDK's Unix-socket transport runs over a real AF_UNIX socket (Windows has them): connect,
  handshake, a framed call and its reply, and "core unavailable" when nothing listens
  (`UnixSocketTransportTests` in the SDK). Endpoint path rules were already unit-tested.
- The app publishes self-contained for `linux-x64` and `osx-arm64` with no warnings, each with its
  own native libraries (Skia, HarfBuzz; `libAvaloniaNative` on macOS).
- `build/pack.ps1 -Runtime linux-x64` makes `Peguwire.AppImage` and the Linux feed from Windows
  (vpk's `[linux]` directive), beside the Windows packages in one feed folder. macOS packages can
  only be made on a Mac (vpk has no cross-pack for app bundles, nor signing or notarisation); the
  script says so.
- Per-OS defaults (`PlatformDefaults`): the terminal font when none is chosen is Cascadia Mono,
  Menlo, or fontconfig's `monospace` (the control's own default exists only on Windows). On macOS
  the app shortcuts use Cmd (Cmd+Shift+P, Cmd+C and Cmd+V, …; Ctrl+Tab stays), Cmd counts as a
  command modifier there and nowhere else (the Windows key is the OS's); unit-tested for both.

**Linux live, 2026-11-08**, in a VirtualBox VM: Debian 13 (glibc, kernel 6.12), minimal install
plus Xfce on X11, hc 0.1.18 from its install script, scratch session `herdrnet-probe`:

- The SDK probe passes end to end over the core's real socket
  (`$XDG_RUNTIME_DIR/herdr-core/<session>.sock`): handshake 53 ms, attach 8 ms, reattach to first
  paint p50 0.9 ms, reconnect 2.2 ms, the terminal survives the client, mirror, events,
  `resize_notifications` and the supervisor all as on Windows.
- **It found an SDK race** that Windows timing hid: disposing an event subscription (or a terminal
  stream) completed its pipe reader from the disposing thread while the consumer was mid-read, so
  the consumer's `AdvanceTo` threw and the buffer it held was freed under it. The channel's reader
  now defers that completion to the consumer's `AdvanceTo`, and reads after it report the end (two
  SDK tests reproduce both halves; 118 SDK tests).
- The app (`linux-x64`, patched control) runs on X11: connects, lists, shows a terminal, takes
  typed input (xdotool), draws colour, bold, UTF-8 (ü, €) and a wide emoji with the cursor aligned;
  the default font resolves to DejaVu Sans Mono. Closing the window detaches (log: one `Detached`,
  no kill, rm, run or server call); the terminal stays live and reopening restores the tab and
  reattaches with the screen intact.
- `Peguwire.AppImage` packed on Windows runs there through FUSE and behaves the same. It needs
  `fusermount` (package `fuse3`, present on full desktops) and `libfuse2t64`; without them it
  stops with AppImage's own FUSE message.

Not done: Wayland, a desktop with a real keyboard and IME, copy/paste and the clipboard on Linux,
installing through the AppImage's update feed, aarch64; anything on macOS (needs a Mac).

### 2.5 Remote cores and machines (M8)

**Built and live, 2026-11-08** (ADR-0011), the Windows app against hc 0.1.18 in the Debian VM:

- **Connection profiles**: name and command in the settings (*Connections*, with *Start with*),
  `--profile <name>` / `--local`, and *Open … in a new window* in the palette. The window title and
  footer name the profile (`Peguwire · vm`, `● peguwire-linux · hc 0.1.18 · via vm`).
- Over `ssh -i … -p 2222 dev@127.0.0.1 .local/bin/hc connect --session herdrnet-probe`: connected in
  about a second, listed the VM's terminals, attached and took typing (`from-windows-42` came
  back), and showed the workspace and tab the **Linux app had made in that core** (the layout lives
  in the core, ADR-0006).
- **Cutting the line** (ending the app's `ssh`): banner *Disconnected from vm* with *Reconnect*,
  the pane keeps its last screen, and no new `ssh` ran in the next 20 s (it would have started a
  stopped core). *Reconnect* ran the command once and reattached.
- **Machines**: in the VM's core, `hc machine add localhost --name loop --session loop-target`.
  The sidebar's *Machines* showed `loop · peguwire-linux · connected · hc 0.1.18`; its terminal
  `loop/t1` attached through both hops (7 ms, first paint 57 ms after the pane opened). With its
  login broken, the next read showed it red, *unreachable*, *Machines · 1 not connected*;
  *Reconnect* (`machine.connect`, 166 ms) brought it back once the key was in place.
- The log held no kill, rm, run or server call, and no part of the command (the transport's
  description is now `ssh (a command)`; the first run's log had the whole line, key path included).
- Found and fixed on the way: the banner's button kept keyboard focus after it disappeared (focus
  now returns to the pane); the pane said *Reconnecting…* while nothing was (now *Waiting for the
  connection…*); the new-terminal folder sent this machine's home to the remote core.

**SSH that asks** (2026-11-12, ADR-0016): ssh's questions come to the app through `SSH_ASKPASS`
(the app's own executable in a windowless mode, over a per-user pipe). Live against the Debian VM's
sshd with an empty known_hosts and no key: from Windows (`--profile` and the every-computer window,
Portuguese) and from the VM itself (English), *É mesmo vm?* showed ssh's text with the fingerprint
(the same as `ssh-keygen -lf` on the VM's host key), *Confiar e ligar* added it to known_hosts, the
hidden password box logged in, and the VM's terminals listed. *Cancel* held: the next attempts'
questions were declined without a dialog, and *Try again* asked again. Ending ssh during a question
closed its dialog on both systems (found on the way: on Windows the helper outlived a killed ssh and
kept the dialog open; it now watches its parent). The log held only *ssh asks for vm: HostKey* and
*answered*; the password was in neither the log nor the settings. UI Automation reads the hidden box
as bullets (Avalonia 12 has no password flag for it).

**A bad network, emulated** (2026-11-15): `tc netem` on the Linux VM's interface, a `--profile` run
from Windows over `ssh … hc connect` with a scratch core (a terminal printing every 200 ms open in
the pane), timed by the app's 10 s `machine.list`. VirtualBox NAT ends the TCP connection on the
host, so this shapes the VM's side only: an approximation, not a WAN.

| Network | What happened |
|---|---|
| 150 ms ±30, 2 % loss | worked; calls 122–254 ms |
| 300 ms ±100, 10 % loss | worked; calls 326–946 ms; UI input lag stayed under 50 ms |
| blackhole 45 s | *Connected*, pane frozen; the call in flight answered after 51 s, then normal |
| blackhole 180 s | the same; answered after 177.5 s |
| blackhole kept on | *Connected* and frozen for **9 min 16 s**, until the VM's sshd gave up; then *Disconnected* and *Reconnect* as designed |

The SDK only noticed a loss when the transport ended, and nothing watched the core's 15 s heartbeat,
so a dead line looked like a quiet one for as long as TCP took. HerdrNet now counts a connection as
lost once a subscribed core sends nothing for `SilenceLimit` (45 s): live with the changed SDK over the
same ssh, a 90 s blackhole failed the call in flight 45 s after the last frame and the state turned
*Disconnected* 2 s later (ssh ended). In the app since HerdrNet 0.1.21.1, live the same evening: a
90 s blackhole with the `tick` pane open logged *no word … for 48 s: the line counts as lost* (the
limit is checked every 5 s), the pending `machine.list` failed, and the connection was reported lost
2 s later, so the window waits on *Disconnected* with *Reconnect*; nothing redialled. A cut shorter
than 45 s still passes unnoticed and recovers by itself.

Not done (M8): a real WAN, `via` machines, and the core-side `machine`
management (add, login, rename, remove stay with `hc machine`); ssh's questions on macOS (no Mac).

### 2.6 Docking, colours and accessibility (M9)

**Built 2026-11-09** (ADR-0012), live against the scratch core on Windows through UI Automation
only (someone was working at the machine, so no simulated mouse or keys):

- **Free layout**: any pane splits right or down (toolbar ⇥ ⤓, `Alt+Shift+Plus`/`Minus`, `Cmd+D`
  and `Cmd+Shift+D` on a Mac, palette), up to 8 panes. The two-stacked tab drew as before through
  the tree; splitting its top pane right made a layout no preset had, and picking a terminal filled
  the new empty pane. **Closing a pane** (×, `Ctrl+Shift+W`) removed it and gave its room to its
  neighbour: the log shows only that pane's terminal detached, the others kept their attach though
  their indices moved.
- **Dragging**: dividers (a line while dragging, stored on release), terminals from the sidebar and
  pane title bars onto a pane (middle: swap or replace; an edge: a new pane there). Built and
  unit-tested as edits; not tried by hand (it needs a mouse).
- **Keyboard**: focus moves by geometry; *Pane: wider/narrower/taller/shorter* in the palette move
  the nearest divider; `Ctrl+Shift+E` goes to the sidebar, Esc there back to the pane.
- **Workspace colours**: *Terminal colours* on a workspace's menu and in the palette (Campbell, One
  Half Dark, Solarized Dark, the control's schemes), stored in the core's document. Set from another
  client, the app reattached only the shown pane, in Solarized Dark.
- **Accessibility**, checked through UI Automation: sidebar rows say everything they show in colour
  ("probe-1717312, t1, pwsh, killed"; unread, pinned), each terminal says which it is and where
  ("Terminal vs1-fresh, t15, pane 1 of 2", in reading order), glyph buttons have names (layouts,
  splits, close tab, close pane), notices and the connection banner are live regions.
- Found on the way: pane indices follow creation, so after a close the top pane was "pane 2 of 2"
  and "the first empty pane" was not the leftmost; both, and the tab's name, now follow the tree's
  reading order.

Not done: drag and drop and divider drags by a person, a screen reader (Narrator, VoiceOver,
Orca) reading the app, high-contrast themes, the terminal's own text for screen readers (the
control has none).

**Acceptance for VS1**

- Every step passes against hc 0.1.18 on Windows 11, in a scratch `HC_SESSION`.
- No call to `terminal.kill`, `terminal.rm`, `server.stop` or `server.restart` appears in the
  client log of a VS1 run (ADR-0009).
- Reattach (click → first paint on screen) under 150 ms locally (p50 of 20 runs).
- A 50 MiB flood into the shown terminal keeps the UI responsive (input echo < 200 ms during the
  flood) and the app's working set grows by less than 64 MiB (bounded pump, credit back-pressure).
  Memory already holds in the M1 window (flat); responsiveness does not yet (dispatcher lag to 2 s,
  `03` "Flood and reattach"), so VS1 needs the frame-paced feed in `DevolutionsTerminalView`.
- Killing the core while the app runs: banner *Reconnecting*, pane keeps its last screen; starting
  the core again reconnects and reattaches without user action.

## 3. MVP feature list

### Must (MVP 1.0)

| Area | Feature | Notes |
|---|---|---|
| Connection | Locate `hc`, connect, reconnect with backoff, direct → `hc connect` fallback, banner per state | `06` §4.2 |
| List | Sidebar list from the mirror; status chip, unread dot, pinned on top, finished dimmed, filter box | ADR-0007 rules |
| Terminal | Attach visible panes at real size; detach hidden; reattach on show; keep last screen while reconnecting | ADR-0008 |
| Input | Keys, paste (bracketed when asked), mouse, focus, resize; app chords never forwarded | `06` §5 |
| Tabs and splits | Tabs; presets 1 / 2 side / 2 stacked / 2×2 | P3, P11 |
| Workspaces | Groups in the sidebar, document `peguwire`, membership label, *Unassigned* group | ADR-0006 |
| New terminal | Shell, template (`templates.list`) or command; folder; name; workspace; open in tab/split | P5 |
| Mark read | Focus for 1 s or `Ctrl+Shift+R` sets `herdr.seen` | P8 |
| Pin | `herdr.pinned` | — |
| End / remove | Confirmed `terminal.kill` / `terminal.rm` from the context menu only | P13, ADR-0009 |
| Restore | On start: layout from the document, attach visible panes only | — |
| Settings | Font, size, theme (Fili.Theme.MudAvalonia light/dark), hc path, keybindings | local `%AppData%\Peguwire` |
| Packaging | Windows installer with Velopack, `packId` `Peguwire`, self-update of the app only | never touches the core |

### Should (MVP 1.x)

- Command palette; jump to next "needs you"; taskbar badge.
- "Sized by another viewer" hint (`resize_notifications`).
- `terminal.keep` toggle (built). *Restart as shell* is not offered: the core restarts a kept
  terminal itself and has no method to restart an ended one (0.1.18).
- Send text to an agent without attaching (`terminal.send`), e.g. from the palette.
- Linux and macOS builds (the SDK and control are cross-platform; needs testing, Unix sockets).

### Won't (MVP)

| Out | Why |
|---|---|
| Bundled core, starting/stopping/updating the core | ADR-0003, ADR-0009 |
| Machines management (`machine.add/connect/rename/rm`), remote over SSH | list shows `machine/tN` terminals already; managing them is post-MVP |
| Files (`file.*`, `machine.exec`) | not a terminal concern |
| Free docking, drag-and-drop layouts | P11 |
| Status inferred from screen text, notifications from output patterns | ADR-0007 |
| Per-terminal rename in the core | not in schema 0.1.18; display-name override lives in the document |
| Our own libghostty-vt view | fallback only (ADR-0004) |
| Accessibility beyond chips with text | control-limited; tracked as a risk |

## 4. SDK scope for the MVP

All built and tested on 2026-11-08 (`05`; 113 tests; probe green on both transports). Needed by
VS1 or the Must list:

| SDK addition | Needed by |
|---|---|
| `TerminalMirror` | VS1 List |
| `ConnectionSupervisor` | VS1 Connect, reconnect |
| `AddHerdr()` | app host |
| typed `status`, `turn`, `title`, `labels`, `size` payloads | mirror |
| `terminal.rm`, `keep`, `send`, `keys`, `interrupt`, `wait`; `templates.list`; `machine.list` | context menu, new-terminal dialog, sidebar |
| `resize_notifications` | Should: "sized by another viewer" |

## 5. Quality bar

- SDK: every public member covered by `FakeCore` tests; the schema contract test green; the probe
  green on both transports.
- App: view models tested without Avalonia (`TerminalSession` against a fake view and `FakeCore`);
  one headless Avalonia smoke test that opens the window and attaches to a `FakeCore` terminal.
- Live checks before each release: VS1 acceptance, the hands-on M1 checklist (keys, mouse, paste,
  IME, flood, Claude Code and Codex), a close/reopen cycle with ten terminals.
- No terminal bytes or call parameters in logs.
