# 21 — Agents that use Peguwire

Status: **proposed** (2026-11-28; the choice is [ADR-0023](../adr/0023-agents-reach-peguwire-through-a-command.md)).
Nothing built. Open questions in §8 are the owner's.

## 1. Where agents stand today

Agents already work well *inside* Peguwire:

- They run in its terminals, and what they report (OSC 7501) is all Peguwire shows of their state
  (ADR-0007): the pixel art, unread, *Next needing you*, the Pasture, *Start again*.
- They drive terminals through Herdr Core's `hc`: `run --bg`, `send`, `read`, `wait`, `keys`, with
  `$HC_TERMINAL_ID` as their own address and `hc --skill` as a manual written for them.
- A little of Peguwire is already in reach, because the screen follows the core: membership is label
  `peguwire.workspace` (ADR-0006), so `hc label t7 peguwire.workspace=<id>` moves a terminal into a
  workspace on every device; `herdr.pinned` pins it.

What they cannot do is anything aimed at the person *looking at* Peguwire: put a terminal in a pane,
split beside their own, name it, make a workspace, or say "look at this". `hc --skill` itself says it
does not arrange windows. Those are the moments an agent most wants: "the tests are failing, here is
the log next to me", "I started a reviewer, watch it here".

## 2. Goal and non-goals

- **Goal:** any agent running in a Herdr Core terminal can arrange and point at Peguwire's layout,
  with one command it discovers on its own, and the result shows on every device that views that core.
- **Not:** a second terminal API. Starting, typing, reading and waiting stay `hc`'s; this adds only
  what is Peguwire's (the `peguwire` document, its labels, the person's attention).
- **Never:** ending or removing anything (ADR-0009), or taking keyboard focus from the person.

## 3. Shape: a command and a skill

A console program shipped beside the app, `peguwire` (`peguwire.exe` on Windows, in the AppImage and
the macOS bundle elsewhere), with `peguwire --skill` printing a manual in the style of `hc --skill`.
It talks to the core the way the app does (HerdrNet, the session from `HC_SESSION` or `--session`),
and edits the layout with the app's own pure edits.

- **Why a console program of its own:** the desktop app is a GUI-subsystem program; on Windows a
  shell neither waits for it nor gets its output (the same reason `Fili.Peguwire.HcConnect` exists,
  ADR-0022).
- **Why the app need not be running:** the layout is core document `peguwire` and every viewer
  follows it (ADR-0006). An edit made while Peguwire is closed is there when it opens, and a phone
  viewing the same core sees it at once.
- **Shared code:** `WorkspaceDocument`, `SplitLayout`, `PaneRef`, `LayoutPlanner` and `WorkspaceStore`
  are UI-free already (only `WorkspaceTreeViewModel` is not). They move to an Avalonia-free project,
  `Fili.Peguwire.Layout`, which the app and the command both reference; `LayoutPlanner`'s notices
  keep coming from `Fili.Peguwire.Translations`. Conflicts are handled as the app handles them: an
  edit is a pure function, re-applied on a version clash.

## 4. Commands (first set)

`<t>` is an address as `hc` takes it (`t7`, a name, `machine/t7`); left out, it is the caller
(`$HC_TERMINAL_ID`). Output is JSON when piped, like `hc`'s.

