# Pasture research: the map and the work

**Status: the cutaway is the Pasture** on every head and in release builds (owner, 2026-12-12); the
comparison layouts, the research fixture (`--valley-research`) and the other Pasture views were removed.
The sections after the cutaway are the record of the study that led to it.

## Cutaway follow-up

The comparison layouts changed how people reached the text, but kept much of the old map's panel
layout. The cutaway tries a different scene, and is now what every run opens: rooms
share the farm's landscape instead of appearing as sidebar panels. The furniture, floors and
bridge are original art from the approved browser study; live sheep, names and workspace
membership are projected from the same desktop model used by the comparison.

```powershell
dotnet run --project .\src\Fili.Peguwire.Desktop --launch-profile Demo
```

Click Birch in **East Farm / Greenhouse** for the question or Ash in **East Farm / Workshop**
for the permission request. **Read full request** uses the existing reader; **Back** returns to
the same room and reopens its preview. **Open terminal** uses the same guarded terminal route
as the research layouts. Inbox and Finder remain available without introducing tabs.

The cutaway demo starts with the normal sidebar collapsed so the scene gets the full width.
The menu can still reveal the sidebar. The room markers label questions and permissions
directly, and a disconnected farm offers the existing **Reconnect** command on its sign.

The cutaway uses only catalogue sprites. Grass, path and bridge are the Valley's own:
seasonal ground tiles, `BridgeAcross` and `BridgeBroken`. The river is drawn from Mini World's
`Cliff-Water` banks with `Shore` water between them, and the bridge's deck names how
the machine is reached (Local, SSH, HTTPS, Relay, RDP or another route). Each farm is a Mini World house
with the machine's name and status on a sign above it; the path runs past the house to the
bridge. When the companion is on, it stands beside this computer's house as the shepherd (the
title bar's mascot, breathing while it listens or answers); clicking it opens or closes the
companion's panel. Each workspace is a Mini World hut
in the middle of a fenced yard's top side, its name centred above the hut. The fence leaves one wall of the hut, runs round the
yard and comes back to the other wall, and the gate under the hut carries the workspace's colour.
The hut is windowed on this computer, timber on another machine and thatched for a farm's
further workspaces. High Contrast hides the yard and keeps the text.

To demonstrate stale rooms, stop only the disposable East core (for an unsuffixed demo set
`HC_SESSION` to `peguwire-valley-east-cutaway` in a separate prompt before calling
`hc server stop`). The bridge breaks and East's last-known markers remain inspectable but
cannot open a terminal. Relaunch the demo to reseed its disposable cores.

## Assessment

The Avalonia shell (`MainView`) keeps Pasture and the terminal panes as alternate views.
`MainViewModel` and `MachineRegistry` already own navigation, machine/core routing and terminal
placement. Each machine's `TerminalListViewModel` consumes its supervisor's mirror;
`PastureViewModel` projects workspace groups into paddocks with stable sheep spots. The Valley
alpha adds tiled ground, one shared map, retry and fog, plus a pinned terminal shortcut. Reuse
these, including the existing theme, localization, High Contrast behavior and real terminal
control. Do not create another terminal protocol or a window for Pasture.

The live agent integration supplies state, a kind and an optional status message, terminal
working directory and identifiers. The agent label deliberately contains numbers and IDs, not
transcripts or prompts. A working directory is searchable but is not necessarily a repository
root. Real conversations, command payloads, logs and diffs are not structured feed data. The
prototype shows only the available metadata and directs people to the terminal for the rest.
The development demo has clearly marked illustrative evidence for the long request; its
disposable terminal accepts input without running the illustrated command.

## Interaction design

