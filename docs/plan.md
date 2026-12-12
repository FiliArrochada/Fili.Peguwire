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

0.5.0 is cut ([its notes](versions/0.5.0.md)); nothing is unreleased yet. A version is cut with
`build/bump.cs` and published by a tag the owner pushes.

## Planned work

### Release and packaging
- **Windows code signing**: sign the installer, executables and update packages (`build/pack.cs`,
  `release.yml`, vpk's signing options; the certificate from repository secrets). Source: retired
  roadmap M6. State: planned. Needs: a certificate. Done when `Get-AuthenticodeSignature` on a
  release's `Peguwire-win-Setup.exe` and `Fili.Peguwire.Desktop.exe` says Valid.
- **Clean-machine install test**: install a release's `Peguwire-win-Setup.exe` on the Windows test VM
  with nothing installed, then update it from the feed. Source: retired roadmap M6. State: planned.
  Done when it installs, starts, finds or explains `hc`, and updates to the next version.
- **Show release notes in the app**: show a downloaded update's `NotesMarkdown` beside *Restart to
  update* (`VelopackUpdateClient` → `IUpdateClient`, the update line in `MainView`), as Markdown,
  never `NotesHTML`. Source: repo `CLAUDE.md` (release-notes rule). State: implied, not designed.
  Done when a fake update's notes show in a view test.
- **`build/icon.cs` from the approved icon**: make it produce the icon assets every head uses, or
  delete it. Source: commit 577fa93. State: later. Done when running it leaves `git status` clean.
- **Delete `spikes/`** and its README *Layout* row. Source: README *Layout*. State: overdue. Done when
  `git ls-files spikes` is empty and the solution still builds.

### Platforms
- **macOS desktop**: run, pack (`.icns`), sign and notarise; title bar, notifications, joining
  (Keychain), the motion setting, a reporter build. Source: design 15, ADR-0014. State: planned.
  Needs: a Mac.
- **iOS**: first run on a device; a notifications service. Source: ADR-0013, 0014. State: parked.
  Needs: a Mac.
- **Linux**: pack a `linux-arm64` desktop (`pack.cs` runtimes, `release.yml`); run on a Wayland
  session; a real IME and the clipboard by hand; update an installed AppImage from the feed. Source:
  retired MVP scope §2.4. State: planned. Done when each is seen on the test VM.
- **Motion settings on Android and iOS**: read the system's animation setting
  (`PlatformDefaults.SystemAllowsMotion` reads Windows and Linux only). Source: design 14 pass 26.
  State: planned.
- **Browser notifications**: the browser head has no `ISystemNotifications`. Source: design 22 step 4.
  State: not planned.
- **Medium-width sidebar rail** (760–1000 px). Source: design 18 D1, §F P3. State: parked until the
  owner asks.
- **Hide Settings › Shortcuts on touch-only heads**: bind the tab's `IsVisible` to a has-keyboard flag
  (`SettingsView.axaml`, `SettingsViewModel`). Source: design 18 UX-009 (a leftover). Done when a view
  test of a single view shows no *Shortcuts* tab.

### Terminals and panes
- **Drag a single tab to another pane**. Source: ADR-0020. State: decided, later.
- **Send text to an agent without attaching**: a palette entry that picks a terminal and sends a line
  through `terminal.send`, behind a confirmation showing the text (as design 22 D11). Source: retired
  MVP scope (*Should*). State: proposed. Done when a unit test sees one send and no attach.
- **Guided `hc` install** (run the official installer on consent; today *Install instructions* opens
  the install page). Source: ADR-0003. State: proposed.
- **Terminal text for screen readers**. Source: ADR-0004 (the control has none). State: blocked upstream.
- **libghostty-vt view** as a fallback control. Source: ADR-0004 *Alternatives*. State: parked (only if
  needed).
- **New terminals in the shown workspace**: today a new terminal starts in *No workspace* by default;
  the owner may want the shown workspace instead. Source: handoff note of 2026-11-18 (`e8cc5b2`).
  State: an owner decision.

### Onboarding (design 19)
- **Get started checklist** in the empty state, with palette and help entries (§4 A). State: planned.
  Needs: §6 Q2 (checklist step 3).
- **Short empty and waiting states with *Learn more* links** (§4 C). State: planned. Needs: a public
  address for the guide, to link (it lives in the repo, `docs/guide/`).
- **One-time teaching tips**, three at most (§4 D). State: planned.
- **The guide in four languages, with light pictures** (§4 E). State: planned.

### Agents
- **Agent control: `peguwire` layout verbs** (`ls`, `workspace new`, `move`, `place`, `name`, `flag`), so
  an agent can arrange the layout and ask the person to look. Source: design 21 §3–§6, ADR-0023. State:
  proposed. Needs: the owner's answers to design 21 §8 Q2–Q4; an Avalonia-free layout library; core
  document `peguwire.asks`.
- **`peguwire --skill`** and **Teach agents Peguwire** (Settings › Agents, writes a skill file per agent).
  Source: design 21 §3, §10 (§10.5 answered). State: decided in shape. Needs: the verbs first; where an
  agent finds the `peguwire` program (today it reaches a computer only through *Set up reporting*);
  skill folders for Codex, Copilot, OpenCode, Antigravity.
- **Link a joined computer** (*Let this computer's terminals reach it*, `peguwire link`/`unlink`).
  Source: design 21 §9.1. State: decided. Needs: how hc redials a `--via` machine after its link drops.
- **`peguwire mcp`**, an MCP wrapper over the same verbs. Source: design 21 §7. State: later.
- **Outcomes in *Agent comparisons*** (tests passed, commits). Source: design 25 Q3, D12. State: later.
  Needs: a way to count commits and a common test signal.
- **More adapters**: Qwen Code, Antigravity (`agy`), Cursor. Source: design 22 §L, D16, 22a. State: Qwen
  planned (needs a working model past sign-in); the others researched only.
- ***Start again* resumes every agent that reports a session**: one table of resume syntax per agent
  (`AgentSessions`), Gemini, Codex and OpenCode first, then Hermes and Reasonix with their adapters,
  then the rest; with no resumable id the button is disabled and says why, never `--continue`.
  Source: design 32 §3, §5, decisions §6. State: the table is built (`Common/AgentSessions.cs`, strict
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
- ***Show both*** on the shared-tree and *may be stuck* notices (open both terminals side by side). Source:
  design 26 §3.3 (accepted), 27 §8. State: decided, not built: the window's notices carry no buttons.
- **A fix offered for a shared tree** (*Start in a new worktree*). Source: design 26 Q5. State: not now.
- **Randomised check of the advice**. Source: design 28 Q4. State: not now.
- **Usage pace from recent use**, not the window's average, so 7-day forecasts mean something
  (`AgentTexts.FullAt`). Source: 22d #6. State: open. Done when a unit test pins the rule.
- ***Agent comparisons* updating while open** (today it shows the archive as it was when opened).
  Source: design 25 §6. State: not planned.
- **Cross-agent handoff** (a fresh start in another agent). Source: design 22 §H ("later"). State: later.

### The companion (design 29)
Phases 1 to 6 are built behind `--companion` (the desktop) or `-p:PeguwireCompanion=true` (the phone and
the page) in debug builds ([17](design/29-companion/17-phase4.md), [18](design/29-companion/18-phase5.md),
[19](design/29-companion/19-phase6.md)).
- **Before the MVP gate:** the phone's voice on a real phone (D26), per language; a full BR2 answer on a phone
  with a real key (BR2 is wired on the phone and the desktop since 2026-12-08 and reached Google from an
  emulator; Claude Code's 20 timed turns passed the same day). Source:
  [19](design/29-companion/19-phase6.md) § The MVP gate. Needs: the owner (a phone, a key).
- **Leftovers from phase 6:** with the sidebar and the panel open on a 1280-pixel screen, the main view's notice is
  squeezed and cut off; *Elsewhere kept* names agents and providers on heads that offer neither. Source:
  [19](design/29-companion/19-phase6.md) § 6d.
- **Leftovers from phase 4:** Copilot CLI measured over 20 turns (20 premium requests, the owner's to
  spend), then offered through a self-test the person starts, its home under the companion's folder and
  removed by *Delete all*; BR2 measured on a paid key (a free tier missed the budget, 2026-12-08); the
  guide's line to warm a model server before its first turn. Source: [17](design/29-companion/17-phase4.md)
  § Record. Needs: the owner (requests, a key).
- **Leftovers from phase 5:** cloud dictation (left unbuilt by the owner's choice); voice input on
  Linux and macOS; a pt-PT recogniser on Windows; a test with a real microphone in a room. Source:
  [18](design/29-companion/18-phase5.md) § Record.
- **The MVP gate:** the flag removed, *Settings › Companion* in the Settings window, the first release
  note. Needs: the owner.
- **Leftovers from phase 3:** BR5 understands typed words only in the app's language; the stop's
  button is out of reach while a dialog is open (its chord is not). Source: design 29's 09, residual
  risks.

### Connections and pairing
- **A real certificate for the web gateway** with the relay's domain (no warning in a browser). Source:
  repo `CLAUDE.md` (web gateway rule). State: later.

### The Pasture
The fixes from design 24 are listed under [open bugs](#the-pasture-design-24-findings). Beyond them:
- **A legend card** ("What you see"). Source: design 24 PR-12. State: recommended first among the looks.
- **A board service for trackers** (one read at a time, cancel, cache, named failures; PR-08, when
  trackers get their next round) and **labels on the four trackers never run** (PR-09, now).
- **Keepsakes as dated items**, not a score. Source: PR-10.
- **The dog and the shepherd walking** (today the dog sits at once and the shepherd stands). Source:
  design 23 §D, §N, ADR-0024. State: decided, built without it.
- **Weather** (cosmetic, never rain on failure), **wildlife, ear flicks**. Source: design 23 §F, §N,
  ADR-0024. State: decided, not built. Needs: the owner to ask, or drop from ADR-0024.
- **A day's tally**, **sheep journal**, **"also rename the terminal" on the card**, **more accessories
  and the ram** (its sheet is catalogued, unused), **campaigns**, **photo mode**, **shared farms**.
  Source: design 20 §3, 23 §D, §F, §J. State: proposed or later.
- **Gitea keepsakes**. Source: design 23 §Q. State: parked. Needs: someone with `tea`.

## Open bugs and leftovers

### Connection and pairing
- Relay and Remote Desktop send no "unpaired" signal: a device connected at that moment is not told and
  keeps the computer until its next dial is refused. Only the web gateway closes with 4001, and only a
  phone or page acts on it: a desktop joined over the web (`JoinedComputers`) does not forget. (The
  0.1.2 notes say a device forgets; true for phones and pages only.)
- `PairUnavail_NoServer` says "port 22" although the check probes the port in `sshd_config`
  (`English.P.cs`, `SshPairingMethod`).
- `DeviceArrival` has no unit test (only a view-test fake).
- Unconfirmed (handoff note of 2026-11-18): the browser page's "Lost the connection" with an empty
  reason; on a phone, Tab never reaching the settings gear, and the overlay dialog not keeping
  keyboard focus; Back with a row's menu open (design 14, pass 21).

### Agents
- Without `HC_SESSION` the reporter writes to the default core (22d #14).
- A phone kept running in the background that lost its connection shows connected; what needed the person
  meanwhile is not announced on return (22d #23, inferred).
- A look between coming to the front and `WindowActive` may notify while on screen (22d #25, inferred).
- `file.edit` keeps text added around a set-up-owned file instead of refusing (core behaviour).
- Token totals are not comparable across agents (Claude has no cache split; Codex's context includes
  output); shown per agent, never in one column (22d #10).
- Usage per agent, not per account; Copilot's premium count never seen live.
- The reporter refresh replaces Peguwire's copy whenever its stamp differs; the 0.4.0 notes say "if
  that one is newer".

### Terminals and look
- The shell's text does not move down when the window grows (likely ConPTY; unconfirmed).
- Emoji width can drift (grapheme clustering).
- No unit test of `TerminalSession`'s frame kinds or credit after feed.
- Literal sizes left in views: corner radii in `Settings/SettingsView.axaml` (3) and `Shell/MainView.axaml`
  (2, the drop preview), and in views built in code font sizes 12 and 10 and radius 4 (`AboutView.cs`,
  `MainView.axaml.cs`, `PairingDialogs.cs`); *About* names its own monospace font rather than the
  platform's terminal font.
- The *Increase*/*Decrease* arrows of the font-size box may still be English (unconfirmed).

### The Pasture (design 24 findings)
PR-01 is fixed (an unreadable `peguwire.flock` is left as it is, never overwritten); the other 28
findings stand. The ones most worth doing first:
- **PR-02** needs-you is never said in the window's notice while the Pasture shows.
- **PR-03** a needs-you sheep can be scrolled out of sight.
- **PR-04** sheep buttons are 24 px, not 48 px on touch.
- **PR-05** the house and quest cards never take keyboard focus.
- **PR-06** Escape or Back with a card open leaves the Pasture instead of closing the card.
- **PR-15/16** the Pasture keeps ticking while hidden, and syncs on every refresh even if never opened.
- **PR-18** no size budget for the flock document.
- **PR-19** the Linux bleat writes a predictable file in shared `/tmp` and never deletes it.

The rest (PR-07 … PR-29: metaphors, score-like keepsakes, structure, translations, High Contrast wash,
focus on switching in) are in [design 24](design/24-pasture-review.md).

### Repo hygiene
- `src/Fili.Peguwire.Ssh/` is an untracked leftover holding only `obj/` (safe to delete locally).
- `docs/versions/0.2.3.md` describes a version that was never tagged; its two changes (the window
  comes forward on a second start, the core starts unelevated over SSH) appear in no published notes.
  Two visible changes went out marked `no-release-note`: the approved icon (0.3.0) and the first
  Android APK (0.3.1).

## Waiting on the owner or hardware

Each line points at items above or names what only the owner can do.

- **GitHub settings**: the `release` environment has no required reviewer, so `release.yml` does not
  wait for approval as the repo's `CLAUDE.md` says; the `peguwire-relay` package on ghcr appears to be
  private (an anonymous pull is refused), so `docker compose pull` fails for others; keep the four
  `PEGUWIRE_ANDROID_*` secrets (the APK is attached since 0.3.1).
- **Decisions**: design 21 §8 Q2–Q4 (agent control); design 19 §6 Q2 (checklist step 3; Q1 and
  Q4 answered 2026-11-21, Q3 settled by *Away from home*); new terminals in the shown
  workspace; design 24 PR-13 (whether quests, names and looks may live only in the Pasture).
- **An SSH pairing on a real phone**: BlueStacks paired over SSH (2026-11-13) and an Android phone
  joined through the gateway (2026-11-30), but no real phone over SSH is recorded. Confirm, then update
  ADR-0014.
- **Hardware**: a Mac (macOS, iOS); a code-signing certificate; a clean Windows machine; a real WAN for
  remote cores; a 4K screen for rendering cost; Android phones of other makers (Huawei, Xiaomi).
- **Live runs nobody has done yet**: the shared tree, *may be stuck* and the advice log end to end;
  pane tabs and divider drags by hand; a phone over the relay and over real Wi-Fi; the `bridge` through
  each way in; the installed HcConnect helper over a real elevated login on a managed Windows; the
  self-update's locked-folder refusal; notification withdrawal on Linux and Android; Codex's own 7501
  reports and IME (ADR-0004's checklist).
- **Hand checks**: Narrator re-listen and an Orca pass; the drawn title bar at 150 %; the palette's keys;
  ⋮ on hover with a mouse; the theme menu's glyphs; *System* theme following the OS; the bleat on
  Windows and Linux; Alt and ⇧Tab on a phone; one typing, flood and touch pass on the published
  terminal control (2026.3.8, the same code as the fork, but never run by hand as a package).
- **Time**: real agent history before *Agent comparisons* means anything; the owner's week with the
  Pasture (design 24 *Questions*), which decides PR-07 and PR-20; a five-second newcomer test for PR-11.
- **Accounts and tools**: Qwen Code past sign-in; `glab`, `tea`, `jira`, `az` with real accounts.
- **Upstream**: the Devolutions terminal pull request (merge, or keep the fork); herdr-core's elevated
  SSH autostart ([upstream note](upstream/herdr-core-elevated-ssh-autostart.md)).
- **Licences**: the theme package's MS-PL parts, and Velopack's native dependencies in the notices.

## Docs to bring up to date

- **Guide pictures** date from 2026-11-26, before 0.4.0: `pair-give-dark.png` lacks the address note
  and buttons. No picture yet of Settings › Agents, *Agent details*, *Agent comparisons* or the
  Pasture; all are dark only.
- **ADR-0014**: the phone-pairing line, once an SSH pairing on a real phone is confirmed (above).
