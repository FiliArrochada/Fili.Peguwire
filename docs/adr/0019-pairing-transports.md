# 0019 — Pairing offers several ways in, each a transport project of its own

**Status:** accepted (2026-11-17, owner). Built so far: step 1 below (SSH in its own projects, the
transport-neutral seam, SSH the only way), and step 2 up to pairing: the gateway joining a
WebSocket to `hc connect`, the carrier reading it as a stream, and *Web* as a second way in on the
desktop (a token per device, `peguwire-pair:1:web:…`), joinable from the desktop and the phones,
over TLS with a self-signed certificate kept in the platform's secret store (owner: the same stores
as the joining keys) and pinned by the fingerprint in the code; and the browser head served by the
gateway, pairing with a pasted code and reaching the core through it. Tested end to end on loopback
and checked live against a scratch core (the page in headless Chrome, listing the core's machine).
Still to come in step 2: `wss://` typed connections. The other ways are planned, in the order below.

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
- **The base stays transport-neutral**: `IPairingMethod` is one way to give access (kind, name,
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
     its token in the site's storage, the only store a page has.
  3. **Relay**: both ends dial out (wss on 443) to `Fili.Peguwire.Transport.Relay.Server`, which
     joins them and sees only ciphertext (end-to-end encryption keyed by the pairing). Where it
     runs, its name and domain: the owner decides at that step.
  4. **RDP channel**: `Fili.Peguwire.Transport.Rdp` (Windows only), the protocol inside an open
     Remote Desktop session through a dynamic virtual channel. A spike first; the mstsc plugin is
     tried as .NET NativeAOT COM exports, C++ if that fails (owner).

**Consequences.** The gateway and the relay mean Peguwire itself has a network-facing endpoint,
which ADR-0014's SSH design avoided and the design scorecard's security row ("no TCP listener")
assumes: by the owner's decision, with the rules that come with it (nothing listens until switched
on, no anonymous access, only `hc connect` is ever run, no secrets or terminal bytes in logs).
ADR-0013's "the browser head cannot reach a core" ends with the gateway: the page is served without
a token (it holds no secret), and everything past it still needs one. A browser's check of the
gateway is weaker than an app's (it trusts what the person accepted, not the pinned fingerprint),
and the page's token is readable by anything run on that site in that browser. The release build
publishes the browser head too, so it needs the WebAssembly tools, and the desktop install grows by
about 24 MB. A Windows-only project
(RDP) must not break the Linux CI leg. A web or relay pairing's token stays valid until the device
is unpaired, as an SSH key does; a computer may offer several ways at once, each with its own list
of devices let in (owner, 2026-11-17).
