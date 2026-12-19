# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Agents can remove a workspace they no longer need.** `peguwire workspace remove <workspace>` (and
  the `peguwire_workspace_remove` tool in `peguwire mcp`) takes a workspace out of the layout once it
  is empty, so a finished agent's workspace no longer stays behind for you to close by hand. It is
  refused while any terminal still belongs to the workspace, a finished one included, and it never
  ends or removes a terminal.

### Improved

- **A step that fails in the background now says so.** If a shortcut, a drop or a divider move
  fails, Peguwire shows the error instead of doing nothing or closing; the log records it too.
- **Every computer in the sidebar reconnects with the same button.** A machine your core added now
  has the same small reconnect icon as your other computers, with *Reconnect* as its tooltip, in
  place of a *Reconnect* word button.

### Fixed

- **A layout saved by a newer Peguwire is no longer wiped.** If a newer version stored your workspaces
  in a shape this one cannot read, it now leaves them alone instead of starting empty and saving over
  them.
- **Letting a phone in by SSH works for an administrator whose folder name has a ’ in it.** A path
  such as `C:\Users\O’Brien` broke the step that asks Windows for permission.
- **The relay no longer logs an error when a computer unpairs mid-session.** A device still sending
  at that moment is now disconnected quietly.
- **Settings › Motion and Rendering are kept.** Choosing them and saving now sticks; before, the
  choice was lost and the next start went back to the default.
- **On a phone or a page, a dialog closes on Escape alone.** Escape with Shift, Ctrl or Alt held
  closed it as well, unlike on a computer; now both close only on Escape itself.

## Before you update