| Command | What it does | How |
|---|---|---|
| `peguwire ls` | Workspaces, their terminals and panes, names | read `peguwire` |
| `peguwire workspace new <name>` | A workspace | document edit |
| `peguwire move <t> <workspace\|none>` | Into or out of a workspace | label `peguwire.workspace` (ADR-0006) |
| `peguwire place <t> [--beside <t>] [--tab]` | Into its workspace's panes: split beside a terminal (by default the caller), or as a tab in its pane | `LayoutPlanner.Place`, `SplitPane`, `AddToPane` |
| `peguwire name <t> <name>` | Its name in Peguwire (blank: the core's again) | `WithName` |
| `peguwire flag <t> [--note <text>]` | Asks the person to look: unread again, and a notice in every viewer | drop `herdr.seen` (ADR-0017), request record (§5) |
| `peguwire --skill` | The manual for agents | text |

Left out on purpose: kill, rm, restart, keep, anything that types into a terminal (that is `hc send`),
and switching which workspace a window shows (local to each window, `settings.json`, never stored).

## 5. Asking the person to look

What a window shows is the person's (ADR-0018 and the loose-pane rule), so an agent never switches
it. `flag` does two things a person can ignore:

1. **Unread again**: the terminal loses `herdr.seen`, so it shows as unread in the sidebar, the
   Pasture and *Next needing you*, by the rules that already exist.
2. **A notice**: a record in core document `peguwire.asks` (address, note, time, who asked), which
   every running viewer shows as a notice with *Show* and *Dismiss*. *Show* opens the terminal by the
   usual rules (in its workspace, or on its own if it has none); *Dismiss* or *Show* clears the record
   for every viewer. A note is shown as plain text, untranslated, and never logged (it may hold
   anything the agent read).

## 6. Rules the command keeps

- **No end, no remove, no kill:** it has no such command, and its code never calls
  `ITerminalActions` beyond labels (ADR-0009).
- **Only the person's attention, never their keyboard:** no focus change, no window raised, no
  workspace switched.
- **Its own core only.** `peguwire` edits the layout of the core it talks to; another computer's
  terminal appears in it as `@core:address` (`PaneRef`), as the app does.
- **Never logs terminal bytes, notes or parameters** (as the app).

## 7. Why not MCP first

An MCP server would need to be configured in each agent and kept running, and would reach only
agents that speak MCP. Agents in Herdr Core terminals already run shell commands and already learn
`hc` from `hc --skill`; `peguwire --skill` fits the same habit, works for every agent, and needs no
server. An MCP wrapper over the same commands is still worth having for an agent outside a terminal
(Claude Desktop, say): a thin `peguwire mcp` mode exposing §4's commands as tools, added after the
command exists, with the same rules.

## 8. Open questions (owner)

1. **Name of the command.** `peguwire` (clear, long) or a short alias such as `pw`.
2. **`flag` on its own computer only, or every viewer?** §5 proposes every viewer of that core
   (the phone too).
3. **May an agent place a terminal in a workspace the person is not looking at?** Proposed yes: it
   changes no screen until that workspace is opened.
4. **A limit on notices**, so a looping agent cannot flood them: proposed one open notice per terminal,
   a new `flag` replacing its last.

## 9. Agents on other computers

Herdr Core already lets terminals on different computers reach each other, without Peguwire: once
a computer is added to a core as a machine (`hc machine add <ssh target>` or `--via <command>`), that
core's terminals address the other's as `machine/t7`: `hc send pc20/t3 "…"`, `hc read pc20/t3`,
`hc run --on pc20 …`. Each direction is its own: A adding B lets A's terminals reach B's, not the
reverse.

**Peguwire already bridges every way in** (0.2.2, `BridgeCommand`, `ComputerBridge`, `BridgeCopy`):

```text
hc machine add --name desk --via "<local app data>\PeguwireBridge\current\Fili.Peguwire.Desktop.exe bridge desk"
```

`bridge <computer>` opens the carrier of a computer this desktop joined, whatever its kind (SSH, the
gateway, a relay, Remote Desktop), with the key or token kept for it, and carries Herdr Core's
connection over stdin and stdout. It checks that hc's line for the far side asks for that connection
and refuses anything else (`hc machine update` copying hc over) with exit 127 and words. It runs from
the bridge copy, so an update never finds it locked. So any transport already reaches any transport
(owner, 2026-11-28: "any transport type should be able to talk to any transport type"); a transport
added later works with no change. Seen again on 2026-11-28 with two scratch cores (hc 0.1.21): a
`--via` program that ignores hc's line and runs `hc connect` makes the far core `connected`, its
terminals listed as `b/t1`, `hc read` and `hc send` working through it.

### 9.1 What is left: the app does the linking

Today the person types `hc machine add` with the bridge copy's full path. Left to build:

- **An option in *Get access*:** "Let this computer's terminals reach it", off by default, running
  `hc machine add --name <computer> --via "<bridge copy> bridge <computer>"` on this computer's core
  (`machine.add` through HerdrNet). It lets every terminal (and agent) here drive the other
  computer's terminals, which is more than a viewer needs; the confirmation says so. Beside it,
  *Stop letting them* (`machine.rm`). A joined computer already linked shows as linked.
- **`peguwire link <computer>` / `unlink`** in the Â§3 command, the same for agents and scripts, so no
  one has to know the bridge copy's path.

What holds, built or not:

- **Who can link:** any computer with a core (Windows, Linux, macOS), to any computer it has joined,
  over whichever way it joined. A phone or a page has no core: it can view, never link.
- **Each direction is its own:** A linking B lets A's terminals reach B's; for B's to reach A's, B
  joins and links A too.
- **Secrets stay in the secret store:** the bridge reads the key or token itself; the command line hc
  keeps and shows (`hc machine ls`) holds only the computer's name.
- **A link lives as long as its way in:** a relay link needs the app running on the other computer, a
  Remote Desktop link an open mstsc session, a gateway link the gateway listening. To check before
  building the option: how hc dials a `--via` machine again after its link drops.
