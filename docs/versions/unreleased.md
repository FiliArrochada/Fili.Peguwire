# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Pasture Valley alpha.** Desktop playtesters can opt in to one map with machine barns, fenced
  workspace paddocks, grass tiles, river crossings, and a shortcut to the longest-waiting
  reachable agent. A disconnected farm keeps its last-known reports under fog, without offering
  to open those terminals. Each farm has optional yard decorations and can display a dated
  memento from a verified public GitHub Actions tag run.
- **Pasture research demo.** The debug desktop profile compares a map-side inspector, a separate
  Workbench, and a searchable terminal list against the same disposable sessions. Long request
  evidence is labeled as a development sample; responses still happen in the terminal.
- **Pasture cutaway.** An opt-in desktop layout shows each machine as a house under its name
  and status, and each workspace as a named hut with a fenced yard
  that starts and ends at the hut, a sprite river whose bridge names the connection, with labeled question
  and permission markers and previews attached to the selected sheep. Disconnected farms stay
  visible under fog and offer a Reconnect action. With the companion on, its shepherd stands beside
  this computer's house and opens or closes the companion's panel. The cutaway demo starts with the sidebar
  collapsed to give the map more room.

### Improved

- **Settings says when your phone blocks Peguwire's notifications.** If notifications are on in
  Peguwire but turned off in Android, Settings now says none will show and opens Android's
  notification settings for Peguwire, where you turn them back on.
- **The phone keeps a small log too.** As on the desktop: warnings and how pairing and connections
  went, for a week, never what your terminals show. *Copy diagnostics* in Settings copies its last
  lines to paste where you ask for help, and *Detailed log* records more while something goes wrong.
- **Peguwire says when terminals disappear without it removing them.** If two or more terminals
  leave the list within a few seconds and Peguwire did not remove them, a notice names them and
  says Peguwire did not do it, so a click on one terminal is not mistaken for the cause. The log
  now always records every terminal Peguwire ends or removes, and every one that goes without it,
  so a report of vanished terminals can show where they went.

### Fixed

- **Start again brings a Copilot back to its session.** Starting an ended Copilot terminal again
  resumed nothing and opened a new session; it now continues the session it was in, as a Claude
  already did, once Copilot's reporting is set up in Settings › Agents.

## Before you update
