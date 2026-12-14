# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **See what is new before you restart to update.** When a new version is ready, *What's new* beside
  *Restart to update* shows its release notes. On Android, *What's new* sits beside *Install update*, and in a browser beside
  *Reload to update*.
- **Three short tips for a first run.** The first time a terminal shows a state, the first time you
  close a pane whose program is running, and, with a keyboard, once there is a terminal to find, a
  few words say what is going on, beside it. Each shows once on this device, at most one a run;
  *Got it* or a click elsewhere puts it away.
- **Let a computer's terminals reach another computer you joined.** In *Pair › Get access*, under a
  computer this one joined, *Let this computer's terminals reach it* lets every terminal here, and the
  agents in them, work with that computer's terminals, once Peguwire has said what that allows.
  *Stop letting them* takes it back.
- **A short *Get started* list for a first run.** Under *No terminal shown*: start a terminal; close
  Peguwire and open it again to find it still there; run an agent and watch its state in the sidebar
  (no agent yet? *Show me* shows how each state looks); and, on a computer, reach your terminals from
  your phone. Each step ticks itself when you do it. *Don't show again* puts it away; *Get started*
  in the command palette brings it back.
- **Drag a tab to another pane.** A pane's tab dragged onto another pane's title joins its tabs, onto
  its middle takes that pane, onto an edge gets a new pane. The pane it left keeps its other tabs.

### Improved

- **Peguwire in Spanish speaks to you the same way everywhere.** Some messages (the companion, voice
  input, starting fresh, a few hints) said *tú* while the rest said *usted*; all now say *usted*.
- **The 7-day usage warning follows how you have used it lately.** "Full ≈" for a weekly window now
  comes from the last day's use, a night and quiet hours included, once Peguwire has been open a day:
  a busy morning after a quiet weekend warns sooner, and a quiet day no longer warns at all.
- **Settings on a phone no longer offers keyboard shortcuts.** They need a keyboard, which a phone
  seldom has; on a computer and in a browser the page is still there.
- **Sheep in the Pasture sit closer together and show the same state icons as the terminal list.**
  Each sheep carries its terminal's state icon on its corner, the same one and colour as in the
  sidebar, instead of a word or a symbol of its own, so each takes far less room in its yard. What it
  is waiting for is still in its tooltip and read out by screen readers. When a sheep leaves, the others move
  up instead of leaving an empty space, and each yard is only as big as its sheep need. A computer with
  a single workspace gives its yard the computer's whole width, so its sheep wrap to a new row later.
- **Sheep in the Pasture show what their agent is doing.** A working agent's sheep grazes; one
  waiting for you paces back and forth; one whose agent is done hops a few times every few seconds.
  They all stay still when motion is turned off.

### Fixed

- **Two fixes from 0.3.0 that its notes left out.** Starting Peguwire while it already runs brings
  its open window forward instead of opening a second app. And on Windows, a phone connecting before
  anyone has logged in starts Herdr Core as you, not as administrator, so the window can still reach
  it; if a core runs as administrator anyway, the window offers *Restart Herdr Core here*.
- **An agent that needed you while a computer was out of reach is announced when it comes back.**
  When a phone (or any device) lost its line to a computer and got it back, an agent that had come to
  need you meanwhile only showed in the sidebar; now it is announced like any other, and one you
  answered elsewhere meanwhile takes its notification back.
- **A closed Pasture no longer redraws in the background.** Once opened and closed again, it kept
  redrawing on every change; it now draws only while it shows, catching up as it comes back.
- **A tab dropped on another pane joins its tabs.** Dragging one tab out of a pane and dropping it in
  the middle of another pane replaced that pane's terminal, which vanished from the layout; now the
  tab joins the pane's tabs and nothing leaves the screen.
- **An older Peguwire no longer undoes a newer one's reporter.** With two computers on different
  versions (one updated first), each put its own reporter back on every computer it reached, so the
  older could take away what the newer one fixed. Now only a newer reporter replaces one, as the 0.4.0
  notes promised.
- **The window fits a small screen.** On a screen shorter than Peguwire's usual window, as on a
  laptop with large text, its bottom (the status bar and *Restart to update*) was off the screen. It
  now opens as large as the screen allows, centred.

- **The theme and language menus show which one is in use.** The chosen item carries a check after its
  name; before, all the items looked the same.

- **A lost connection always says why.** When the error had no words of its own, as a browser's
  can, the notice read "Lost the connection to your computer: ." It now says no reason was given.

