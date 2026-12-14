# Workspaces, panes and tabs

- A **workspace** is a group of terminals with a layout, such as one per project.
- A **pane** is one area of the window showing a terminal.
- A pane can hold several terminals as **tabs**.

The layout lives in Herdr Core, so another Peguwire showing the same computer shows the same
workspaces, panes and tabs.

## Workspaces

*New workspace* (the folder with a + at the top of the sidebar, or a computer's own + when you have
several) adds one. Each workspace's menu (`⋮`) can rename it, set its **terminal colours** or remove
it. Removing a workspace never ends its terminals: they stay in the list, in no workspace.

To move a terminal to another workspace, use *Move to workspace* in its menu.

## Panes

- **Split** the focused pane: the *Layout* button at the top, or `Alt+Shift+Plus` (right) and
  `Alt+Shift+Minus` (down). *Layout* also offers ready layouts: *One pane*, *Two side by side*,
  *Two stacked*, *Two by two*. A workspace shows at most eight panes.
- **Put a terminal in a pane**: drag it from the sidebar, or from another pane's title, onto a pane.
  Its middle swaps the two, an edge splits the pane there.
- **Resize** by dragging a divider. From the command palette, *Pane: wider*, *narrower*, *taller* and
  *shorter* do the same.
- **Move between panes** with `Ctrl+Shift+` and an arrow.
- **Close a pane** with its `×` or `Ctrl+Shift+W`. The program keeps running.

## Tabs in a pane

*Open as tab* (in a terminal's menu) adds it to the focused pane as a tab. Move between a pane's tabs
with `Ctrl+PageDown` and `Ctrl+PageUp`, or `Alt+1` to `Alt+9` for the n-th tab. Closing a tab only
stops showing that terminal.

Drag a tab to another pane to move it there: onto the pane's title it joins that pane's tabs, onto
the middle it takes the pane, onto an edge it gets a new pane. Its old pane keeps its other tabs.

## Pin and rename

*Pin* keeps a terminal at the top of the list, in Peguwire and other Herdr apps. *Rename…* gives it a name shown in this Peguwire
only. Leave it blank to go back to the core's name.

## Several computers

With more than one computer, the sidebar shows each computer with its workspaces under it. To show
every workspace in one list instead, change *Settings › General › Sidebar*. Each computer has a
**badge** (up to three letters, and a colour) marking its terminals everywhere. A pane can show
terminals from different computers side by side.

Next: [Pair a phone](05-pair-a-phone.md).
