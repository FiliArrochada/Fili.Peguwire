# What is left

Everything planned but not built, every known open bug, and what waits on the owner or on hardware,
as of 2026-12-04. What is built is in [built.md](built.md). Each item names its source; the design or
ADR there has the detail and the reasons.

**State words:** *decided* (agreed, ready to build), *proposed* (written up, not agreed), *planned*
(agreed in a plan, not designed in detail), *parked* (agreed to wait), *later* (wanted, no date).

## Next release

`master` holds what [unreleased.md](versions/unreleased.md) lists: the Agents window, the shared
working tree, *may be stuck* with *Update…*, and the advice log. The next version is likely 0.5.0
(new features). Cutting it is `build/bump.cs` and a tag pushed by the owner.

## Planned work

### Release and packaging
- **Windows code signing**: sign the installer and updates. Source: roadmap M6. State:
  planned. Needs: a certificate.
- **Clean-machine install test**: install `Peguwire-win-Setup.exe` on a fresh Windows. Source: roadmap
  M6. State: planned. Needs: a clean VM run.
- **Show release notes in the app**: the notes are packed into each update (`NotesMarkdown`) but nothing
  shows them. Source: repo `CLAUDE.md` (release-notes rule). State: implied, not designed.
- **`build/icon.cs` from the approved icon**: it still makes only the old placeholder; the approved icon
  is placed by hand. Source: commit 577fa93. State: not planned.
- **Delete `spikes/`**: Source: README *Layout* ("before the first release"). State: overdue.

### Platforms
- **macOS desktop**: run, pack (`.icns`), sign and notarise; title bar, notifications, joining
  (Keychain), the motion setting, a reporter build. Source: roadmap M7, design 15, ADR-0014. State:
  planned. Needs: a Mac.
- **iOS**: first run on a device; a notifications service. Source: ADR-0013, 0014. State: parked. Needs: a Mac.
- **Linux gaps**: Wayland, a real IME, the clipboard, updating an AppImage, aarch64. Source: roadmap M7.
  State: planned. Needs: test runs.
- **Motion settings on Android and iOS**. Source: design 14 pass 26. State: planned.
- **Medium-width sidebar rail** (760–1000 px). Source: design 18 D1, §F P3. State: parked until the
  owner asks.
- **Hide Settings › Shortcuts on touch-only heads**. Source: design 18 UX-009. State: proposed.

### Terminals and panes
- **Drag a single tab to another pane**. Source: ADR-0020. State: decided, later.
- **Send text to an agent without attaching** (palette). Source: the MVP scope's *Should* list. State: proposed.
- **Guided `hc` install** (run the official installer on consent). Source: ADR-0003. State: proposed.
- **Terminal text for screen readers**. Source: milestone M9. State: blocked (the control has none).
- **libghostty-vt view** as a fallback control. Source: ADR-0004, roadmap. State: parked (only if needed).

### Onboarding (design 19)
- **Get started checklist** in the empty state, with palette and help entries (§4 A). State: planned.
  Needs: the owner's answer to §6 question 2.
- **Short empty and waiting states with *Learn more* links** (§4 C). State: planned. Needs: a public
  address for the guide.
- **One-time teaching tips**, three at most (§4 D). State: planned.
- **The guide in four languages, with light pictures** (§4 E). State: planned.

### Agents
- **Agent control: `peguwire` layout verbs** (`ls`, `workspace new`, `move`, `place`, `name`, `flag`), so
  an agent can arrange the layout and ask the person to look. Source: design 21 §3–§6, ADR-0023. State:
  proposed. Needs: the owner's answers to design 21 §8 Q2–Q4; an Avalonia-free layout library; core
  document `peguwire.asks`.
- **`peguwire --skill`** and **Teach agents Peguwire** (Settings › Agents, writes a skill file per agent).
  Source: design 21 §3, §10. State: decided in shape. Needs: the verbs first; where an agent finds the
  `peguwire` program (today it reaches a computer only through *Set up reporting*); skill folders for
  Codex, Copilot, OpenCode, Antigravity.
