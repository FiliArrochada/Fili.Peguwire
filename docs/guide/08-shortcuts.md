# Shortcuts and the command palette

## The command palette

`Ctrl+Shift+P` (`Cmd+Shift+P` on a Mac) opens the **command palette**: every command and every
terminal. Type a few letters of either and press Enter. The status bar shows its shortcut as a
reminder. Things you only find in the palette include *Pair…*, *Recent messages…*, *Check for
updates* and resizing a pane.

## Shortcuts

| Does | Windows, Linux | Mac |
|---|---|---|
| Command palette | `Ctrl+Shift+P` | `Cmd+Shift+P` |
| New terminal | `Ctrl+Shift+T` | `Cmd+Shift+T` |
| Jump to the agent waiting longest | `Ctrl+Shift+N` | `Cmd+Shift+N` |
| Mark read | `Ctrl+Shift+R` | `Cmd+Shift+R` |
| Copy selection | `Ctrl+Shift+C` | `Cmd+C` |
| Paste | `Ctrl+Shift+V` | `Cmd+V` |
| Split pane right | `Alt+Shift+Plus` | `Cmd+D` |
| Split pane down | `Alt+Shift+Minus` | `Cmd+Shift+D` |
| Close pane (the program keeps running) | `Ctrl+Shift+W` | `Cmd+Shift+W` |
| Focus pane left, right, up, down | `Ctrl+Shift+` arrow | `Cmd+Shift+` arrow |
| Next, previous tab in the pane | `Ctrl+PageDown`, `Ctrl+PageUp` | `Cmd+Shift+]`, `Cmd+Shift+[` |
| The pane's first to ninth tab | `Alt+1` to `Alt+9` | `Alt+1` to `Alt+9` |
| Go to the sidebar (Esc goes back) | `Ctrl+Shift+E` | `Cmd+Shift+E` |
| The Pasture or the panes | `Ctrl+Shift+H` | `Cmd+Shift+H` |
| The companion | `Ctrl+Shift+K` | `Cmd+Shift+K` |
| Stop the companion | `Ctrl+Shift+.` | `Cmd+Shift+.` |
| Talk to the companion | `Ctrl+Shift+M` | `Cmd+Shift+M` |

Change any of them in *Settings › Shortcuts*: click a box and press the keys. Each needs Ctrl or Alt
(or Cmd on a Mac), and those keys never reach the terminal. Backspace turns one off.

`Alt+1` to `Alt+9` are taken only while the focused pane has that many tabs. Otherwise the program
in the terminal gets them.

## Copying

Some programs, Claude Code among them, break their own long lines to fit the pane, so a copied
paragraph comes with a line break wherever it was wrapped, most of all in a narrow pane or on a phone.
*Copy selection as one line*, in the palette, joins the lines with spaces instead.

## Pasting

When you paste several lines, or a lot of text, Peguwire asks first. A program that did not ask for
*bracketed paste* may run each line as it arrives.

## On a phone

A row of **terminal keys** sits above the keyboard: `Esc`, `Tab`, `⇧Tab`, `Ctrl`, `Alt` and the
arrows. `Ctrl` and `Alt` hold for the next key, so `Ctrl` then `c` sends Ctrl+C.

Next: [When something does not work](09-troubleshooting.md).
