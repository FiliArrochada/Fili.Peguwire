# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

Two more ways to pair a device besides SSH: over the network through Peguwire's own encrypted
gateway, which also serves Peguwire in a browser, or through a relay you run yourself.

## What changed

### Added

- **Pair a device over the web gateway.** *Give access* offers *Web* beside SSH. The device gets
  a code holding a token of its own, and the computer listens only while Peguwire runs and a device
  is let in this way. The connection is encrypted with the computer's own certificate, which the
  code names, so a device accepts that certificate and no other. Unpairing a device ends its open
  connections.
- **Peguwire in a browser.** The gateway serves Peguwire as a web page at the address the offer
  shows. Paste a web code to join the computer, as on a phone. The browser warns once about the
  computer's own certificate, which you accept.
- **Pair through a relay you run.** When neither end can reach the other directly, both can dial
  out to a relay: the computer waits on it, and the device joins through it with a relay code. The
  relay passes only encrypted bytes it cannot read, and only computers holding its key may use it.
  The first time, Peguwire asks for the relay's address and key. The relay ships with each release
  as a Docker image for x64 and ARM64 and as programs for Windows and Linux. See
  [Running a relay](../relay.md).

### Improved

- **The Pair dialog lists every way in,** with a choice when there is more than one.
- **A joined computer shows how it is reached:** the account and host for SSH, the host and port
  for the gateway, or *via* the relay.

## Before you update

- **Pair your devices again.** Pairing codes made by 0.1.x name no way in and are no longer read.
  A computer joined with 0.1.x has to be joined again.
- **Devices let in with 0.1.x are no longer listed.** Their key lines in `authorized_keys` were
  tagged `peguwire-phone:`, which this version leaves alone. They can still only run Herdr Core's
  connection. Delete those lines by hand once the devices are paired again.
