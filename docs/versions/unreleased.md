# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Agents can arrange your workspaces and ask you to look.** An agent in a Herdr Core terminal can
  run `peguwire ls`, `workspace new`, `move`, `place` and `name` to sort terminals into workspaces and
  panes, and `peguwire flag` to ask you to look at one: it shows as unread, with a notice (and the
  agent's short note) in every Peguwire viewing that computer, until you show or dismiss it. Nothing
  an agent does this way ends a program, types into a terminal or takes your focus. `peguwire --skill`
  is the manual agents read.
- **Teach agents Peguwire.** Settings › Agents can now give Claude Code, Codex, Copilot CLI, OpenCode,
  Gemini CLI and Antigravity a small skill file, so they know Peguwire exists and how to arrange it
  for you, and how to talk to agents on your other computers. Each file is shown before it is written,
  *Teach all…* does every agent at once, and *Remove* deletes it again. A skill you have changed is
  left alone. An agent you have taught finds Peguwire on its own: asked to show another terminal
  beside it, it makes the workspace and arranges both.
- **Peguwire's layout commands as MCP tools.** `peguwire mcp` serves the same commands as tools for
  an agent that prefers them, for example `claude mcp add peguwire -- <path to peguwire> mcp`.
- **Linux on ARM.** Each release now has a `Peguwire-linux-arm64.AppImage` for 64-bit ARM computers,
  on its own update channel, so it updates itself as the x64 one does.

### Improved

- **The Pasture's fences meet at their corners.** A yard's fence now turns its corners as one piece,
  with no rail sticking out past the corner post and no gap between the sides and the rails.
- **A farm's workspaces stand together.** In the Pasture, a computer's workspaces now sit side by
  side with a small gap, instead of each taking half the farm's width, and every workspace on one
  computer has the same hut (windowed on this computer, timber on another), whatever its place in
  the list.

### Fixed

- **Settings are kept on a Linux account that has never had a settings folder.** On a new account or
  in a container without `~/.config`, Peguwire said it could not save the settings and forgot every
  change when it closed; it now makes the folder.

## Before you update
