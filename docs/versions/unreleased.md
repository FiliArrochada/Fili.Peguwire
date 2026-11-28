# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

### Improved

- **Start again tidies up after itself.** Once the new terminal is running, the ended one it replaces
  leaves the list, so you no longer have to remove it by hand. If the new one fails to start, or
  Peguwire never learnt what ran in it, the ended one stays so its last screen can tell you.

### Fixed

- **Start again resumes the right Claude conversation.** A Claude sitting idle used to be recorded
  without its conversation, so starting its terminal again opened a new conversation. Peguwire now
  reads the conversation from the file Claude keeps while it runs, and looks again at idle agents on
  this computer every half minute.

## Before you update
