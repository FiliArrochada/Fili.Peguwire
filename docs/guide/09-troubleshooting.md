# When something does not work

Find what Peguwire says, or what you see.

## Starting

**Herdr Core not found.** Herdr Core is not installed, or not where Peguwire looks. Install it
([Install](01-install.md)), or choose *Choose hc…* and pick the `hc` program.

**Waiting for Herdr Core.** Peguwire is waiting for the core to answer. The note under it says what
is missing.

**Herdr Core stopped.** The core on this computer is not running. The connection comes back by
itself when it runs again. Terminals with *Keep after loss* come back as fresh shells.

**Incompatible core.** Herdr Core and Peguwire do not speak the same version. Update the older one
(`hc update`, or *Check for updates*), then *Retry*.

**Herdr Core runs as administrator (Windows).** The core was started as administrator, by an SSH
login or an elevated terminal, and Windows keeps Peguwire's window out of it. Choose *Restart Herdr
Core here* and confirm: Windows asks for permission once, and the core starts again for this window.

**My terminals are gone after logging out (Linux).** Programs stop when your last login ends, unless
your account lingers: `loginctl enable-linger <your user>`. The same applies to a core started over
SSH: it stops when that login ends unless your account lingers.

**The AppImage stops with a message about FUSE (Linux).** An AppImage needs FUSE's `fusermount`,
which a minimal install lacks. Install your system's `fuse3` package, then start Peguwire again.

## Pairing

**The code does not work: "That is not a pairing code".** Copy all of it, from `peguwire-pair` to the
end.

**No SSH server answers on this machine.** Pairing by SSH needs the computer's SSH server. On
Windows, add the optional feature *OpenSSH Server* and start the `sshd` service. On Linux, install
and start `openssh-server`. Or pair through the web gateway instead (*Connect through › Web*).

**Windows did not give permission, so nothing was changed.** On an administrator account, Windows
asks before adding the key. Choose *Add key and show code* again and allow it.

**The computer never says the device is paired.** The device needs this version of Peguwire too.
Check the device itself: if it shows the computer's terminals, it is paired. Choose *Done*.

**The note under the address warns about a public network or the firewall (Windows).** Windows lets
no SSH in from a network it counts as public, and Windows Firewall may keep it out of others. Make
the network private in *Settings › Network & internet › Wi-Fi › (your network) › Network profile
type*, allow *OpenSSH Server* through Windows Firewall, or pick another of *This computer's
addresses*.

**"Nothing has reached this computer's SSH server yet."** The code has waited 20 seconds and no
connection got as far as the SSH server. Check the address and port, that both devices are on the
same network, and Windows Firewall. If it says the device's key *was not accepted*, make a new code.

**Pair on the device says it could not connect.** It names the step that failed and what to check;
*What was tried* lists every step. Fix that and choose *Try again*. *Copy details for help* copies a
summary, without your account, key or token, for whoever helps you. For a computer you know is only
asleep, *Save anyway* keeps it without connecting.

**"… let this device in, but its terminals did not open."** The device reached the computer, but
Herdr Core did not open there. Is Herdr Core installed on it? Open Peguwire on that computer: it says
what is missing.

## Connecting from a phone or another device

Peguwire says why it cannot reach the computer, then waits for you to choose *Reconnect* (a phone
also tries once more when you open Peguwire again):

**"… did not answer at …"** The device cannot reach the computer at that address. Is it on a network
that reaches the computer (the same Wi-Fi, or the same VPN, running)? Is the computer on and awake,
not asleep? Away from home, the home address does not work: see
[Reach your computer from anywhere](06-from-anywhere.md).

On Windows, check how Windows sees the network: *OpenSSH Server* lets devices in only on a
**Private** network, and Windows may mark your home Wi-Fi **Public**, sometimes after it reconnects.
The device then cannot reach the computer, even though the computer can reach the device. Set the
network to Private in *Settings › Network & internet › Wi-Fi › (your network) › Network profile
type*, then choose *Reconnect* on the device.

**"… answered at …, but nothing took the connection".** The computer is there, but nothing listens.
Over SSH: is its SSH server running? Over the web gateway: is Peguwire open on the computer? The
gateway runs only while it is.

**"This device cannot find … on its network".** The device cannot look up the computer's name. Pair
again from the computer with its IP address as the address.

**"… no longer accepts this device's key: it was unpaired there".** The computer unpaired this device.
Pair again.

**"… answered with another server key than when it was paired".** The computer was reinstalled, or
something else answers at its address. If you reinstalled it, pair again.

**"The command reached …, but Peguwire's helper was not found there."** The device was paired with a
Windows administrator's account before Peguwire 0.4.1, and its access names the helper's old place.
Update Peguwire on that computer and open it once, then *Unpair* the device under *Give access* and
pair it again.

**"The command reached …, but hc was not found there."** Herdr Core is not where it was when the
device was paired. If it moved, pair the device again from that computer.

**It connects, then shows nothing (over a VPN).** The VPN's packets may be too large for the path.
Lower the MTU of the computer's VPN adapter: see the ZeroTier note in
[Reach your computer from anywhere](06-from-anywhere.md).

**Lost the connection.** Its terminals keep running unless the computer's core stopped too: from the
device, the two look the same. Choose *Reconnect*. If the core had stopped, reconnecting starts it.

## Terminals

**"… is not connected" in a pane.** The terminal's computer is not connected right now. The pane
comes back when it is.

**"… ended: …".** The program exited. *Start again* in the terminal's menu runs it again.

***Start again* is greyed out for an agent.** The agent never told Peguwire which session it was in,
so starting it again would begin a new session rather than continue the one that ended; the item's
tooltip says so. Set up reporting for that agent (Settings › Agents) so the next session is
recorded, and start the agent yourself this time.

**An agent shows no state.** Peguwire shows only what a program reports to Herdr Core. A program
that does not report has no state ([Agents](03-agents.md)).

**A message went by too fast.** *Recent messages…* in the command palette lists the latest.

## Asking for help

Peguwire keeps a small log of warnings, and of how pairing and connections went, for a week. It never
holds what your terminals show, your keys or your tokens. In *Settings › General › Log*:

- **Keep a detailed log** records more, at once, with no restart. Turn it on while something goes
  wrong, then off again.
- **Open log folder** shows the log files.
- **Copy diagnostics** copies the version, your computers with their addresses and the log's last
  lines, to paste where you ask for help. No account, key or token.
