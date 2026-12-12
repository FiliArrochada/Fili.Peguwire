# 30 - Pasture Valley

**Status: superseded.** On 2026-12-12 the owner made the cutaway ([design 31](31-pasture-workbench-study.md#cutaway-follow-up))
the Pasture on every head and in release builds, and removed every other layout: this alpha's map, its
Decorate yard and release mementos, the comparison layouts and the original Pasture. Kept as the record
of what was tried; its playtest was never run. Extends
[the living Pasture](23-living-pasture.md); the [review findings](24-pasture-review.md) still apply.
The static mockups below illustrate an earlier layout, not the current alpha.

The Pasture should feel like a place you can make yours. Real agents remain the sheep; real
workspaces remain fenced paddocks. Check the flock, help when needed, and, if you want, spend a
moment decorating. Nothing needs care while you're away. No XP, currency, streaks or mandatory walking.

## What the mockups explore

| [Desktop: valley overview](30-pasture-valley-desktop.png) | [Phone: one farm at a time](30-pasture-valley-phone.png) |
|---|---|
| ![Two farms linked by a bridge. A dog sits beside a waiting sheep on East Farm. Open terminal stays above the map.](30-pasture-valley-desktop.png) | ![Only West Farm is in view. The farm picker and Open terminal action identify the waiting sheep's farm without panning.](30-pasture-valley-phone.png) |

- **A valley of farms.** One farm per computer, with paths linking the house, barn, quest boards and
  gates. A bridge connects the farms visually, not as a prerequisite to reach them. Farm signs or the
  picker jump directly to a farm. Keep landmarks stable when a computer goes offline; say that it
  is offline instead of implying its agents are idle.
- **A place to make your own.** Enter Decorate at the house. Start with three fixed spots along the
  yard for free props such as trees, stones and signs. Place, swap or remove props without moving
  sheep, blocking gates or changing terminal state. Spot outlines are only shown while editing;
  they're included in the mockups to illustrate the idea.
- **Mementos, not scores.** Offer a dated cosmetic object for a verified milestone, starting with
  one event type: a tag whose CI passed. The person chooses whether and where to display it. No count
  or empty trophy slots. Ordinary decorations never need to be earned.

The mockups use existing Pasture sprites and palette. Names, prop positions and map shapes are
illustrative, and most app chrome is omitted. The phone sketch shows West Farm while the waiting
sheep is on East Farm. The desktop sketch shows where the dog sits.

## Connection bridges

The next map study treats a bridge as this device's connection to a remote machine, not a link
between machines. Keep the bridge in place and use the [broken bridge sprite](30-pasture-valley-bridge-broken.png)
with a **Disconnected** label when that connection drops. The broken bridge says nothing about
whether the machine or its agents are still running. The 48 × 32 prototype sprite is adapted
from the Pasture's existing Mini World `Bridge.png` (CC0).

Use a light fog of war over a disconnected machine's fields. Keep its landmarks and last-known
flock visible, label the view **Last seen at …**, and distinguish a sheep that *was waiting* from a
live request. Let people inspect the snapshot, but don't offer a terminal action for that machine
while disconnected. Reconnect clears the fog when fresh data arrives, not simply when a dial starts.
Other farms stay clear. The local core never has a bridge, and fog never represents a working,
idle or ended agent.

## Alpha playtest

The alpha has one shared map with a named barn per machine. Local and remote farms sit across
the river on wide views. On narrow views the river runs across the map and the farms stack
vertically. The farm buttons jump to a barn without hiding the other farms. Fenced paddocks represent
workspaces, and an open meadow holds unassigned agents. A workspace sign opens the workspace, and
a sheep opens its report card. Same-named workspaces on different machines remain separate. Panes
that display a terminal from another machine do not add another sheep. **Decorate yard** reveals
three fixed spots for a tree, rock or sign. Changes are saved per farm on this device and
do not move sheep or change what the core is doing.

A farm can also display one dated release memento. Outside the demo, paste a public GitHub
Actions run URL and its tag. Peguwire checks that the run completed successfully, identifies the
tag, and ran on the commit the tag resolves to. Failed, unrelated, and private runs cannot place
a memento. The demo uses an explicitly simulated memento and does not contact GitHub.

From the repository root, with `hc` on PATH:

```powershell
dotnet run --project src\Fili.Peguwire.Desktop --launch-profile Demo
```

Or select **Demo** as the launch profile in the IDE. It is the one demo: in the debug build it
fills the made-up terminals of `peguwire-demo` on this computer and a second disposable core,
`peguwire-demo-east`, as East Farm, with the companion on. The app uses the repository's demo
settings, turns motion off by default, and uses `hc connect` for East Farm.
That is a real command connection to a second core on the same device, not SSH, so its bridge
reads Connection. The demo starts on the Pasture, in the cutaway layout (design 31), with the
sidebar collapsed; the menu shows it again. East Farm puts `birch` (a question) in Greenhouse,
`ash` (permission) in Workshop and `alder` (idle) in Field. Try opening `birch` and returning to
the map. (The `--valley-alpha` switch this section described is gone with the alpha.)

1. With five people new to the Valley, alternate which view they try first. Start on the local
   farm or the local workspace. Ask them to open the agent waiting on a question, then return to their
   starting view. Between attempts, close Peguwire, stop the two disposable cores, and rerun
   the command with `-- --valley-target willow` appended for the second attempt. Do not explain how
   to use either view.
2. Record time to the correct terminal, wrong opens, and whether they returned without help.
   Include a narrow, motion-off trial. Report individual results as well as the median; do not
   expand the alpha if the Valley is slower or less accurate.
3. Check fog separately with the East Farm connection unavailable after it has loaded once.
   Ask what is known about Birch now and whether it is still possible to open its terminal.
   The bridge and last-seen label should explain the difference without a hint. For a manual
   loss, stop **only** the disposable east session with
   `cmd /c "set HC_SESSION=peguwire-demo-east&& hc server stop"`.
   This also stops its disposable terminals. Start that same session with `hc server start` in
   place of `hc server stop`, then click **Reconnect** on East Farm to see a fresh snapshot replace
   the last-known reports. To reset between attempts, close the demo, stop both named sessions,
   then relaunch.

The mechanical gate is stricter than the usability test: the pinned action only uses live
snapshots, works across farms without panning, preserves the selected farm on return, and
rechecks the connection when clicked. The usability results are not known until people try it.
