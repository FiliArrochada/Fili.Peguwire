# Your first terminal

## Start one

Choose *New terminal* (the `>_` button at the top, or `Ctrl+Shift+T`). Pick what to run:

- **Shell**: your usual shell. To run a command line in it instead, such as `npm run dev`, type it
  in the box under Shell; leave the box empty for the shell itself.
- **Agent**: a coding agent, such as Claude Code or Codex, with its options and a first task. The
  dialog shows the exact line it will run. See [Start an agent](03-agents.md#start-an-agent).

You can also give it a **Folder** to start in, a **Name** (shown in the sidebar), the **Workspace**
it goes into and, with several computers, the **Computer** it runs on. Choose *Start*.

*Run as administrator* types `sudo` into the new shell (only with no command under Shell). On Windows, sudo must be turned on first:
*Settings › System › For developers*, set to *Inline*.

## Close Peguwire. Your terminal keeps running.

This is the one thing that makes Peguwire different from an ordinary terminal app. Your terminals
run in Herdr Core, not in Peguwire's window. So:

- **Closing a pane, a tab or the window** only stops showing the terminal. The program carries on.
- **Opening Peguwire again** shows the same terminals, mid-task, with what they printed meanwhile.
- **Only *End terminal…*** (in a terminal's menu in the sidebar) stops the program. It asks first,
  because every other device showing that terminal loses it too.

Try it: start a terminal, run something long, close Peguwire, then open it again.

## When a terminal ends

A terminal whose program exits stays in the sidebar with how it ended (*exited 0*, *killed*). Its
pane shows its last screen. *Start again* runs it again; *Remove from list…* takes it away.

**Keep after loss** (in the terminal's menu) asks Herdr Core to bring the terminal back as a fresh
shell if the core itself stops, such as after a reboot. The program that was running does not come
back, only a new shell in its place.

On **Linux**, programs stop when you log out of every session, unless your account lingers:
`loginctl enable-linger <your user>`.

Next: [Agents and their states](03-agents.md).
