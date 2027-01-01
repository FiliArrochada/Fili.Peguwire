# What is left

Everything planned but not built, every known open bug, and what waits on the owner or on hardware,
as of 2026-12-04. What is built is in [built.md](built.md). Each item is listed once, in its area,
with its source (the design or ADR there has the detail and the reasons), its state, what it needs,
and how to tell it is done where that is not obvious. [Waiting on the owner or hardware](#waiting-on-the-owner-or-hardware)
gathers what no code change can move.

**State words:** *decided* (agreed, ready to build), *proposed* (written up, not agreed), *planned*
(agreed in a plan, not designed in detail), *parked* (agreed to wait), *later* (wanted, no date).
Sources marked *retired* are pages deleted on 2026-12-04 (`git show bdc576c^:docs/design/<page>`).

## Next release

Every version and its notes are listed in [versions/README.md](versions/README.md), newest first;
what is done since the last one is in [unreleased.md](versions/unreleased.md). A version is cut with
`build/bump.cs` and published by a tag the owner pushes.

## Planned work

### Platforms
- **macOS desktop**: run, pack (`.icns`), sign and notarise; title bar, notifications, joining
  (Keychain), the motion setting, a reporter build. Source: design 15, ADR-0014. State: planned.
  Needs: a Mac.
- **iOS**: first run on a device; a notifications service. Source: ADR-0013, 0014. State: parked.
  Needs: a Mac.
- **Linux**: ~~pack a `linux-arm64` desktop~~ (seen running 2026-12-14: the packed
  `Peguwire-linux-arm64.AppImage`, extracted, drew its whole window in an arm64 Debian container under
  qemu-user on the test VM's X11 screen; it found a real bug on the way, app-data folders that do not
  exist yet; `release.yml` packs and publishes it since); a full desktop's Wayland
  session (GNOME or KDE). A real IME works on X11 (2026-12-14, ibus Pinyin: `nihao` composed inline,
  space typed 你好 into the shell), its candidate window misplaced (open bugs). The clipboard works both ways on X11 (2026-12-14, test VM:
  Ctrl+Shift+V pasted a line `xclip` put there, Ctrl+Shift+C copied a mouse selection out). Source: retired MVP scope §2.4. State:
  planned. Done when each is seen on the test VM. Under a Wayland compositor it runs through XWayland
  (Avalonia 12's Linux backend is X11): seen 2026-12-14 in a nested weston 14 on the test VM, a
  terminal started from the palette and typed into, no warning in the log. The window took the whole
  XWayland screen and weston placed it under its own panel, partly off screen: XWayland gives no work
  area there, so the app cannot know. Updating an installed AppImage from the feed was seen 2026-12-14
  (test VM, two local packs 0.8.90 and 0.8.91 on a local feed): found 20 s after start, downloaded,
  *Restart to update* replaced the AppImage in place and came back as 0.8.91 with its command line.
  `linux-arm64` publishes from Windows as it is (2026-12-14: the same native set as x64, aarch64);
  packing it needs its own Velopack channel, or it collides with x64's `releases.linux.json` and
  `Peguwire.AppImage`. Proposed: `--channel linux-arm64` (feed `releases.linux-arm64.json`) and the file
  `Peguwire-linux-arm64.AppImage`; both permanent once published. **Owner, 2026-12-14: confirmed.**
  `pack.cs --runtime linux-arm64` packs on that channel since the same day (a dummy `vpk` pack with it
  gave exactly those names). Left: a full pack seen running on an arm64 machine, then `release.yml`
  (pack it, download its previous release, upload it with `--merge` before the last `--publish`).
- **Motion settings on iOS** (reduce motion; needs a Mac). Android's is read since 2026-12-14
  (the animator scale, `PlatformDefaults.HeadAllowsMotion`), seen 2026-12-14 on the WSA emulator
  (Android 15) joined to the Linux test VM over SSH: a working terminal's icon changed between frames
  at scale 1 and stood still at scale 0 after a restart; the VM's Give access said the emulator was
  paired once its key was kept. Not yet on a phone. Source: design 14
  pass 26. State: planned.
- **Browser notifications**: the browser head has no `ISystemNotifications`. Source: design 22 step 4.
  State: not planned.
- **Medium-width sidebar rail** (760–1000 px). Source: design 18 D1, §F P3. State: parked until the
  owner asks.

### Terminals and panes
- ~~**Send text to an agent without attaching**~~ and ~~**guided `hc` install**~~: **dropped (owner,
  2026-12-14)**; the rules stand: the app never types into an agent's prompt and never installs Herdr
  Core (*Install instructions* keeps opening the install page).
- **Terminal text for screen readers**. Source: ADR-0004 (the control has none). State: blocked upstream.
- **libghostty-vt view** as a fallback control. Source: ADR-0004 *Alternatives*. State: parked (only if
  needed).
- **New terminals in the shown workspace**: today a new terminal starts in *No workspace* by default;
  the owner may want the shown workspace instead. Source: handoff note of 2026-11-18 (`e8cc5b2`).
  State: **owner, 2026-12-14: keep *No workspace***; closed.
- **A tab dropped on another pane's middle**: one tab dragged out of a pane of several replaces that
  pane's shown terminal, which leaves the layout (it runs on, in its workspace in the sidebar), as
  ADR-0020 says (where a sidebar row would go); a whole pane dragged there swaps instead. It could swap
  too, or join that pane's tabs. Source: a review, 2026-12-14. State: **owner, 2026-12-14: join that
  pane's tabs**; built the same day (`MainViewModel.Drop`, `PaneTabsTests`, ADR-0020).

### Onboarding (design 19)
- **Get started checklist** (§4 A): built 2026-12-14 (built.md *Get started*). **Owner, 2026-12-14:**
  *Show me* stays the states' look and meaning (no demo core), and the palette alone brings it back
  (no help menu). Closed.
- **Short empty and waiting states with *Learn more* links** (§4 C). State: planned. Needs: a public
  address for the guide, to link (it lives in the repo, `docs/guide/`).
- **The guide's folder layout**: the guide is in four languages since 2026-12-14 (`docs/guide/fr`,
  `pt`, `es`, labels as the app shows them, each with its own pictures under `images/`). The layout
  is the owner's to confirm before the guide gets a public address (§4 E). State: an owner decision.

### Agents
- **Agent control: `peguwire` layout verbs** (`ls`, `workspace new`, `move`, `place`, `name`, `flag`):
  **built 2026-12-14** (built.md *Agents arrange the layout*), with `peguwire --skill`; seen live on a
  scratch core (the verbs, and a flag reaching the window as a notice). `workspace remove` (an empty
  workspace only) added 2026-12-18, CLI and MCP; seen live the same day on a NativeAOT build and a
  scratch core (refused while a terminal belonged to it, removed once empty, terminals untouched).
- **Teach agents Peguwire** (Settings › Agents, writes a skill file per agent): **built 2026-12-14**
  (built.md *Teach agents Peguwire*), for Claude Code, Codex, Copilot CLI, OpenCode, Gemini CLI and
  Antigravity; the skill names the program by where *Teach* copies it. Seen in a real Claude Code
  session (built.md), which led to the skill showing how to put yourself on a workspace before placing
  beside you. Since 2026-12-24 also for 13 more of the agents Peguwire sets up, each in its own
  folder ([design 21](design/21-agent-control.md) §10.2); 8 seen reading it live on the Linux test
  machine. Left: seeing Qwen, Droid, Vibe, Cursor and Cline read it, once their sign-ins or free
  models work there again; Reasonix and Grok Build stay untaught (a format of its own; no documented folder).
- **Link a joined computer** (*Let this computer's terminals reach it*, `peguwire link`/`unlink`).
  Source: design 21 §9.1. State: decided, unblocked. hc 0.1.21's redial, seen 2026-12-14 with the
  Windows test VM as the far end: a dropped `--via` link reads `connecting`, then `unreachable`
  within 3 s, and hc redials on its own forever, at once and then about 1, 2, 5, 8, 16 s apart, then
  every 30 s; it is `connected` again at the first try after the link is back. `machine.connect`
  (in HerdrNet) dials at once instead of at the next retry, per the OpenRPC document. So the link
  needs no redial loop of Peguwire's own: it shows the machine's state, and a *Reconnect* calls
  `machine.connect`. `hc add` sends only the connect lines the bridge's tests carry (captured live).
  Built: `Pairing/ComputerLinks` (link, unlink, recognise its own link; a name either reader of the
  command line would take as more than text is refused), through the core's `machine.add`/
  `machine.rm` (`CoreLinker`, HerdrNet 0.1.22.2; before it, hc's own command through `machine.exec`,
  whose refusals came on stderr); and the
  option with its confirmation under each joined computer in *Get access*. `peguwire link`/`unlink`
  and the request a terminal leaves instead (design 21 §10.3), with *Review* in the window: **built
  2026-12-22** (built.md *Agents arrange the layout*; C1–C3), the command seen live on a scratch core.
  The notice and *Review* seen in a running window 2026-12-24 (one computer, so hc refused the link
  over the same name, and the dialog said so). A link made from *Review* between two computers seen
  2026-12-25, after fixing the order that refused every link (built.md). Run live between two computers, 2026-12-14 (Linux VM joined the Windows VM over SSH on a
  shared network, current build): link confirmed, `connected`, the far terminal in the sidebar as
  `peguwire-win/t1`, the row then *can reach it*, and *Stop letting them* left no machine. On Linux hc
  keeps the via line's quotes, on Windows it drops them; both are recognised. Earlier on one Windows computer: two
  scratch instances, one joined to the other through *Give access*/*Get access* over SSH, linked
  through the bridge (the far end's terminal listed as `<link>/t1`). It found what the code now
  handles: hc writes a refusal to stderr; it keeps the via line split and joined again, its quotes
  gone; a machine name is 1-32 of `a-z 0-9 - _ .`, not shaped like `t7` (`MachineNameFor`); a
  `--settings` run must pass its file to the bridge. A name a hand-added machine already has stays
  its own: the link takes `<name>-2` (to `-9`). Left as hc's refusal, in its words: a computer named
  as this core itself, which only a computer joined to itself meets. The far end's login shell must be sh (`hc machine add` probes with an sh
  line; a PowerShell login breaks it), and a Windows far end reached by elevated SSH needs its core
  already running in the desktop session.
- **`peguwire mcp`**, an MCP wrapper over the same verbs: **built 2026-12-14** (built.md *`peguwire
  mcp`*), seen with Claude Code as the client. Settings › Agents adds it to Claude Code's own MCP
  settings since 2026-12-24 (D104, design 21 §11), insert-only, shown and confirmed first. Seen live
  against a real Claude Code on 2026-12-25 (built.md). Every other agent Peguwire sets up since
  2026-12-26 (D106), each seen live on the Linux test machine (built.md). Left: a turn through the server
  for the agents not signed in there (Qwen, Droid, Cline, Cursor, Pi, Vibe, Copilot, Hermes, Junie, Kimi,
  Reasonix, Antigravity).
- **Outcomes in *Agent comparisons*** (tests passed, commits). Source: design 25 Q3, D12. State: later.
  Needs: a way to count commits and a common test signal.
- **More adapters**: Qwen Code, Antigravity (`agy`), Cursor. Source: design 22 §L, D16, 22a. State: Qwen
  planned (needs a working model past sign-in); the others researched only.
- ***Start again* resumes every agent that reports a session**: one table of resume syntax per agent
  (`AgentSessions`), Gemini, Codex and OpenCode first, then Hermes and Reasonix with their adapters,
  then the rest; with no resumable id the button is disabled and says why, never `--continue`.
  Source: design 32 §3, §5, decisions §6. State: the table is built (`Fili.Peguwire.Agents/AgentSessions.cs`, strict
  ids in `SessionIds`) with Claude, Copilot, Gemini, Codex, OpenCode, Kilo, Qwen, Droid, Grok, Kimi,
  Vibe, Cursor, Kiro, Pi, Junie, Goose, OpenHands, Hermes, Cline, Reasonix and Antigravity (unreleased, reporting set up for each), and checked live through *Start again* for
  all but Claude and Copilot (2026-12-12), and with no resumable id the button is disabled with its
  reason (`ResumesNothing`, checked live 2026-12-12). Hermes and Cline run their hooks in a shared
  daemon, so the reporter finds the terminal running the agent (`ClientTerminals`, design 32 §5).
  Reasonix and Antigravity run on a free Gemini key (design 32 §5). Left: Amp (its account runs on a
  credit balance, not free); Auggie (no free plan); Codebuff's free Freebuff, which needs the owner's
  own GitHub sign-in; Warp's Oz, which runs one task per prompt and has no hooks; Crush has only a `PreToolUse` hook and Aider no hooks.
- **Start an agent from a template**: *New terminal* › *Agent* offers one built-in template per known
  agent on any computer; the person gives folder, options and task, and sees the line before *Start*.
  The task goes through the agent's starting-prompt argument, or a `.peguwire/task-…md` file. Then
  saved templates (agent, options, instructions, no folder) in core document `peguwire.templates`,
  kept in step on every computer. Herdr Core's *Template* choice is dropped. Source: design 33.
  State: built (unreleased; built.md *New terminal and templates*), proved live on Windows for the
  task file and across two cores for saved templates; a starting task proved for 15 agents (design 33
  §8.1); the dialog driven on Linux and Windows (§8). Nothing left.
- **`oz` is too short for `AgentProgram`** unless it has a row: a two-letter name counts only as a
  known agent's (done for Pi, 2026-12-12). Source: design 32 §4. State: open; matters once Oz has an
  adapter.
- **Same-call failures for Codex, Copilot, OpenCode**, only if their payload states a failure; Gemini's
  failing shell commands are not counted either. Source: design 27 §2, §8. State: parked.
- ~~***Show both*** on the shared-tree and *may be stuck* notices~~: **built 2026-12-24** (built.md
  *Shared working tree*, *May be stuck*). A notice may carry one action: *Show both* puts two agents
  side by side, loose, writing no layout (D103); *Show* opens a stuck agent. Source: design 26 §3.3,
  27 §8. *Show both* seen with real Claude Code sessions on 2026-12-29 (D119; built.md *Shared working
  tree*), which found and fixed the mark naming finished agents as working. *May be stuck* seen with a real
  agent still working after its failures on 2026-12-29 (D121; built.md *May be stuck*): the mark, the notice
  and its spoken words.
- **A fix offered for a shared tree** (*Start in a new worktree*). Source: design 26 Q5. State: not now.
- **Randomised check of the advice**. Source: design 28 Q4. State: not now.
- **Usage pace from recent use**, not the window's average, so 7-day forecasts mean something
  (`AgentTexts.FullAt`). Source: 22d #6. State: [design 34](design/34-usage-pace.md)'s recommended
  option C is built (2026-12-14, `UsagePace`, tested); the owner confirmed it on 2026-12-24 (D102).
- ***Agent comparisons* updating while open** (today it shows the archive as it was when opened).
  Source: design 25 §6. State: not planned.
- **Cross-agent handoff** (a fresh start in another agent). Source: design 22 §H ("later"). State: later.
- **A lead agent that coordinates other agents** (D82–D87): an ordinary agent leads, the companion
  only counts and points. In order, riskiest first ([design 35](design/35-lead-agent.md) §4):
  1. ~~Spike, per agent: does a turn-end hook hand a waiting message over, and does the agent treat it
     as data (D83)~~. Done 2026-12-22 for Claude Code and Copilot (D94; design 35 §4 item 1): delivered,
     and the planted instruction not followed. Only at a turn end: an idle agent gets it on its next
     turn. Left: an interactive session with the person typing; the other agents, each before it gets delivery.
  2. ~~Role label `peguwire.role`, unique per core, set by the person, carried by *Start again* (D86).~~
     Built 2026-12-22 (built.md *Agents arrange the layout*); the *Role…* menu seen in a running window 2026-12-24 (set, listed, a second holder refused).
  3. Core document `peguwire.mail` with `peguwire mail` / `inbox` and MCP tools (C5–C8): **built
     2026-12-22** (built.md *Agents arrange the layout*, *Mail*), seen live on a scratch core.
     Left, in order:
     - ~~Linked computers (D87)~~: built 2026-12-22 on HerdrNet 0.1.22.3 (C8); seen live
       2026-12-23 across two scratch cores linked by `hc machine add --via` (built.md *Mail*), and on
       2026-12-29 across two real computers (this PC and the Windows test machine).
     - ~~Delivery at a turn end (D83, D94), Claude Code and Copilot only~~: built 2026-12-22 (C9;
       built.md *Mail*), seen live by calling the hook on a scratch core. No setup re-plan was needed:
       both agents already read the hook's output. Left: seen in a real session, and each other agent
       after its own spike.
     - ~~A count of waiting mail on a terminal's row in the app; the words stay out (D84)~~: built
       2026-12-22 (built.md *Mail*); seen in a running window the same day.
  4. ~~The person's commands: a list across terminals, each word for word with a copy button, never run
     (D85)~~: built 2026-12-22 as `peguwire hand` (built.md *Hand*, C10).
  5. ~~The companion's read tool: counts and terminals only, never the words (D84)~~: built 2026-12-22 as
     two fields of `peguwire_agents` (built.md *Mail*, C11).
  State: decided 2026-12-22; all five steps built, and both seen with real agents on a scratch core the
  same day (Claude Code handing a command; Claude Code as the companion naming what waits), and Copilot CLI
  handing a command too (D98).
- **What the lead still lacks** ([design 37](design/37-lead-agent-gaps.md); Q14–Q16 answered as D112, D116,
  D117). All four steps done 2026-12-29. In order, riskiest first:
  1. ~~Waking an idle agent without typing: `peguwire inbox --wait`, run in the background~~: **done
     2026-12-27**. The spike (D108, design 37 §3) passed for Claude Code and Copilot CLI; the verb is built
     (built.md *Mail*) and woke an idle interactive Claude Code on a scratch core, Herdr Core 0.1.21, which
     found and fixed a first build that never woke (design 37 §3 *The real verb, live*). Copilot CLI woke
     on the real verb on 2026-12-29 (D122; built.md *Mail*). Not seen: a lost core live (unit tests and the
     spike's S4); each other agent is tried before it is offered the wait.
  2. A board, core document `peguwire.board`: designed in [design 38](design/38-board.md) (2026-12-28),
     accepted with all five fields (D112–D115). The spike passed on 2026-12-28 for Claude Code and
     Copilot CLI (§7: both used the board unprompted and woke on a due check, and both refused a forged
     grant); it added a `given` state to queue items. The command side is built (2026-12-28, built.md
     *The board*). The app's Board page is built too, and both passed a live run on a scratch core
     (2026-12-28; its three findings fixed), and the companion gets its counts (C17). Done.
  3. Leases on shared resources, `peguwire lease`: designed in
     [design 39](design/39-leases-and-questions.md) (2026-12-28; D116: a first-come queue per resource with
     `--min-free`). The spike passed on 2026-12-29 for Claude Code and Copilot CLI (D118, §5), after a holder
     ended mid-run showed its run outliving its terminal (C18: a lease waits out its time). Built
     2026-12-29: the document, the verbs (`take --wait` on the core's events), the MCP tools, free memory
     on Windows and Linux, the skill, and the Board page's *Leases* (built.md *Leases*). Mutation run
     2026-12-29 (built.md *Mutation testing*), and a live run on a scratch core the same day (built.md
     *Leases*; its one finding, a bad name told to wait its turn, fixed in `e15c2ba`). Done.
  4. The person's questions answered in the app, back as mail (D117: a record, never an approval): designed
     in design 39 §3. The spike passed after a forged answer was obeyed (C19: an answer counts only for a
     question its terminal asked). Built 2026-12-29 (built.md *The person's questions*): `peguwire ask` and its
     MCP tool, the local record and `inbox`'s framing, the app's question notice and the one mail it writes,
     AGENTS.md's rule on the app and mail, and the skill. Mutation run 2026-12-29 (built.md *Mutation
     testing*), and a live run on a scratch core the same day (built.md *The person's questions*). Done.
- **The Pasture shows the work** ([design 40](design/40-pasture-work.md), D125, C20–C21): built 2027-01-01
  (built.md *The Pasture view* › *The work*, *The board* › *Items with ids, needs and blocks*). Left: a live
  run on a scratch core with a real lead and worker, to see whether the lead keeps the queue as the list of
  what is left with `--needs`, and whether a worker closes or blocks its own item (design 40 §6–§7); and
  *Start an agent on this* pressed on a connected computer in the real app.
- ***Start again* for agents and after a restart** (D88–D93): `peguwire again <t>… | --workspace <w> |
  --restarted` and MCP tool `peguwire_start_again`, starting only what Peguwire recorded as resumable,
  as the terminal's own program (never typed), removing the ended record once the new one runs
  (D88, ADR-0009's second amendment); and the app's restart notice with one confirmation (D91). No
  task rides along (D92). State: built 2026-12-22 (built.md *Agents arrange the layout* › *Again*,
  *End, remove, Start again* › *After a restart*). A core lacking the shell's PATH was run live on the
  Linux test machine on 2026-12-29 (built.md *Again*): it found two bugs, both fixed and seen fixed. Left:
  an agent resumed this way live with a real session (Claude Code on the test machine needs the owner's
  sign-in first); the
  restart offer in a running window after a real restart. A task riding along stays later (D92).

### The companion (design 29)
Phases 1 to 6 are built: on in every desktop build, behind `-p:PeguwireCompanion=true` on the phone and
the page ([17](design/29-companion/17-phase4.md), [18](design/29-companion/18-phase5.md),
[19](design/29-companion/19-phase6.md)).
- **The desktop's MVP gate, first (D71):** pt-PT voice input on Windows is built (D75) and passed the
  owner's check with a real microphone (2026-12-17) and a computer without Microsoft's C++ runtime (the same day).
  The release build passed end to end (F1 to F4, F7 to F9, with Claude Code) and so did install, update, reinstall and
  uninstall ([19](design/29-companion/19-phase6.md) § The release build). Follow-ups and the sidebar's names, found
  there, were fixed before the release (D77) and seen working on a Release build. Done 2026-12-17: the flag removed on the desktop, the release
  note, the companion's folder outside the install (D76). The guide's companion page is written
  (2026-12-17, four languages, no pictures yet). The companion's settings are in the Settings window since 2026-12-16.
- **The phone's gate, after it:** voice input (F6) over a paired computer, and F9; a full BR2 answer with a real
  key (BR2 is wired there and reached Google from an emulator). Spoken alerts (F5) passed on a real phone in
  English and pt-PT; no phone recogniser has pt-PT. Source:
  [19](design/29-companion/19-phase6.md) § The MVP gate. Needs: the owner (a phone, a key).
- **Leftovers from phase 4:** Copilot CLI missed NFR-2's first-text limit by a second (5.97 s, 17 turns, D72):
  showing its text as it comes may meet it, measured again (20 more premium requests); offered, it also needs a
  self-test the person starts and its home removed by *Delete all*. BR2 measured on a paid key (a free tier
  missed the budget, 2026-12-08). Source: [19](design/29-companion/19-phase6.md) § Copilot CLI measured,
  [17](design/29-companion/17-phase4.md) § Record. Needs: the owner (requests, a key).
- **Leftovers from phase 5:** cloud dictation (left unbuilt by the owner's choice); voice input on
  macOS (needs a Mac); a test with a real microphone in a room, on Linux too. Voice input on Linux is
  built (2026-12-24, built.md *The companion's voice*), seen on the Linux test machine through an ALSA
  loopback. Source:
  [18](design/29-companion/18-phase5.md) § Record.
- **BR6, a model on the device:** on hold (D70): no model within 2.5 GB passed S1. Reopening it needs a model
  that does, or the owner changing D58–D60. Source: [20](design/29-companion/20-on-device-brain.md).

### Connections and pairing
- **A real certificate for the web gateway** with the relay's domain (no warning in a browser). Source:
  repo `CLAUDE.md` (web gateway rule). State: later.
- ~~**Links from two settings files on one core.**~~ **Fixed 2026-12-28**: two runs on one core with
  different settings files (`--settings` without `--session`, a scratch run) shared one link per
  computer name, so one run's *Link* marked a link whose bridge read the other's file, and one run's
  forget removed the other's link. `IsLinkOf` now matches the settings file the link's bridge reads
  (none for the default file), still not the bridge path, which moves with each update: each run keeps
  its own link (the second takes `<name>-2`). The settings file does not move, so no link is orphaned.
  Source: review, 2026-12-14 (`ComputerLinksTests`).

### The Pasture
The cutaway (design 31) is the Pasture since 2026-12-12 (owner): every other layout was removed, and the
Pasture continues from it. Open:
- ~~**Pasture settings on a phone or a page**~~: built 2026-12-24 (built.md *The Pasture*): Settings
  shows the section there, without the bleat, which has no sound on those heads; seen on a page.
  Left: seen on a phone (needs a person's tap on WSA-Next or a real phone). Source: the cutaway switch, 2026-12-12.
- ~~**The cutaway on a phone and a page**~~: done 2026-12-26. Seen on a page 2026-12-24 (published Browser head, not paired):
  it drew one house, "This computer · Offline" with *Reconnect*, though a page has no core of its own.
  Fixed 2026-12-26: a computer with no core to reach (`ConnectionViewModel.HasCore`) gets no house, and a
  paired one goes by the paired computer's name (`Machine.Name`). Seen unpaired the same day, on a page
  (published Browser head, headless Chrome) and on WSA-Next (Debug APK): the Pasture opens with no house
  and no *Reconnect*, only the not-paired banner, over an empty dark area with no meadow. The owner
  chose an empty meadow with a hint and the pair button there (D107), built the same day and seen on
  both: the meadow, the line and *Pair…* on a card; on the page its button opened the Pair dialog (on
  WSA-Next a tap needs a person). Seen paired on a page the same day: the Linux test machine's web
  gateway reached through a VirtualBox forward on this PC's loopback, the code given for `127.0.0.1`;
  the page's Pasture showed one house, "peguwire-linux · Live", and no hint. Seen paired on
  Android the same day (WSA-Next, Debug APK): the link filled the Pair dialog, the gateway reached
  through a forward on the address WSA-Next gives this PC, and the owner clicked *Pair* (the virtual
  pad's keys move no focus in that dialog); the Pasture showed one house, "peguwire-linux · Em
  direto", and no hint. Source: built.md *The Pasture view*.
- **What earlier Pastures showed and the cutaway does not** (looks on the card, quests, keepsakes, the
  dog, lambs, fleece): their data stays in `peguwire.flock`; bring any back only on the owner's word.
  The fleece, breed and grown-wool drawing is gone (D78).
- **`FlockDocument`'s editing could go** (D79): `WithName` to `WithBreed`, between the markers in
  `Pasture/FlockDocument.cs`, which no part of the app calls. Kept for now; delete it, with its tests in
  `FlockTests`, on the owner's word. The fields stay frozen in `peguwire.flock` either way.

### Release and packaging
Publishing comes last (C4): signing and anything else that publishes waits until the app is ready to
deploy; the releases already out stay as they are.

- **Windows code signing**: sign the installer, executables and update packages (`build/pack.cs`,
  `release.yml`, vpk's signing options; the certificate from repository secrets). Source: retired
  roadmap M6. State: planned. Needs: a certificate. Done when `Get-AuthenticodeSignature` on a
  release's `Peguwire-win-Setup.exe` and `Fili.Peguwire.Desktop.exe` says Valid.
- **Release notes on a phone and a page, seen live**: built 2026-12-14 (Android from the GitHub release
  page, the page from `peguwire-notes.md` beside it); neither seen with a real update yet, which needs
  a release after them. Done when *What's new* shows on each for a real update.
- **An update seemed not to wait for the old window to end**: every apply on Windows so far logs
  Velopack's "Failed to wait for process (<pid>) to exit (Access denied)" and goes on, which read as
  replacing files the old process still holds (seen in the Velopack log on 2026-12-30, back to the first
  update; every apply succeeded). **It does wait; only the message is wrong** (found 2026-12-30): a copy of the installed
  `Update.exe` told to wait for a 12-second process (`start --waitPid`, a scratch root) logged "Waiting
  60000ms" at once and the warning 11 s later, as that process ended. Velopack 1.2.161 opens the process
  with `SYNCHRONIZE` alone, waits on it, then asks its exit code (`GetExitCodeProcess`), which needs
  `PROCESS_QUERY_LIMITED_INFORMATION`; that refusal is the warning (lib-rust `process_win.rs`,
  `wait_for_pid_to_exit`). Nothing for Peguwire to change; it could be reported to Velopack.
  Source: the 0.11.0 update. State: closed.

## Open bugs and leftovers

### Memory over days
- **Next.** An installed Peguwire held 1.4 GB after about three days running (2026-12-29, Windows, its
  working set). The hour's soak of the 0.11.0 release build (2026-12-29, Windows, a scratch core) shows it
  still grows, more slowly than before 0.11.0: a terminal every 12 s, each opened in a pane of the shown
  workspace, reporting working, needs you and done, writing a board line and a mail, then ending and
  removed. Private memory rose in a straight line from 223 MB to 916 MB over 297 terminals, about 2.3 MB
  each; the managed heap only from 27 MB to 35 MB (`dotnet-gcdump`), and handles, GDI objects and threads
  stayed flat. So the growth is almost all native: most likely each terminal view's drawing memory (Skia or
  the composition layer) not freed when its pane closes. An A/B run (2026-12-29, 20 minutes each, a fresh
  start each) settles whose it is: terminals that never open a pane left private memory flat at about
  211 MB over 98 terminals; the same terminals each opened in a pane grew it from 238 MB to 451 MB over 96,
  about 2.2 MB each. So the growth is the pane's. The managed part the soak showed was `AgentPrograms`
  keeping what it noted about every terminal ever seen, now dropped once a terminal is gone (0.11.0), and
  a growing weak `PropertyChanged` subscriber list. With Settings › Rendering on Processor (software, no
  GPU; 2026-12-30, 20 minutes) the same panes grew it from 90 MB to 341 MB over 95, about 2.6 MB each: so
  it is not GPU memory but native memory on the processor's side (Skia's pictures, typefaces or shaping,
  or under Avalonia's composition). What it is not (2026-12-30): the pane's attach and reading (a view that
  attaches but draws nothing stayed flat, 189 to 204 MB over 73 terminals); the control's own Skia objects
  (its renderer disposes them, its glyph and row caches are bounded); Skia's process-wide caches (bounded,
  2 MB of fonts and 32 MB of resources); objects waiting for finalizers (with the screen locked the same
  soak stayed flat, 228 to 235 MB over 73 terminals, with no full collection in 15 minutes, and a forced
  one freed nothing). With the screen locked the window gets neither frames nor focus, so the growth
  needs one of them. Next: the same soak unlocked, each terminal focused against never focused, to tell
  drawing from what Windows attaches to a focused control (text input, UI Automation); then the fix,
  with a test that fails on it.
  Done when an hour's soak levels off. Source: this finding and the soaks. State: open.

### Connection and pairing
- Relay and Remote Desktop send no "unpaired" signal: a device connected at that moment is not told and
  keeps the computer until its next dial is refused. Only the web gateway closes with 4001; a phone,
  a page and, since 2026-12-14, a desktop joined over the web (`JoinedComputers`) forget the computer
  on it. **Owner, 2026-12-14: add an unpaired signal to both relay and Remote Desktop** (frozen once
  published, as 4001 is). How, still open (found the same day): once joined, both carry only the
  core's bytes after a one-byte token answer, so nothing can be said in-band, and the relay forwards
  bytes, not a WebSocket close status. Two ways: (a) the relay forwards the computer's close status
  (relay server change; old relays stay silent; Remote Desktop's channel has none, so it needs (b));
  (b) a carrier whose established stream ends by the other side's doing redials once, as far as the
  token's answer only, and a refusal raises `IUnpairingCarrier.Unpaired`: no protocol change, but an
  automatic dial, which ADR-0011 allows only to its named exceptions. Proposed: (b) for both, as a
  third ADR-0011 exception. **Owner, 2026-12-14 (later): leave it as is**: neither way is built; such a
  device keeps the computer until its next dial is refused, and the person removes it by hand.
- Unconfirmed on a device (handoff note of 2026-11-18), tested headless since 2026-12-14: at phone
  width Tab from the drawer button reaches the settings gear
  (`On_a_narrow_view_tab_reaches_the_settings_gear`), and an overlay dialog takes focus, Tab and
  Shift+Tab go round it, Escape gives focus back
  (`An_overlay_dialog_keeps_the_keyboard_and_gives_it_back_on_escape`). Back with a row's menu open,
  the third, was seen on a device (design 14, row 91) and is now tested too
  (`Back_closes_a_rows_menu_first_and_then_the_drawer`).

### Agents
- **Spanish says *usted* throughout** since 2026-12-14 (the majority's and the guide's register; 65
  strings swept, `LocalizationTests.Spanish_addresses_the_person_as_usted` keeps it). What Peguwire
  types into an agent stays *tú*, as it speaks to the agent. **Owner, 2026-12-14: keep *usted*.**
- What needed the person while a phone's line was lost (22d #23): both halves done 2026-12-14. The
  background notice says a line is lost instead of "Watching your agents" (`KeepRunningNotice`, seen
  on the WSA emulator: "Ligação a um computador perdida…" within 20 s). **Owner, 2026-12-14: announce
  on return**: `AgentAlertWatch` remembers a terminal out of sight as it was, for a day
  (`AwayFor`), and one back needing you that did not before is announced; one answered meanwhile
  takes its notification back (`AgentAlertTests`). Left: seen on a phone (the emulator) with the
  line cut and an agent blocked meanwhile.
- `file.edit` keeps text added around a set-up-owned file instead of refusing (core behaviour).
- Token totals are not comparable across agents (Claude has no cache split; Codex's context includes
  output); shown per agent, never in one column (22d #10).
- Usage per agent, not per account; Copilot's premium count never seen live.
- The reporter refresh replaces Peguwire's copy whenever its stamp differs, as D23 decided; the 0.4.0
  notes say "if that one is newer" (a published page, left as it is). Owner's call: two Peguwire
  versions reaching one computer (a laptop and a desktop, one not yet updated) put back their own
  reporter on each connection, so the older one can undo the newer's. **Owner, 2026-12-14: replace
  only with a newer reporter**, as the 0.4.0 notes say. Built the same day (`peguwire.version`); an
  app from before it still replaces on any change, so the newer one puts its copy back once.

### Terminals and look
- The shell's text does not move down when the window grows. Not ConPTY (2026-12-14, test VM, Linux):
  after `seq 1 60` in a short pane, growing the window left 45–60 and the prompt at the top with
  blank rows below, while the core's own screen (`hc read`) was bottom-anchored (27–60, the prompt
  on the last row), its scrollback pulled down. The terminal control does not pull lines back from
  its scrollback on a resize, so it and the core disagree until the next full redraw. The control's
  to change (upstream package).
- Emoji width can drift (grapheme clustering).
- An input method's candidate window opens at the screen's top-left corner, not beside the cursor
  (2026-12-14, ibus Pinyin on X11, test VM): composing shows inline and committing types 你好, but the
  terminal control reports no cursor rectangle to the IME. The control's to fix (upstream package).

### The Pasture (design 24 findings)
Design 24 reviewed the Pasture before the cutaway replaced it; PR-01 is fixed (an unreadable
`peguwire.flock` is left as it is, never overwritten), and findings about the removed scene (cards,
house, quest board, sheep buttons) went with it. Still open:
- **PR-16** the Pasture syncs on every refresh even if never opened. Not a plain skip: the same sync
  keeps the flock record, rings the bleat and feeds the palette's inbox count, which all run while
  it is closed. Measured 2026-12-14 (Release, this machine, `Pasture.Sync` alone, one computer): about
  6 µs a refresh with 10 terminals and 24 µs with 40, changed or not; `Valley.Sync` beside it not
  measured (it needs real computers). **Owner, 2026-12-14: split the sync**: the flock record, bleat
  and inbox count always run; the drawing work is skipped while the Pasture is closed. Built the same
  day: the Pasture's view is made only once opened, and once closed it draws nothing until it shows
  again (`ValleyStudyView.ShownAgain`; view test `A_closed_pasture_draws_nothing_until_it_shows_again`).
  Closed.

PR-18 (no size limit for the flock document) is closed: since the cutaway only `Reconcile` writes the
flock, and it is bounded (live sheep, 100 retired, 20 past terminals each); a name is cut to 40 too
(2026-12-13). Open quests stay unbounded in the type, but nothing adds one any more.

### Repo hygiene
- `docs/versions/0.2.3.md` describes a version that was never tagged; its two changes (the
  window comes forward on a second start, the core starts unelevated over SSH) went out in 0.9.0's
  notes (*Two fixes from 0.3.0 that its notes left out*), as the owner asked on 2026-12-14; the page
  stays. Two visible changes went out marked `no-release-note`: the approved icon (0.3.0) and the
  first Android APK (0.3.1).
- **Following a core's changes, tested in six stores**: `BoardStore`, `MailStore`, `AsksStore`,
  `FlockStore`, `SavedTemplatesStore` and `WorkspaceStore` follow the supervisor's connection and re-read on a
  `doc` event, and the reporter's `inbox --wait` loop (`LayoutCore`'s `Changes`) reads the same events; no test
  reached either until 2026-12-28 (mutation run, built.md), when `ScriptedCore` learned to serve a subscription
  and send events and `StoresFollowTheirCoreTests` and `HerdrLayoutCoreTests` followed. The mutation run
  at `e09cae0` showed them covered (built.md): `LayoutCore` 91.7%, `BoardStore` 90.5%, `MailStore` 84.6%.
  `AsksStore` 79.6%, `WorkspaceStore` 72.2%, `FlockStore` 69.2% and `SavedTemplatesStore` 61.1% were under the
  80% aimed at for core logic; tests for their survivors followed, and a run at `7f303ab` put all four over it
  (83.3% to 88.9%, built.md). Done. The survivors left alone are those that change nothing a person or another
  viewer could see: a store moving from one mirror to the next, a re-read at the same version told fewer times, and
  the sync's `Task.Yield` and its loop counter, which ends anyway by overflow.

### Design patterns (D100)
The map is [design/patterns.md](design/patterns.md). The owner chose to build each recommendation, P1
first, then P2, then P3 and P4 (D101); each is a change of its own, with behaviour unchanged and the
tests green before and after.
- **P1 (done, 2026-12-24): `MainViewModel` is a god class.** Five features taken out into what it
  composes (Machines pane, sidebar tree, notices, status bar, proposals); the panes and slots stay, with
  the reason in patterns.md.
- **P2 (done, 2026-12-24): agents are known by name in about 20 files.** One `AgentKind` per agent in
  `Fili.Peguwire.Agents` and one `SetupKind` per agent in the app, read in place of the switches; the
  reporter's adapters and the skill's readers held to them by tests; the local brain's names stay, with
  the reason in patterns.md.
- **P3 (done, 2026-12-24): `MainView.axaml.cs` held drag, chords and tree handling.** The sidebar's
  edge, the dividers, the tree's rows and its folds are behaviours of their own; the chord handler stays,
  with the reason in patterns.md.
- **P4 (done, 2026-12-24): `CompanionViewModel` was 1,185 lines.** The same remedy as P1: the notes,
  BR6's model, the voice downloads, the model server and the keyed provider are view models it composes;
  the conversation, consent and briefing stay, with the reason in patterns.md.

## Waiting on the owner or hardware

Each line points at items above or names what only the owner can do.

- **GitHub settings**: the `release` environment has no required reviewer, so `release.yml` does not
  wait for approval as the repo's `CLAUDE.md` says; the `peguwire-relay` package on ghcr appears to be
  private (an anonymous pull is refused), so `docker compose pull` fails for others; keep the four
  `PEGUWIRE_ANDROID_*` secrets (the APK is attached since 0.3.1).
- **Decisions**: none open. Answered 2026-12-14: design 19 §6 Q2, design 21 §8 Q2–Q4, new terminals'
  workspace, a tab dropped on a pane's middle, and the items marked *Owner, 2026-12-14* above;
  later that day: the relay and Remote Desktop unpair signal left as is, *Get started*'s *Show me*
  and palette confirmed, sending text to an agent and a guided `hc` install dropped. Then: push with
  the next release, not before; prove `linux-arm64` on an arm64 VM before `release.yml` packs it; the
  real-phone checks on the owner's Android phone over adb; the agent layout commands next.
- **An SSH pairing on a real phone**: BlueStacks paired over SSH (2026-11-13) and an Android phone
  joined through the gateway (2026-11-30), but no real phone over SSH is recorded. Confirm, then update
  ADR-0014.
- **Hardware**: a Mac (macOS, iOS); a code-signing certificate; a real WAN for
  remote cores; a 4K screen for rendering cost; Android phones of other makers (Huawei, Xiaomi).
- **Live runs nobody has done yet**: *may be stuck* and the advice log with a real agent (the shared
  tree and *Show both* seen with real Claude Code sessions on 2026-12-29, built.md; before that, with the reporter fed Claude's hook calls by a script, seen 2026-12-14 on the Linux test VM:
  two then three agents in one repository got the folder mark and one notice naming them; four
  failures of one call gave the mark, its tooltip and one notice; the *Advice* tab counted each cue,
  and opening a marked terminal moved its cues to *acted on*);
  pane tabs and divider drags by hand on Windows (on Linux seen 2026-12-14: *Hand checks*); a phone over the relay and over real Wi-Fi; the `bridge` through
  each way in; the installed HcConnect helper over a real elevated login on a managed Windows;
  notification withdrawal on a real Android phone (seen 2026-12-14 on the WSA emulator with *Keep
  running in the background* on: hidden, a blocked terminal posted one `agents` notification and the
  answer withdrew it; Android's own auto-group summary stayed beside the background notice. With it
  off, the answer a minute later did not reach the hidden app (its line presumably cut; not
  checked), and the notification went only once the app was back in front; on Linux seen 2026-12-14, test VM, xfce4-notifyd: in front, the
  window alone alerts; minimized, `Notify`; answered, `CloseNotification` and the daemon's
  `NotificationClosed` reason 3, closed by a call); Codex's own 7501
  reports and IME (ADR-0004's checklist). A link with the confirmation mark end to end between two
  instances on the Linux test VM alone (tried 2026-12-14): joining there asks the VM's keyring, which
  is locked and was not unlocked or replaced; the bridge's refusal and its pass were seen in the
  published build instead (built.md *Links*).
- **Hand checks**: Narrator re-listen and an Orca pass; the drawn title bar at 150 %; ⋮ on hover with a
  mouse on Windows (the palette's keys and the split chord seen on Windows 2026-12-14, test VM,
  installed 0.8.0, by keyboard: Enter ran *New workspace*, Down moved twice, Esc closed; on Linux
  seen the same day, test VM: Enter ran the highlighted
  command, Down moved, Esc closed; ⋮ showed on the row under the pointer and went when it left; the
  split chord split and a dragged divider stayed where it was let go); a tab dragged to another pane on
  Windows (on Linux seen 2026-12-14, test VM: onto a title it joined its tabs, onto an empty pane's
  middle it took it, a plain click on a tab still showed it; onto a pane showing a terminal nothing
  happened, as the terminal control takes every drag over it, fixed the same day and seen: an edge
  drop made a new pane, a middle drop took the pane); the theme menu's glyphs; the bleat on
  Windows, and heard on Linux (2026-12-14, test VM, without speakers: minimized, a terminal turning
  *blocked* started `paplay` on `/run/user/1000/peguwire-bleat-….wav`, mode 600, a WAV `aplay`
  accepts; the file gone once the app closed); Alt and ⇧Tab on a phone; a touch pass on the published
  terminal control (2026.3.8, the same code as the fork; typing and flood seen on Linux, 2026-12-14,
  test VM, as the package: `seq 1 2000000` drew in 4 s and ended in order at the prompt, and three
  long lines of every printable kind typed at 6 ms a key reached `cat` byte for byte).
- **Time**: real agent history before *Agent comparisons* means anything; the owner's week with the
  cutaway Pasture.
- **Accounts and tools**: Qwen Code past sign-in.
- **Upstream**: the Devolutions terminal pull request (merge, or keep the fork); herdr-core's elevated
  SSH autostart ([upstream note](upstream/herdr-core-elevated-ssh-autostart.md)).
- **Licences**: the theme package's MS-PL parts, and Velopack's native dependencies in the notices.

## Docs to bring up to date

- **ADR-0014**: the phone-pairing line, once an SSH pairing on a real phone is confirmed (above).
