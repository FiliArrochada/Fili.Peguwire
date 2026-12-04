# 0014 — A phone pairs with a computer and reaches its core over SSH

**Status:** accepted, amended by [0019](0019-pairing-transports.md) and
[0022](0022-cores-started-over-ssh-run-unelevated.md) (2026-11-09); built in 0.1.0.

Amends [0013](0013-platform-heads-gated.md) (phones reach a core). [0019](0019-pairing-transports.md)
makes SSH one way in of several (below); [0022](0022-cores-started-over-ssh-run-unelevated.md) changes
an administrator's key line on Windows (it runs a helper, since 0.3.0). Accepted with the owner's answers: pairing by QR code, the key always
encrypted, the server's identity checked. Checked so far: the desktop's *Pair a phone* dialog says
what it will change before it changes anything; the Android build opens a `peguwire-pair:` link into
the pairing dialog, filled in; pairing codes read back exactly and malformed ones are refused (unit
tests); HerdrNet's `Carrier` connects and waits after a loss like a command (unit test).
**Not checked yet: a phone actually pairing and connecting**, and anything on iOS (it compiles;
running needs a Mac). Two desktops pairing both ways was checked live (amendment of 2026-11-11).

**Context.** ADR-0013 left phones unable to reach a core: the core listens only on its own machine
and a phone cannot start `hc` or `ssh`. The computer that runs the core usually runs, or can run, an
SSH server.

**Decision.**

- **The computer makes the phone's key.** *Pair a phone* (desktop palette) makes a fresh ed25519 key
  with `ssh-keygen` and adds its public half to the person's `~/.ssh/authorized_keys` as
  `restrict,command="<hc> connect --session <s>" … peguwire-phone:<id>:<name>`: the key can run
  nothing but `hc connect` (no shell, no files, no forwarding, no pty). The dialog states this and
  the file before adding the line, and the line is written only after everything else has worked.
  Lines Peguwire did not write are never touched; *Unpair* removes a phone's line.
- **The phone gets a link**, `peguwire-pair:1:<base64url JSON>`, shown as a QR code and as text:
  name, address, port, user, the server's ed25519 key, the phone's private key, the pairing id. The
  computer keeps no copy of the private key. A camera app opens the link in Peguwire, which fills
  in the pairing dialog; nothing is paired until the person taps *Pair*.
- **The server's key comes from the code**, read from the running server (its key file is
  administrator-only on Windows), so the phone checks it from the first contact. Only that key type
  is offered, and a server showing another key is refused with a message, never retried quietly.
- **The phone's key is kept encrypted**: Android Keystore (AES-GCM, key never leaves the Keystore,
  ciphertext in the app's private files), iOS Keychain (this device only, after first unlock). The
  settings keep the machine without its key.
- **HerdrNet carries it** through a new `HerdrOptions.Carrier` (an `IHerdrTransport` the app opens:
  SSH.NET, `hc connect` as the command). It follows `Command`'s rule: after a loss, it waits for the
  person (ADR-0011).

**Consequences.** The computer needs an SSH server the phone can reach (same network or a VPN). On an
administrator account on Windows, sshd reads only `administrators_authorized_keys` (its default
`Match Group administrators`), which needs elevation to change or read: adding and removing a phone
there asks Windows for permission (one UAC prompt, the person's to accept), and the phones added
there are recorded in the settings to be listed. That file serves every administrator account on the
machine, so such a key is accepted for any of them, still only for `hc connect`; the dialog says so.
(Amended 2026-11-09: first written as "an administrator account cannot be paired this way"; the
owner decided being an administrator must not block pairing.) The QR code on screen is a
credential until the phone is unpaired: the dialog says so too. iOS now declares non-exempt encryption (SSH).
2026-12-04: since 0.3.0 a line in `administrators_authorized_keys` runs Peguwire's helper
(`Fili.Peguwire.HcConnect.exe`), not `hc connect` itself, so a core it starts runs unelevated
(ADR-0022).

**Amended 2026-11-09 (owner): a phone keeps a list of computers.** Pairing adds a computer (the
same computer and account paired again replaces its old key) and switches to it; the sidebar lists
them, the one in use marked, a tap or the palette switches, and the pairing dialog forgets any of
them. One core at a time still: switching leaves the current core (CLOSE, the core untouched) and
connects to the chosen one through HerdrNet's `ConnectionSupervisor.Reconnect`; the last view is
kept per core id. A phone paired with a single computer by an older build keeps it, as the list's
first.

**Amended 2026-11-11 (owner): devices, not phones.** "Pair a phone or another computer should be the
same concept: any device can connect to another device." One dialog, *Pair a device* (the + beside
*Computers*, the palette, the phone's banner), has two sides: *Let a device in* (the decision above,
on a computer with a core and an SSH server) and *Join a computer* (reading a code, on every head).
A desktop that joins keeps the key in the OS store (Windows DPAPI for the current user; on Linux the
desktop keyring through `secret-tool`, and where there is none joining is not offered; macOS not
yet), and the joined computer is one more computer in the window (ADR-0015), carried by the same SSH
carrier a phone uses. *Let a device in* shows the address and port the code offers, editable, for a
device that reaches this machine through NAT, a VPN name or a forwarded port. The code and the key
line's `peguwire-phone:` tag are unchanged, so codes and lines written before still work. Typed
`… hc connect` connections stay beside paired computers. Checked live (2026-11-11): a Windows
desktop and a Debian desktop each joined the other and showed its terminals live
([design 17](../design/17-pairing-devices.md)). Still not checked: a real phone pairing.

**Amended 2026-11-17 (owner): SSH is one way in of several** ([ADR-0019](0019-pairing-transports.md)).
Everything above stands for SSH, now in `Fili.Peguwire.Transport.Ssh` (client) and
`Fili.Peguwire.Transport.Ssh.Host` (offering side); *Pair a device* offers it beside the others as
they are built. The link above now names its kind: `peguwire-pair:1:ssh:<base64url JSON>`, and the
key line's tag is `peguwire-device:<id>:<name>` (the app is not live, so nothing written with
`peguwire-phone:` is kept).