- **Link a joined computer** (*Let this computer's terminals reach it*, `peguwire link`/`unlink`).
  Source: design 21 §9.1. State: decided. Needs: how hc redials a `--via` machine after its link drops.
- **`peguwire mcp`**, an MCP wrapper over the same verbs. Source: design 21 §7. State: later.
- **Outcomes in the Agents window** (tests passed, commits). Source: design 25 Q3, D12. State: later.
  Needs: a way to count commits and a common test signal.
- **More adapters**: Qwen Code (past sign-in), Antigravity (`agy`), Cursor. Source: design 22 §L, D16,
  22a. State: Qwen planned; the others researched only.
- **Same-call failures for Codex, Copilot, OpenCode**, only if their payload states a failure. Source:
  design 27 §8. State: parked.
- **A fix offered for a shared tree** (*Start in a new worktree*). Source: design 26 Q5. State: not now.
- **Randomised check of the advice**. Source: design 28 Q4. State: not now.
- **Better fresh cue and forecast**: by folder or model, idle time past the cache lifetime, a better
  7-day pace. Source: 22d #5, #6. State: open.

### The Pasture
- **The design 24 fixes** (listed below under open bugs). State: recommended, each small and testable.
- **A legend card** ("What you see"). Source: design 24 PR-12. State: recommended first among the looks.
- **A board service for trackers** (one read at a time, cancel, cache, named failures) and labels on the
  four trackers never run. Source: PR-08, PR-09.
- **Keepsakes as dated items**, not a score. Source: PR-10.
- **Weather** (cosmetic, never rain on failure), **wildlife, ear flicks**. Source: design 23 §F, §N,
  ADR-0024. State: decided, not built. Needs: the owner to ask, or drop from ADR-0024.
- **A day's tally**, **sheep journal**, **"also rename the terminal" on the card**, **more accessories
  and the ram**, **campaigns**, **photo mode**, **shared farms**. Source: design 20 §3, 23 §D, §F, §J.
  State: proposed or later.
- **Gitea keepsakes**. Source: design 23 §Q. State: parked. Needs: someone with `tea`.

## Open bugs and leftovers

### Pairing and connection
- Relay and Remote Desktop send no "unpaired" signal: a device connected at that moment is not told and
  keeps the computer until its next dial is refused. Only the web gateway closes with 4001, and only a
  phone or page acts on it: a desktop joined over the web (`JoinedComputers`) does not forget.
- `PairUnavail_NoServer` says "port 22" although the check probes the port in `sshd_config`.
- `DeviceArrival` has no unit test (only a view-test fake).
- Unconfirmed: the browser page's "Lost the connection" with an empty reason; on a phone, Tab never
  reaching the settings gear.
- A chosen `hc` is checked by name and existence only.

### Agents
- Without `HC_SESSION` the reporter writes to the default core (22d #14).
- A phone kept running in the background that lost its connection shows connected; what needed the person
  meanwhile is not announced on return (22d #23, inferred).
- A look between coming to the front and `WindowActive` may notify while on screen (22d #25, inferred).
- `file.edit` keeps text added around a set-up-owned file instead of refusing (core behaviour).
- Usage per agent, not per account; Copilot's premium count never seen live.

### Terminals and look
- The shell's text does not move down when the window grows (likely ConPTY; unconfirmed).
- Emoji width can drift (grapheme clustering).
- No unit test of `TerminalSession`'s frame kinds or credit after feed.
- Two literal corner radii left in views.
- The *Increase*/*Decrease* arrows of the font-size box may still be English.

### The Pasture (design 24 findings)
No Pasture code has changed since the review, so all 29 findings stand. The ones most worth doing first:
- **PR-01** an unreadable `peguwire.flock` is overwritten with an empty one (`FlockStore`).
- **PR-02** needs-you is never said in the window's notice while the Pasture shows.
- **PR-03** a needs-you sheep can be scrolled out of sight.
- **PR-04** sheep buttons are 24 px, not 48 px on touch.
- **PR-05** the house and quest cards never take keyboard focus.
- **PR-06** Escape or Back with a card open leaves the Pasture instead of closing the card.
- **PR-15/16** the Pasture keeps ticking while hidden, and syncs on every refresh even if never opened.
- **PR-18** no size budget for the flock document.
- **PR-19** the Linux bleat writes a predictable file in shared `/tmp` and never deletes it.

The rest (PR-07 … PR-29: metaphors, legend, score-like keepsakes, structure, translations, High Contrast
wash, focus on switching in) are in [design 24](design/24-pasture-review.md).

### Repo hygiene
- `src/Fili.Peguwire.Ssh/` is an untracked leftover holding only `obj/` (safe to delete locally).
- `docs/versions/0.2.3.md` describes a version that was never tagged.

## Needs the owner or hardware

- **A real phone pairing confirmed**: ADR-0014 and design 17 still say "not checked yet", while the
  0.3.0 notes and later work used an Android phone. Confirm, then update both.
- **A Mac**: macOS desktop, iOS, macOS notifications and reporter, the macOS motion setting.
- **A code-signing certificate** and **a clean Windows machine**.
- **Android release secrets** (`PEGUWIRE_ANDROID_*`) present for each release, so the APK is attached.
- **ghcr**: the `peguwire-relay` package set Public, or `docker compose pull` fails for others.
- **Hand checks**: Narrator re-listen and an Orca pass; the drawn title bar at 150 %; the palette's keys;
  ⋮ on hover with a mouse; the theme menu's glyphs; *System* theme following the OS; the bleat on Windows
  and Linux; a real IME; Alt and ⇧Tab on a phone.
- **Live end-to-end runs** of the shared tree, *may be stuck* and the advice log.
- **Real agent history** to build up before the Agents window's numbers mean anything.
- **The owner's week with the Pasture** (design 24 *Questions*), which decides PR-07, PR-11, PR-20 and
  PR-13 (whether quests, names and looks may live only in the Pasture).
- **Design 21 §8 Q2–Q4** (agent control) and **design 19 §6 Q2** (checklist step 3).
- **Qwen Code** past sign-in (a working model).
- **Trackers** `glab`, `tea`, `jira`, `az` with real accounts.
- **Android** freezers of other makers (Huawei, Xiaomi); notification cancel on Android and Linux.
- **The installed HcConnect helper** over a real elevated login on a managed Windows.
- **Upstream**: the Devolutions terminal pull request (merge, or keep the fork); herdr-core's elevated
  SSH autostart ([upstream note](upstream/herdr-core-elevated-ssh-autostart.md)).
- **The theme package's MS-PL parts** and Velopack's native dependencies in the notices.
- **A public address for the guide**, for *Learn more* links.

## Docs to bring up to date

These need writing, not a status line, so they are left for their own change:
- **Guide 03 (agents)** says nothing of *Set up reporting*, context and limits, notifications, *Start
  fresh*, the Agents window, *may be stuck*, the shared tree or the Pasture.
- **Guide 05 and 09** lack the 0.4.0 pairing check, the network and firewall notes, *Restart Herdr Core
  here*, the log and *Copy diagnostics*, and "pair again" after 0.4.1. Their pictures predate 0.4.0.
- **Design 20** describes several things the Pasture does differently (48 px targets, needs-you never
  scrolled away, a click opens the terminal, its file table). Its open points are the PR findings above.