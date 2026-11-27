# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **The Pasture (beta): your agents as a flock.** *Open the Pasture* in the command palette, or
  Ctrl+Shift+H, opens a window to keep beside your work, where each agent is a sheep: one paddock per
  workspace, and the hillside for agents in no workspace. A sheep grazes while its agent works, lies
  down when it is done, and raises its head and calls when it needs you, with the agent's state shown
  above it as everywhere else; each paddock's sign and the window's title say how many need you. Click
  a sheep to open its terminal in the main window, or drag it with the mouse to another paddock to
  move it to that workspace. Settings › Pasture opens it when Peguwire starts and keeps it above
  other windows, and it opens where you left it; there too, the sheep can wear bells and the field
  can follow the seasons of your hemisphere. A paddock with many agents shows their state pictures
  instead of sheep. On a phone or in a browser it opens from the command palette and fills the
  screen.

- **Make and edit templates in Peguwire.** Beside the template list in *New terminal*, **+** makes a
  new Herdr Core template and the pencil edits the one chosen: its name, a one-line description, the
  command it runs (with its options and model, such as `claude --model opus`) and the instructions
  sent as the agent's first message. It is saved on the computer the terminal starts on, where that
  computer's Herdr Core looks for templates, and chosen in the list straight away; settings Peguwire
  does not edit are kept.

- **The version shows in the status bar.** At its right end, beside the command palette's shortcut,
  so you can tell at a glance which Peguwire a computer or a phone runs. Clicking it opens *About*.

- **The taskbar says how many agents need you and how many are done.** On Windows, while Peguwire
  runs, its taskbar button carries a badge: the agents that need you on the left, in the needs-you
  colour, and the ones done on the right, in the done colour (one count fills the badge; past 9 it says
  9+). It is gone when there are none. Screen readers hear it in words. Windows shows it unless
  *Show badges on taskbar apps* is off in its taskbar settings.

### Improved

- **Templates come with a task, and say what they are.** In *New terminal*, a template now has a
  task box: what you type there is sent to the agent with the template's instructions as its first
  message, as `hc run reviewer "…"` does. The dialog says that a template is a Herdr Core one, an
  agent role saved on that computer, and when the computer has none, how to make one.
- **The computer says when a device is paired.** While *Give access* shows its code, it says it is
  waiting for the device, and says it is paired as soon as the device connects, so you no
  longer have to check on the phone whether it worked. A device needs this version too to be seen;
  with an older one, the code stays until you press *Done*, as before.
- **Pairing says what to do, step by step.** *Give access* lists, numbered, what to do on the other
  device (open Peguwire, point the camera at the code, or paste it in *Get access*; in a browser, the
  address to open), and *Get access* what to do on the computer. The longer explanations are folded
  under *More about this*, and both sides say to use only a code from your own computer.
- **Pair a device that is away from home.** *Give access* asks where the other device is. *Away from
  home* fills in this computer's address on its VPN, such as ZeroTier or Tailscale, and says the other
  device needs the same VPN; without one, it says what is needed. *On this network* is the address on
  your Wi-Fi, as before.
- **A computer that cannot be reached says why, and what to check.** A phone or another computer
  paired over SSH or the web gateway tells apart a computer that does not answer (on a network that
  reaches it? awake?), one where nothing takes the connection (is its SSH server running, or Peguwire open?) and an
  address it cannot find (pair again with the IP address), instead of saying that no core listens.

### Fixed

- **A paired computer out of reach no longer says Herdr Core stopped.** A phone that lost its
  computer (out of the house, Wi-Fi off) said the core had stopped and offered to start it; it now
  says the computer did not answer.

## Before you update
