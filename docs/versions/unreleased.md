# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

More ways to pair a device besides SSH: over the network through Peguwire's own encrypted
gateway, through a relay you run yourself, or, between Windows computers, through Remote Desktop.
The gateway and the relay also serve Peguwire as a web page, so a browser can reach your terminals
with no app installed.

## What changed

### Added

- **Pair a device over the web gateway.** *Give access* offers *Web* beside SSH. The device gets
  a code holding a token of its own, and the computer listens only while Peguwire runs and a device
  is let in this way. The connection is encrypted with the computer's own certificate, which the
  code names, so a device accepts that certificate and no other. Unpairing a device ends its open
  connections, and a device connected at that moment forgets the computer and says so, rather
  than offering a Reconnect that cannot work.
- **Peguwire in a browser.** The gateway serves Peguwire as a web page at the address the offer
  shows. Paste a web code to join the computer, as on a phone. The browser warns once about the
  computer's own certificate, which you accept. The page speaks the browser's language unless you
  choose another in its Settings.
- **Pair through a relay you run.** When neither end can reach the other directly, both can dial
  out to a relay: the computer waits on it, and the device joins through it with a relay code. The
  relay passes only encrypted bytes it cannot read, and only computers holding its key may use it.
  The first time, Peguwire asks for the relay's address and key. The relay ships with each release
  as a Docker image for x64 and ARM64 and as programs for Windows and Linux. See
  [Running a relay](../relay.md).
- **Peguwire in a browser through a relay.** The relay serves Peguwire's web page at its own
  address, which the offer names: open it and paste the relay code. The page encrypts its
  connection to the computer itself, pinned to the computer's certificate as the apps are, and
  the browser trusts the page through your relay's own certificate, with no warning to accept.

- **Pair through Remote Desktop, on Windows.** A computer you reach only by Remote Desktop can
  now show its terminals in Peguwire on your own Windows computer, through the Remote Desktop
  connection itself, with no port to open. Peguwire must be open in the remote session. *Give
  access* there offers *Remote Desktop*; paste its code in *Get access* here, then open Remote
  Desktop again so it loads Peguwire's plug-in. Peguwire connects by itself whenever a Remote
  Desktop window to that computer opens, with no *Reconnect* to press.

### Improved

- **Give this computer a name of your own.** Settings › Connections takes a name for this computer,
  shown in place of its hostname in Peguwire and on the devices you pair with it from then on.

- **Change the language from the bar.** A button beside the theme shows the flag of the language
  in use; its menu, like Settings, lists each language with its flag.
- **A computer's or a workspace's icon opens and closes it.** The sidebar has no expand arrows any
  more, and its rows line up with the agents' below.
- **A new terminal starts in no workspace** unless you choose one in the New terminal dialog. It is
  listed beside the workspaces; open it or drop it into one to place it.
- **Hide the sidebar on a wide window.** A button beside the search hides it, and the menu button
  that appears in the bar shows it again; Peguwire remembers which.
- **Shorter messages.** Notes and messages no longer repeat the app's name, and several say the
  same in fewer words.
- **The Pair dialog lists every way in,** with a choice when there is more than one.
- **Each workspace and computer says how many terminals it holds.** A count beside its name,
  open or closed, so a closed one hides nothing unnoticed. An empty one shows no count.
- **A joined computer shows how it is reached:** the account and host for SSH, the host and port
  for the gateway, or *via* the relay.

### Fixed

- **Settings that cannot be saved no longer lose earlier changes.** When Peguwire could not write
  its settings file, each change undid the ones before it, so a relay set up a moment earlier was
  gone by the time its first device was let in, and the device found no computer waiting. Changes
  now add up until Peguwire closes, and Peguwire says that its settings could not be saved.
- **Changing the language changes every word at once.** The agents' group headings, such as
  *Working* and *Done*, and the note over a pane waiting for its connection kept the language
  Peguwire started in until it was opened again.
- **A new terminal no longer lands in an old one's workspace.** Herdr Core gives a removed
  terminal's address to the next one it starts, and a pane still showing the old terminal took the
  new one in, putting it in that workspace. Panes now let go of a terminal as soon as Herdr Core
  removes it, and when Peguwire connects, of any removed while it was closed.
- **A pairing code names the computer's address on your network.** On a computer that also had a
  virtual network, such as ZeroTier, the code could name that network's address instead, which a
  phone on the same Wi-Fi could not reach. You could still type the right address in the dialog.

## Before you update

- **Pair your devices again.** Pairing codes made by 0.1.x name no way in and are no longer read.
  A computer joined with 0.1.x has to be joined again.
- **Devices let in with 0.1.x are no longer listed.** Their key lines in `authorized_keys` were
  tagged `peguwire-phone:`, which this version leaves alone. They can still only run Herdr Core's
  connection. Delete those lines by hand once the devices are paired again.
