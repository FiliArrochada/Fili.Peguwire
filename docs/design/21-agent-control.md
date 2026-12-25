# 21 — Agents that use Peguwire

> **Status:** proposed (2026-11-28, amended 2026-11-30; the choice is
> [ADR-0023](../adr/0023-agents-reach-peguwire-through-a-command.md)). Nothing of §3–§10 is built. Built
> beside it: the `peguwire` program, with `report` as its only verb ([22](22-agent-observability.md),
> 0.3.0), which reaches a computer only through *Set up reporting* (copied into Peguwire's folder
> there, not onto the PATH as §3 assumes), and the desktop's `bridge` (§9, 0.2.2). The open
> questions (§8 Q2–Q4) and the work are in [plan.md](../plan.md#agents).
>
> **Since 2026-12-24:** §11, Settings › Agents adds `peguwire mcp` to Claude Code's own MCP settings (D104).
>
> **Since 2026-12-14:** §3–§6 built (built.md *Agents arrange the layout*): the verbs, `--skill`, core
> document `peguwire.asks` and its notice. Differs from §3: `WorkspaceStore` stays in the app (it
> posts to the UI thread), and the layout library has no translations (a default workspace name is
> passed in), as the command is NativeAOT. `place` splits to the right, not along the longer side:
> the command cannot see the window.
>
> **Also since 2026-12-14:** §7's `peguwire mcp` and §10's *Teach agents Peguwire* built (built.md, both
> sections). Differs from §10: one text for every agent (`--as` checks the agent and prints the same
> file); the skill names the program by where *Teach* copies it, not by PATH; the request a terminal
> leaves instead of linking waits for `peguwire link` (§9.1), so the skill says only to ask the person.
>
> **Since 2026-12-22:** `peguwire link`/`unlink` built (built.md *Agents arrange the layout*): from a
> terminal, the request in `peguwire.asks` with *Review* in the window (*Review*, not *Link*: it opens
> the same option and confirmation as *Get access*). Differs from §9.1: outside a terminal it links
> nothing either, and says to link in Peguwire, as the bridge carries only a link the person confirmed
> in the app (decisions.md C1–C3). The skill now says to ask with `peguwire link`.
>
> Skill folders found in each agent's docs: Codex `CODEX_HOME/skills`, Copilot CLI `~/.copilot/skills`,
> OpenCode `~/.config/opencode/skills`, Gemini CLI `~/.gemini/skills`, Antigravity
> `~/.gemini/config/skills`.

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
It is the same program as the reporter (`src/Fili.Peguwire.Command`, `peguwire report`); the
commands below are subcommands beside it. An agent learns that the command exists from a skill
Peguwire installs on request (§10); the manual itself always comes from the binary. It talks to the core the way the app does (HerdrNet, the session from `HC_SESSION` or `--session`),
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
| `peguwire workspace remove <workspace>` | An empty workspace out of the layout (refused while any terminal belongs to it, a finished one included) | `RemoveWorkspace` |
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
  `ITerminalActions` beyond labels (ADR-0009). The one thing it removes is an empty workspace from
  the layout (`workspace remove`, added 2026-12-18): its terminals are moved out first, by the agent.
  Since 2026-12-22 (D88, ADR-0009's second amendment) `again` also removes the **ended** record a
  terminal it started replaced, once the new one runs, as *Start again* does: rm only, never kill,
  never a running terminal. The risk it adds: an agent can make an ended terminal's record go without
  the person seeing it, so `again` says each replacement in its output and `RemovalWatch` hears it first.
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

1. ~~**Name of the command.**~~ Decided (owner, 2026-11-30): **`peguwire`**, no short alias.
2. ~~**`flag` on its own computer only, or every viewer?**~~ Decided (owner, 2026-12-14): **every
   viewer** of that core (the phone too), as §5 proposes.
3. ~~**May an agent place a terminal in a workspace the person is not looking at?**~~ Decided (owner,
   2026-12-14): **yes**; it changes no screen until that workspace is opened.
4. ~~**A limit on notices.**~~ Decided (owner, 2026-12-14): **one open notice per terminal**, a new
   `flag` replacing its last.

## 9. Agents on other computers

Herdr Core already lets terminals on different computers reach each other, without Peguwire: once
a computer is added to a core as a machine (`hc machine add <ssh target>` or `--via <command>`), that
core's terminals address the other's as `machine/t7`: `hc send pc20/t3 "…"`, `hc read pc20/t3`,
`hc run --on pc20 …`. Each direction is its own: A adding B lets A's terminals reach B's, not the
reverse.

**Peguwire already bridges every way in** (0.2.2, `BridgeCommand`, `ComputerBridge`, `BridgeCopy`;
as built, the bridge's own copy is made on Windows only, and hc 0.1.21 or later is needed):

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
  `hc machine add --name <machine name> --via "<bridge copy> bridge <computer>"` on this computer's core
  (`machine.add` through HerdrNet). It lets every terminal (and agent) here drive the other
  computer's terminals, which is more than a viewer needs; the confirmation says so. Beside it,
  *Stop letting them* (`machine.rm`). A joined computer already linked shows as linked.
- **`peguwire link <computer>` / `unlink`** in the §3 command, the same for agents and scripts, so no
  one has to know the bridge copy's path.

What holds, built or not:

- **Who can link:** any computer with a core (Windows, Linux, macOS), to any computer it has joined,
  over whichever way it joined. A phone or a page has no core: it can view, never link.
- **Each direction is its own:** A linking B lets A's terminals reach B's; for B's to reach A's, B
  joins and links A too.
- **Secrets stay in the secret store:** the bridge reads the key or token itself; the command line hc
  keeps and shows (`hc machine ls`) holds only the computer's name.
- **A link lives as long as its way in:** a relay link needs the app running on the other computer, a
  Remote Desktop link an open mstsc session, a gateway link the gateway listening. A dropped link
  comes back by itself (checked 2026-12-14, hc 0.1.21): hc shows it `unreachable` within 3 s and
  redials forever, at once, then about 1, 2, 5, 8, 16 s apart, then every 30 s, and is `connected`
  at the first try after the way in is back. Peguwire adds no redial loop of its own: it shows the
  state, and *Reconnect* calls `machine.connect`, which dials at once.
- **What hc does with a link** (seen live, 2026-12-14, hc 0.1.21, two scratch instances joined over
  SSH on one Windows computer): the link's machine name must be 1-32 of `a-z 0-9 - _ .`, not shaped
  like a terminal id (`t7`), so it is made from the computer's name (`desktop-ab12`), while the
  bridge is still asked for the computer by its own name; hc keeps the via line split into words and
  joined again, its quotes gone, so a link is recognised without them; a refusal comes on stderr; a
  run from another settings file passes it to the bridge (`--settings`). Once linked, the far
  computer's terminals list on this core as `<machine>/t1`.

## 10. Teaching agents: *Teach agents Peguwire*

Amendment, 2026-11-30 (owner: "the skill is on its own *Teach agents Peguwire* option").

`peguwire --skill` reaches an agent only once the agent knows to run it. Most agents in a Herdr
terminal (Claude Code, Codex, Antigravity, Copilot, OpenCode; 22a) load **skills** of their own: a
small file the agent reads when a task fits its description. Peguwire installs one, on request, so
an agent knows Peguwire and Herdr's other machines exist without the person telling it each time.

### 10.1 The option

- **Settings › Agents › *Teach agents Peguwire*, an option of its own**, beside *Set up reporting*
  and independent of it: a person may want the skill without hooks, or hooks without the skill.
  Per computer and per agent, off until chosen, like reporting (D9).
- **Everything goes through that computer's core** (`file.*`), as *Set up reporting* does, so a
  phone or another computer can teach the agents of a computer it views.
- **Shown first, confirmed, undone by *Remove*.** The dialog shows the file and where it goes. The
  undo record is kept beside reporting's, on that computer in Peguwire's folder.
- **A file written whole**, as *Set up reporting* writes OpenCode's plugin: its opening lines say Peguwire wrote it
  and that *Remove* deletes it; *Remove* deletes it only if it still says so. An edited skill is
  left alone, and the row says it was changed.
- **Its name is frozen once published**: the skill is `peguwire`, in the folder of that name, so
  *Remove* and an update find it.

### 10.2 What it writes, and where

One small file per agent. It says what Peguwire and Herdr Core are, when to use them, the handful
of commands an agent needs most, and to run `peguwire --skill` and `hc --skill` for the rest. **The
manual is never copied**: it ships in the binary and matches its version. The file carries the
version that wrote it; when a newer Peguwire would write different text, the row offers *Update*
(through the same show-and-confirm).

The text comes from the binary too: `peguwire --skill --as <agent>` prints that agent's file, so
the app writes what the reporter on that computer would print, and a test checks each adapter's
output.

Built (`SetupKinds`, the `Skill:` of each row; `AgentSkill.Agents`). The first six since 2026-11-30;
the rest added 2026-12-24 from each agent's own documentation, read through a web search, and on the
Linux test machine: a skill with a secret of its own put in each folder, and the agent asked for it.

| Agent | Skill location | Notes |
|---|---|---|
| Claude Code | `<CLAUDE_CONFIG_DIR or ~/.claude>/skills/peguwire/SKILL.md` | front matter `name`, `description` |
| Codex | `<CODEX_HOME or ~/.codex>/skills/peguwire/SKILL.md` | |
| Copilot CLI | `<COPILOT_HOME or ~/.copilot>/skills/peguwire/SKILL.md` | |
| OpenCode | `<config>/opencode/skills/peguwire/SKILL.md` | |
| Gemini CLI | `~/.gemini/skills/peguwire/SKILL.md` | |
| Antigravity (`agy`) | `~/.gemini/config/skills/peguwire/SKILL.md` | apart from Gemini CLI's |
| Kilo CLI | `~/.kilo/skills/peguwire/SKILL.md` | not its settings folder (`<config>/kilo`); seen read live. Some third-party tables say `~/.kilocode/skills/` (older) |
| Qwen Code | `~/.qwen/skills/peguwire/SKILL.md` | read at start, so a running session needs a restart. Not seen live: its free OpenRouter models answered 404 |
| Droid | `~/.factory/skills/peguwire/SKILL.md` | not seen live: its sign-in on the test machine had expired |
| Kimi Code | `~/.kimi-code/skills/peguwire/SKILL.md` | its folder as setup knows it (`$KIMI_CODE_HOME` is not read); seen read live |
| Mistral Vibe | `~/.vibe/skills/peguwire/SKILL.md` | not seen live: sign-in expired |
| Cursor CLI | `~/.cursor/skills/peguwire/SKILL.md` | not seen live: sign-in expired. Its forum reports the CLI finds fewer skills than the editor |
| Kiro CLI | `~/.kiro/skills/peguwire/SKILL.md` | seen read live, with no listing in an agent's JSON |
| Pi | `~/.pi/agent/skills/peguwire/SKILL.md` | seen read live |
| Junie | `~/.junie/skills/peguwire/SKILL.md` | seen read live |
| Goose | `<config>/goose/skills/peguwire/SKILL.md` | its docs recommend the shared `~/.agents/skills/`; its own folder is seen read live |
| OpenHands CLI | `~/.openhands/skills/peguwire/SKILL.md` | seen live in its system prompt's skill list (its model gave no answer) |
| Hermes Agent | `~/.hermes/skills/peguwire/SKILL.md` | seen live in `hermes skills list`. The agent may change or delete any skill there, ours included: a changed one is no longer Peguwire's (left alone) |
| Cline | `~/.cline/skills/peguwire/SKILL.md` | not seen live: no credit on its free account. Shared by the editor, the CLI and the SDK |

Not taught: **Reasonix** keeps a skill as one file of its own format (`~/.reasonix/skills/<name>.md`)
and also reads `~/.claude/skills/`, so it learns from Claude Code's skill once that is taught;
**Grok Build**, whose maker documents no skills folder (community guides say `.grok/skills/` in a
project, and it reads `.claude/` too).

**Each agent's own folder, never `~/.agents/skills/`**: that folder is shared (Kilo, Goose, Kiro, Pi
and Kimi read it), so one file there would teach several agents at once and be removed from under
the others. **Agents that also read `~/.claude/skills/`** (Cursor, Goose, Reasonix, Grok) see Claude
Code's skill as well as their own once both are taught: the same name and the same text, which each
agent settles its own way.

An agent with no skills of its own is not offered the option. Writing into an instructions file
(`AGENTS.md`, `CLAUDE.md`, `GEMINI.md`) is left out: those are the person's, often in a repository,
and a skill is loaded only when it fits, where an instructions file is read on every turn.

**The file holds nothing of the person's**: no computer names, paths, addresses or tokens. It reads
the same on every computer, and an agent finds the real names with `hc machine ls` and `hc ls`.

### 10.3 What it teaches

1. **Where it is**: `$HC_TERMINAL_ID` is its own address; Peguwire shows every terminal of this core
   and of the computers linked to it, on every device that views them.
2. **Arranging for the person** (§4): `peguwire place`, `name`, `move`, `flag --note`; never ending,
   removing or taking focus.
3. **Talking to a terminal on another computer**: the example the owner asked for. Herdr Core
   addresses another machine's terminal as `<machine>/<terminal>` once that machine is added
   (§9; Peguwire's `bridge` adds a joined computer over any way in). The skill teaches:

   ```sh
   hc machine ls                      # computers this core can reach, and whether connected
   hc ls                              # every terminal, other machines' as desk/t3
   hc send desk/t3 "Run the tests and tell me what fails."
   hc wait desk/t3                    # until it stops working; never sleep or poll
   hc read --lines 60 desk/t3         # what it said
   peguwire place desk/t3             # show it beside you, for the person
   ```

   And what it must not do:
   - **Never link a computer itself.** A computer that is not in `hc machine ls` is the person's to
     link (*Let this computer's terminals reach it*, §9.1): linking lets every terminal here drive
     that computer. The command enforces it (§10.5, decided): `peguwire link` run from a terminal
     (`HC_TERMINAL_ID` set) links nothing; it leaves the person a request in `peguwire.asks` (§5)
     naming the computer and the terminal that asked, which every viewer shows with *Link* and
     *Dismiss*. *Link* goes through the same confirmation as the option in *Get access*. The skill
     says this, so the agent tells the person what it asked for and waits.
   - **Never `force` a send**, never answer a question another agent's program asks the person
     (CLAUDE.md, "never force a send").
   - **A reply needs a way back.** Each direction is its own (§9): the far agent's `hc send` reaches
     this terminal only if its computer has linked this one. Without that, the asking agent waits and
     reads, as above. Whether a reverse send (`<hc from="…">`) crosses a `--via` link with no link
     the other way is **[V] to check** before the text says so.
4. **When it fails**: a machine shown disconnected (`hc machine ls`) is a way in that is down (an
   mstsc closed, the far app stopped for a relay); the agent says so to the person rather than
   retrying in a loop.

### 10.4 Rules it keeps

- Everything in §6, and ADR-0009: the skill teaches no end, remove or kill.
- Inserting and writing only through the core, shown first, undone byte for byte (D9).
- Never logs the file's text or the agent's settings: paths, agents and outcomes only.

### 10.5 Open questions (owner)

1. ~~**Should `peguwire link` refuse when run from a terminal?**~~ Decided (owner, 2026-11-30):
   **yes.** It links nothing and leaves the person a request instead (§10.3): the skill's advice
   becomes a rule.
2. ~~**Teach `hc` too?**~~ Decided (owner, 2026-11-30): **only the cross-machine part.** The file
   points at `hc --skill` for everything else, since Herdr Core owns it.
3. ~~**All agents at once, or one row per agent?**~~ Decided (owner, 2026-11-30): **both.** One row
   per agent found on that computer, with its state (*not taught*, *taught* with the version,
   *changed by you*) and its own *Teach*, *Update* or *Remove*; above them, *Teach all*, which teaches
   every agent not yet taught under one confirmation listing every file it will write. A row changed
   by the person is left out of *Teach all*.

## 11. Peguwire's tools in an agent's MCP settings

Added 2026-12-24 (D104; owner: "Yes, shown and confirmed first"). `peguwire mcp` (Â§7, built 2026-12-14)
served the verbs as MCP tools, but the person had to add it to each agent by hand (`claude mcp add`).
Settings â€º Agents now adds it, as *Set up reporting* changes an agent's settings: shown and confirmed
first, inserted only, and taken out byte for byte by *Remove*. **Claude Code first**: its row has a
third line, *Peguwire's tools (MCP)*, with *Addâ€¦* or *Remove*. Other agents later, each with its own
file and shape (`SetupKind.Mcp`).

- **Where:** Claude Code's user-wide servers are `mcpServers` in `~/.claude.json`
  (`$CLAUDE_CONFIG_DIR/.claude.json` when set), the file `claude mcp add --scope user` writes. Not its
  `settings.json`, which holds no servers, nor a project's `.mcp.json`, which is the project's.
- **What:** one server, `peguwire` (name frozen once published): `"type": "stdio"`, the `peguwire`
  program copied into Peguwire's folder on that computer, `"args": ["mcp"]`, `"env": {}`, the shape
  `claude mcp add` gives. It goes first in `mcpServers`, or a `mcpServers` holding only it goes first
  in the file.
- **Why it survives:** Claude Code rewrites `~/.claude.json` whole, at every start, as
  `JSON.stringify(â€¦, null, 2)`. The server is written exactly as that would write it, so a rewrite keeps
  it byte for byte and keeps key order, and *Remove* still finds it. Seen on the Linux test machine
  (2026-12-24): the block, inserted by a script, was read by `claude mcp get` and stayed as written
  through `claude mcp add`/`remove` of another server and a start that added keys after it. Tested
  against a rewrite in the same format (`AgentMcpTests`).
- **Claude writing while the change is shown:** the edit is anchored on the text around the
  insertion, not the whole file, so a start of Claude Code meanwhile is kept. If that start made a
  server list of its own, adding would leave two: the insertion is taken out again and the person is
  told the file changed.
- **Refused:** no `~/.claude.json` yet (Claude Code makes it on its first start, and would rewrite one
  Peguwire made); a `peguwire` server Peguwire did not add (*added by you*, left alone); a
  `mcpServers` that is not an object. A server changed since it was added (*changed by you*) is not
  removed.
- **Record:** `setup/<agent>.mcp.json` in Peguwire's folder on that computer (name frozen), as
  reporting's record; the program is copied, and refreshed, as for reporting.
