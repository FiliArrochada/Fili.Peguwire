# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **See how full an agent's context is, and how much of its usage limits are left.** When an agent's
  own hooks report to Peguwire, its row in *Agents* shows a thin bar for its context. The pane header
  shows the same share, with how many times the conversation was compacted, and a click opens
  everything it reported: model, tokens, cost and usage limits with their reset times. When an agent
  reports its account's 5-hour and 7-day limits, a line at the foot of *Agents* shows them. Nothing
  appears for an agent that doesn't report, and nothing is read from its screen.
- **Set up reporting in Settings › Agents.** For Claude Code, Codex, Gemini CLI, OpenCode and Copilot
  CLI, on this computer and on every computer you've added, Peguwire adds the hooks that report to
  its settings. It shows you the exact change first and keeps a copy of the file, and *Remove* puts
  the file back exactly as it was. Your own Claude status line keeps working as before. Start the
  agent again afterwards; Codex asks you to accept its new hooks the first time.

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
