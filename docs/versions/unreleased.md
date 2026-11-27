# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Herdr Core can reach a paired computer through Peguwire.** `hc machine add --name desk --via
  "…\PeguwireBridge\current\Fili.Peguwire.Desktop.exe bridge desk"`, with the full path of your
  local app data in place of `…`, adds a computer this desktop paired with, by
  whichever way it was paired (SSH, the web gateway, a relay or Remote Desktop), so `hc read desk/t3`,
  `hc send desk/t3 …` and `hc run --on desk …` work there, and agents here can talk to agents there.
  Only Herdr Core's connection goes through: `hc machine update` cannot copy hc over this way. The
  window lists such a computer's terminals once, under that computer, and under this one only while
  that computer is not connected here. That path is a copy of Peguwire kept for the bridge, made
  when Peguwire starts and kept up to date, so a connected machine never stops Peguwire from updating. Needs
  Herdr Core 0.1.21 or later on this computer, on Windows.

### Improved

- **The sidebar's line parts computers.** With several computers, a line now separates each computer
  from the one before, and no longer sits above a computer's terminals in no workspace, where it made
  them look like the next computer's.

- **Remote Desktop says when it needs opening again.** A computer paired through Remote Desktop
  could not be reached while the Remote Desktop window to it had been open since before pairing, as
  only a new window loads Peguwire's plug-in, and Peguwire said to open one, though one was open. It
  now says that window started too early: close Remote Desktop and open it again.

### Fixed

## Before you update