- **A computer that unpairs this desktop is forgotten.** A desktop that joined a computer through its
  web address kept it, offering *Reconnect*, after that computer unpaired it; it now forgets it, as a
  phone does.

- **Unlinking a computer never forgets a machine you added yourself.** When the link had already gone
  (removed in another window, say), *Unlink* could remove a machine of the same name that you had
  added to your core; it now leaves it.
- **A forgotten computer no longer leaves its link behind.** Forgetting a computer that this
  computer's terminals could reach, or renaming it in Settings, now stops letting them too, so a
  different computer joined later under the same name is never reachable without being asked first,
  even when this computer's Herdr Core was out of reach at the time. A run that shows only one saved connection no longer offers the link on that other computer's core.

- **On a phone kept running in the background, the notice says when the connection is lost.** It
  said "Watching your agents" even once the phone had lost its computer and was waiting for you to
  reconnect; it now says the connection is lost, and goes back once it is connected again.
- **While the Pasture shows, the window says when an agent comes to need you.** Its notice names the
  terminal and what it is waiting for, as a line a screen reader also reads out, once each time.
- **A terminal dropped on a pane that shows a terminal lands there.** Dropping a tab or a sidebar row
  onto such a pane's middle or edge did nothing; only a pane's title or an empty pane took it. Its
  drop preview also goes away when the drag leaves the panes.
- **On Linux, the Pasture's bleat no longer leaves a file in the shared temporary folder.** Its sound
  is kept in your own folder, readable only by you, and deleted when Peguwire closes.
- **A phone just brought back no longer notifies you of what is already on its screen.** Work
  that waited while the app was away could send a notification as it came back into view.
- **On Android, motion follows the phone.** With *Remove animations* on in Android's accessibility
  settings, Settings › Motion's *As the system says* keeps the state icons still, as on Windows and
  Linux.
- **The font size's arrows speak your language.** A screen reader heard "Increase" and
  "Decrease" in English whatever the language; they are now *Larger* and *Smaller* in yours, with a
  tooltip. The window for finding `hc` is titled in your language too.
- **The connection warning stays readable in a narrow window.** With the sidebar open, its buttons now
  go under its words instead of squeezing them into a sliver.
- **Unpairing a device over SSH can no longer cut your SSH keys file short.** It rewrote the file in
  place, so a write that failed (a full disk) could take every key of the account with it; it now
  writes beside it and swaps it in, keeping its permissions, and leaves your own lines exactly as
  they were. The same holds for a Windows administrator's `administrators_authorized_keys`.
- **Shortcuts say the key you press.** The layout menu, the command palette and tooltips showed a
  split's shortcut as *Shift+Alt+OemPlus*; they now show *Alt+Shift+=*, and the same for the other
  punctuation and number keys.
- **Pairing over SSH names the right port when no SSH server answers.** It said port 22 even when
  your SSH server is set to listen on another one.
- **Give access no longer says Windows Firewall lets SSH in when it does not.** On a network Windows
  counts as public it could say SSH was let in, because a rule Windows makes for one of its own apps
  allows everything to that app; such rules now count only for their app, so it says the firewall
  blocks SSH there, as it does.
- **Give access says a device is paired only once it really is.** When the joining computer could not
  keep the key (on Linux, with the system's keyring locked), it said nothing was paired while the
  computer giving access already said it was. The computer now hears of the device only after its key
  is kept.
- **On a phone, a key that cannot be kept no longer costs the pairing you had.** Pairing again with a
  computer removed its old key before keeping the new one, so when keeping failed the phone was left
  with neither, and no word why. It now says why and keeps the pairing you had.
- **Setting up a relay says when its key cannot be kept.** With the system's keyring locked, *Save*
  in the relay setup did nothing you could see. It now says the key was not kept, and leaves the
  setup as it was.
- **On Linux, a locked keyring no longer holds the window up as it opens.** A computer joined
  through a pairing had its key read as the window listed it, so with the system's keyring locked the
  window waited on the unlock prompt, up to half a minute for each such computer. The key is now read
  only when Peguwire connects to that computer, and if the keyring stayed locked, *Reconnect* reads
  it again once you unlock it, without restarting Peguwire.
- **Unpairing a device right after it arrived no longer leaves "is paired" on screen.** Give access
  kept saying the device was paired after you unpaired it there; it now goes back to the start.

## Before you update