| Reference | Adapt | Not carried over |
| --- | --- | --- |
| Disco Elysium | Keep the selected entity and its text in view together in Live Pasture | Proximity gates, fixed prose width and prescribed answers |
| [Against the Storm](https://wiki.hoodedhorse.com/Against_the_Storm/Tutorial_Walkthrough) | Separate a map cue from the inspection surface; explain missing actions | Timers, assignments, and urgency |
| Stellaris | Link a spatial location to a distinct working surface, with a breadcrumb and an explicit Locate action | Nested investigation steps |
| [RimWorld](https://www.youtube.com/watch?v=xEdS2MXrmMQ&t=43s) | One non-modal attention inbox, independent of camera position | Interruptions or urgency; no inferred unread/history for requests |
| [Shadow Empire](https://ftp.matrixgames.com/pub/ShadowEmpire/Shadow%20Empire%20manual%20EBOOK.pdf) | A wide reading surface separate from operational monitoring | Dense chrome and unnecessary tabs |
| Fallout Shelter / Oxygen Not Included | Visible membership and overlays on the same map | Staffing, resources, or moving entities to acknowledge requests |

These are design analogies, not participant findings. The three choices under the Valley layout
switch share one session projection, finder, inbox, request renderer and terminal route:

- **Live Pasture.** Selecting a sheep opens a resizable reader alongside the desktop valley.
  On a narrow viewport a short preview sits at the bottom; the sample long request can expand
  to a dedicated reader. Scrollable prose wraps, and selectable monospaced technical content
  scrolls horizontally instead of hiding long lines. Open terminal stays above the scroll.
- **Workbench.** Start on the full valley. A sheep gives a short preview and a direct terminal
  action. Read full request opens a separate work area. On desktop it pairs the queue and a
  reader; at narrow widths the queue and reader are separate pages. Back returns to the origin;
  Locate is an explicit spatial jump. Global inbox/search do not require finding the sheep:
  use the study toolbar or search for them in the existing application command palette.
- **Terminal list.** A conventional list grouped by machine/workspace with the same search,
  type filter, inbox, reader and direct terminal action. No map work is needed to find a session.
  The normal application sidebar and shortcuts are left unchanged.

Selection is keyed by machine route, core ID, terminal address/creation time and agent session ID when
reported, not by name or sprite position. The terminal launch rechecks the current list row and
consumed mirror, including after a layout write. Disconnection freezes the last observed data
in memory, labels it stale and excludes it from the live count. Clicking stale content only
inspects it; a different core or agent session never inherits the selection. The timestamp
is the last accepted live snapshot observed by this application, not a server heartbeat.

Working, done and idle use the existing terminal states. Question and permission require an
explicit blocked kind; error requires a reported error. Other blocked states use a distinct
generic label, and absent status remains unknown. The overview, attention and connectivity
overlays change markers and emphasis, not membership or sorting. The map, reader and query
controls stay mounted across terminal round trips. New requests append to the attention queue
without resorting existing entries or replacing unchanged reading content. Workbench and the
baseline share the queue and search controls.

## Implementation and verification

1. Use a read-only session projection over the existing mirrors and workspace membership
   rules. Keep last-known snapshot data separate from the current actionable terminal row.
2. Build one shared reader and list with incremental updates, two navigation workflows and
   a debug-only switch. Keep the real terminal the only response surface.
3. Compare equivalent tasks at desktop and narrow widths, then run counterbalanced participant
   sessions. Record times and outcomes without capturing any terminal content.

### Run it

From the repository root, with Herdr Core's `hc` available:

```powershell
dotnet run --project .\src\Fili.Peguwire.Desktop --launch-profile Demo -- --valley-research
```

For a separate run, add `--valley-demo-instance trial2`; `--valley-research-size 60`
selects the larger fixture, and `--valley-target willow` changes the short-question target.
The demo starts on the Valley. The four farms are disposable cores on the same host; the
second Ash in North Farm intentionally resembles East Farm's Ash. In the standard fixture,
four farms have three workspaces each and six agents each. To demonstrate the offline
condition, run `$env:HC_SESSION = 'peguwire-valley-west-study-south'; hc server stop; Remove-Item Env:HC_SESSION`
in a separate disposable prompt and select its
retained permission request. This targets only the unsuffixed disposable standard demo, not
the owner's core. Use the actual corresponding demo name for a suffixed or large trial.
Restarting the demo reseeds the missing terminals. `--valley-research` needs `--demo`.

- Find Birch on East Farm, read the v1 compatibility question, open its terminal, type a
  response and return using the Pasture button or the existing Pasture shortcut.
- Read East Farm's Ash request. Check the command, folder, previous error, eight files and
  full diff including the right edge. In Workbench, use the queue to pick the next request
  without returning to the map. Use the list layout for the same tasks.
- Check the inbox when a farm goes offline: its last-known request is inspectable, but not
  counted or openable. To check background updates, make a different demo terminal report a
  question while Ash remains selected, or run the automated test below.
- Resize the desktop app to phone width; this tests the responsive design, not Android/iOS
  terminal support. The prototype is not exposed on phone heads.

```powershell
dotnet test --project .\tst\Fili.Peguwire.ViewTests -- --filter-method '*Valley_*'
```

### Compare and decide

Give newcomers the same short and long tasks and equivalent initial states in all three
layouts. Rotate the layout order across participants and vary the target so they cannot
succeed from memory alone. Count wrong opens and stale opens; time to correct terminal focus,
time to appropriate response, unaided return to the original state and comprehension
(command, directory, reason and expected effects). Record only task IDs, timings and
outcomes, never pasted terminal text or commands from real sessions. Use 24 agents with
one disconnected farm for the standard trial and repeat a scan and update with 60 agents.

Targets, not results: terminal focus within 10% of the list; attention finding at least 20%
faster; no increase in wrong opens; deterministic restoration 100%; unaided return at least
95%; zero stale opens; long-request comprehension no worse than the list. Automated
control/view tests can exercise deterministic behavior, not comprehension or comparative speed.

The targeted Avalonia tests cover same-name sessions, short and long reads at 390 and 1120 px,
High Contrast, keyboard open, selection and scroll restoration, a new request during reading,
and unavailable or replaced sessions. Removing the live predicate from the inbox count
made all five new scenarios fail on disconnect; restoring it made them pass. The native
24-agent demo opened East Farm's Birch via the inbox and accepted a test answer in its
disposable terminal. At 60 agents, the desktop window and inbox responded and the live count
went from six to five when the disposable South core stopped. That is a smoke check, not a
frame-rate benchmark or a measured time to complete a user task. Debug event logs record
layout, action and pane-routing timing only; they do not include search terms or terminal text.

**Provisional recommendation:** favor Workbench for sustained reading and multiple requests;
its map does not compete with the diff for space, and short questions can bypass it. Live
Pasture remains the stronger candidate for a single short diagnostic check where maintaining
map visibility matters. Neither recommendation is a usability result. Keep the direct list
regardless of which map workflow wins. Before shipping, test the live screens with participants;
real transcript/history integration, per-request read receipts, participant timing and mobile-head
deployment are not part of this development study.

### Changed components

`Pasture/ValleyResearch.cs` holds the shared projection and identity, `ValleyStudyView.cs`
the layouts and shared controls, and `ValleyStudySample.cs` the technical evidence.
`ValleyAlpha.cs`, `ValleyView.cs` and the shell integrate those controls with the existing
map, sidebar and terminal route. The desktop launch profile and `DemoRun.cs` supply isolated
fixtures; the four translation sets and `ViewTests.cs` cover the new surface.
