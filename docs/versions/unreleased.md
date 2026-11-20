# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Terminals as tabs in a pane.** Drop a terminal from the sidebar onto a pane's title bar, or choose
  *Open as tab* in its menu, and it joins that pane as a tab. Each tab shows its terminal's state and
  unread mark even while hidden, so one that needs you is never out of sight. Ctrl+PageDown and
  Ctrl+PageUp switch tabs, and Alt+1 to Alt+9 jump to one. Closing a tab leaves its program running.
  When every pane is in use, a terminal you open becomes a tab instead of replacing one, and *Split*
  on a pane with tabs moves the shown one into the new pane.

### Improved

- **Tooltips show their shortcut.** New terminal, the command palette and closing a pane say their
  keys in the tooltip, and the layout menu shows Split right's and Split down's beside them, as set
  in Settings. The command palette lists the next and previous tab of a pane that has tabs.

### Fixed

- **Tapping the terminal brings the keyboard back on a phone.** Once the on-screen keyboard was
  closed, it could not be opened again without leaving the terminal and coming back.
- **The on-screen keyboard no longer covers the terminal.** On a phone, the terminal and the key row
  now move up above the keyboard while it is open.

## Before you update
