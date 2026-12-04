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

**My terminals are gone after logging out (Linux).** Programs stop when your last login ends, unless
your account lingers: `loginctl enable-linger <your user>`.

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

**It connects, then shows nothing (over a VPN).** The VPN's packets may be too large for the path.
Lower the MTU of the computer's VPN adapter: see the ZeroTier note in
[Reach your computer from anywhere](06-from-anywhere.md).

**Lost the connection.** Its terminals keep running unless the computer's core stopped too: from the
device, the two look the same. Choose *Reconnect*. If the core had stopped, reconnecting starts it.

## Terminals

**"… is not connected" in a pane.** The terminal's computer is not connected right now. The pane
comes back when it is.

**"… ended: …".** The program exited. *Start again* in the terminal's menu runs it again.

**An agent shows no state.** Peguwire shows only what a program reports to Herdr Core. A program
that does not report has no state ([Agents](03-agents.md)).

**A message went by too fast.** *Recent messages…* in the command palette lists the latest.
