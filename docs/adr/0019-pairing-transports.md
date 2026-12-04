# 0019 — Pairing offers several ways in, each a transport project of its own

**Status:** accepted (2026-11-17); built in 0.1.2.

Decided by the owner. Amends [0013](0013-platform-heads-gated.md) (no head is gated: the browser
reaches a core through a gateway or relay) and [0014](0014-phones-pair-over-ssh.md) (SSH is one way
in of several; codes and key-line tags name their kind). **All four ways built and shipped in 0.1.2.**
How it got there: step 1 below (SSH in its own projects, the
transport-neutral seam, SSH the only way), and step 2 up to pairing: the gateway joining a
WebSocket to `hc connect`, the carrier reading it as a stream, and *Web* as a second way in on the
desktop (a token per device, `peguwire-pair:1:web:…`), joinable from the desktop and the phones,
over TLS with a self-signed certificate kept in the platform's secret store (owner: the same stores
as the joining keys) and pinned by the fingerprint in the code; and the browser head served by the
gateway, pairing with a pasted code and reaching the core through it. Tested end to end on loopback
and checked live against a scratch core (the page in headless Chrome, listing the core's machine).
That ends step 2: typed `wss://` connections are dropped (owner, 2026-11-17). Step 3 is built for
the apps (the relay server, the client on every app head, the desktop waiting on it and offering
*Relay*), tested on loopback and checked live (the server as its own process, a real `hc connect`
through it), and shipped with each release (docs/relay.md): binaries on the release page and an
image on ghcr.io for x64 and ARM64 (owner, 2026-11-18). Step 4 (Remote Desktop) is built for the
Windows desktop, tested on loopback and checked live through mstsc to a Windows VM.

**Context.** ADR-0014 pairs devices over SSH only. SSH is a good default (sshd listens,
authenticates and encrypts; the key line is enforced by sshd; Peguwire listens on nothing; it works
while Peguwire is closed on the far side), but it leaves gaps: OpenSSH Server is off by default on
Windows, it needs a port the other device can reach, a computer reachable only by Remote Desktop
cannot be paired, and a browser cannot speak SSH, so the browser head cannot reach a core at all
(ADR-0013). Herdr Core has no network endpoint of its own: something must start `hc connect` on its
machine and carry its bytes. These are product features, not workarounds for one network: "we'll
give different pair options" (owner).

**Decision.**

- ***Pair a device* offers one option per way in that this machine has.** *Give access* lists every
  way, each saying why when it cannot be used here; *Get access* reads any code, and the code's kind
  picks how it is carried.
- **Each way is a project of its own, `Fili.Peguwire.Transport.<type>`**: mainly the connection,
  used every time, with pairing one feature on top (it matches HerdrNet's `IHerdrTransport`; the
  app's words stay *Pair a device*). A side only one end runs is `.Host` (on the offering computer)
  or `.Server` (deployed on its own). Heads reference only what they can run: a phone never carries
  process-starting code.
- **What every way shares is a project of its own, `Fili.Peguwire.Transport`, with no UI**
  (owner, 2026-11-17): the contracts, the code format and the pieces two ways use
  (`ComputerCertificate`, `DeviceTokens`, `StreamBridge`; not the QR code, which only a desktop draws). A transport's client project
  references it and never the app, so it carries no Avalonia; a `.Host` project still references
  the app, whose settings keep its devices. The strings code builds (`Tr`, `Fmt`) live with the
  translations, which still reference nothing. The app keeps joining (`ComputerPairing`,
  `JoinedComputers`) and the dialog. `IPairingMethod` is one way to give access (kind, name,
  why unavailable, offer, devices let in, unpair); `IPairingTransport` carries a joined computer of
  one kind; a `PairedMachine` stores its `Kind`; `ComputerPairing` (phone) and `JoinedComputers`
  (desktop) pick the transport by it. A kind this build cannot carry is refused as "not a code".
  The kind is a word each transport project names for itself (`SshCode.Kind` = `ssh`,
  `WebCode.Kind` = `web`), not an enum in the base: the base would then list every transport, and
  a kind it does not know would fail while settings are read rather than be refused.
- **Every code and every saved computer says its kind, SSH included.** One format for every way:
  `peguwire-pair:1:<kind>:<base64url JSON>`, the JSON being that kind's own fields
  (`peguwire-pair:1:ssh:…`); a saved computer stores `kind`. The app is not live yet, so nothing
  written before is kept working (owner, 2026-11-17: "we can add the kind to ssh"): an SSH code from
  an earlier build is refused as not a code, and a computer saved without a kind is unreachable
  until paired again.
- **The ways, in order, each ending tested:**
  1. **SSH** (default): `Fili.Peguwire.Transport.Ssh` (client: `SshCarrier`, `ServerKey`, all
     heads) and `Fili.Peguwire.Transport.Ssh.Host` (desktop: key lines, Windows' administrators
     file, ssh's askpass for typed connections).
  2. **Web gateway**: `Fili.Peguwire.Transport.Web` (a WebSocket as the stream, usable inside the
     browser) and `.Web.Host` (Kestrel serving the browser head and `/connect` → `hc connect`).
     It runs **only while Peguwire runs** (owner). Tokens through pairing, revocable in the list;
     TLS with the certificate's fingerprint pinned in the code. **The browser head** is shipped
     beside the desktop app (`browser/`, mostly Brotli-compressed) and served by the gateway on every
     path but `/connect`, so the page and its socket share one address and one certificate. A browser
     cannot pin a fingerprint: the person accepts the self-signed certificate's warning once (owner,
     2026-11-17); a certificate browsers trust comes with the relay's public name (step 3). The offer
     names the page's address; the page joins with the same code pasted in *Get access*, and keeps
     its token in the site's storage, the only store a page has. **No typed `wss://`
     connections** (owner, 2026-11-17): an address opens nothing without the token and fingerprint
     only pairing makes, *Get access* already keeps the computer like a saved connection, and no
     other server speaks the gateway's protocol.
  3. **Relay**: both ends dial out (wss on 443) to `Fili.Peguwire.Transport.Relay.Server`, which
     joins them and sees only ciphertext. **A relay is the person's own choice to set up**, not a
     service FiliArrochada runs (owner, 2026-11-17): they deploy it (a Docker image, or a
     self-contained binary), put it behind their own reverse proxy, which gives it a certificate
     for their domain (the relay itself listens plain on its host), and set a **relay key** when
     deploying; a computer must present the key to wait on the relay, so a stranger who finds it
     cannot use it. A device needs only its pairing code. In Peguwire, *Give access* → *Relay* asks
     for the relay's address and key the first time (and *Change* later): the address goes to the
     settings, the key to the secret store (`IPairingSetup`, the base's seam for a way that is set
     up before it offers). The computer keeps one
     outgoing socket waiting; a device's socket is joined to a fresh one the computer opens for it.
     End to end, the device speaks TLS to the computer *through* the joined sockets, pinning the
     computer's certificate by the fingerprint in the code (the same pinning as the gateway, and
     no encryption of our own), then presents its token; the computer answers one byte, yes or no. The computer's
     certificate is the one the gateway shows (`ComputerCertificate`, one identity for both ways),
     and its room on the relay is random, made once. A joined computer stores the relay's URL with
     the room as `PairedMachine.Address`. **The browser through a relay** (owner, 2026-11-18): in a
     page .NET has no `SslStream`, AES-GCM or ChaCha20, so the page runs TLS in managed code,
     BouncyCastle's client in its non-blocking mode (`Fili.Peguwire.Transport.Relay.Browser`,
     `ManagedRelayTls`, behind the carrier's `IRelayTls` seam), pinned the same way; the computer's
     side is unchanged (its `SslStream` sees an ordinary TLS 1.3 client). Only the browser head
     carries it: the apps keep the platform's TLS. Tried first in a spike: in the page's
     interpreter the handshake takes about 110 ms. **The relay serves the page** (owner's choice of
     three): `browser/` beside it, in every release's binaries and image (the page `pack.cs` built),
     through `Fili.Peguwire.Site`, which the gateway shares. The person trusts their own relay with
     the page anyway, its proxy's certificate means no browser warning, and the offer names the
     page's address. The page's version follows the relay's, not the computer's: the code format and
     the protocol inside (Herdr Core's) are what must stay compatible. The same files could be
     published elsewhere (a static site): every code names its relay, and a browser applies no
     cross-origin rule to a WebSocket; whoever serves the page holds its token.
  4. **RDP channel**: the protocol inside an open Remote Desktop session through a dynamic virtual
     channel (`Peguwire::Core`), Windows on both ends. A spike first, which proved the mstsc plug-in
     works as a .NET NativeAOT DLL (the owner's preference over C++): mstsc loads it from the
     user's add-in key (`HKCU\…\Terminal Server Client\Default\AddIns\Peguwire`, `Name` = the DLL's
     path; no administrator, no COM registration) and calls its `VirtualChannelGetInstance`. Three
     projects: `Fili.Peguwire.Transport.Rdp.Plugin` (the DLL, `PeguwireRdp.dll`, which `pack.cs`
     publishes into `rdp/` beside the desktop app), `Fili.Peguwire.Transport.Rdp` (the device:
     `RdpCarrier`, `RdpCode`, and `RdpPlugin`, which copies the DLL out of the app's folder by its
     hash, so an update can replace the app's files while mstsc holds the copy, and points the key at
     it whenever a joined computer of this kind is carried) and `.Rdp.Host` (the computer:
     `RdpListener`, `RdpPairingMethod`). Like the gateway, **the computer offers its channel only
     while Peguwire runs in the session** and a device is let in this way (no helper started at
     logon). It keeps one channel open; its first message names the computer (a random id made
     once, carried by the code), and the plug-in offers it on a local pipe for that computer, for
     this Windows user only (`peguwire-rdp-<id>`). A device takes it by connecting, sends its token,
     and gets one byte back, as through the relay; the moment a channel is taken the next one opens,
     so several connections run at once. No TLS of our own: Remote Desktop encrypts the session, and
     only this Windows user can open the pipe. The code names no address, so the dialog asks for
     none (`IPairingMethod.AsksAddress`). A Remote Desktop window opened before joining loads the
     plug-in only when opened again. Checked live from mstsc to a Windows Server 2025 VM
     with the product's code (2026-11-18): about 0.9 ms a round trip, two connections at once with
     8 MiB each way identical, ten in a row, a wrong token refused, and a closed and reopened mstsc. Then with the packed apps
(the first full `pack.cs` run with the plug-in): Peguwire in the VM's session on a scratch core,
Peguwire on the client with the pairing seeded, which registered the plug-in by itself; after
*Reconnect* the VM's computer listed its terminal and a pane showed its screen.

**Consequences.** The gateway and the relay mean Peguwire itself has a network-facing endpoint,
which ADR-0014's SSH design avoided and the design scorecard's security row ("no TCP listener")
assumes (the scorecard page is retired; git history keeps it as `docs/design/13-scorecard.md`): by the owner's decision, with the rules that come with it (nothing listens until switched
on, no anonymous access, only `hc connect` is ever run, no secrets or terminal bytes in logs).
ADR-0013's "the browser head cannot reach a core" ends with the gateway: the page is served without
a token (it holds no secret), and everything past it still needs one. A browser's check of the
gateway is weaker than an app's (it trusts what the person accepted, not the pinned fingerprint),
and the page's token is readable by anything run on that site in that browser. The release build
publishes the browser head too, so it needs the WebAssembly tools, and the desktop install grows by
about 24 MB. The Windows pack also needs Visual Studio's C++ build tools, to link the mstsc plug-in.
The Remote Desktop projects compile on every OS (their Windows calls are guarded), so the Linux CI
leg runs their tests too; only the plug-in's publish is Windows'. A web or relay pairing's token stays valid until the device
is unpaired, as an SSH key does; a computer may offer several ways at once, each with its own list
of devices let in (owner, 2026-11-17).
