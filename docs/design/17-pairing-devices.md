# 17 — Pairing devices, not phones

> **Status:** built (2026-11-11; shipped in 0.1.0). It extends
> [ADR-0014](../adr/0014-phones-pair-over-ssh.md) and [ADR-0015](../adr/0015-every-computer-in-one-window.md).
> Since 2026-11-17 ([ADR-0019](../adr/0019-pairing-transports.md)) pairing has four ways in (SSH, the
> web gateway, a relay, Remote Desktop), so the names below changed: the dialog is *Pair* with
> *Give access* and *Get access*, codes name their kind (`peguwire-pair:1:<kind>:…`), the key tag is
> `peguwire-device:` and the SSH code lives in `Fili.Peguwire.Transport.Ssh` and `.Ssh.Host`. Open
> items are in [plan.md](../plan.md) (connection and pairing).

## As built

- One dialog, `Pairing/PairingDialogs.cs`: *Give access* (each head's `IPairingMethod`s) and *Get
  access* (`IComputerPairing` on a phone or page, `IComputerJoining`/`JoinedComputers` on the
  desktop), opened by the + beside *Computers* or the palette.
- SSH giving side: `Fili.Peguwire.Transport.Ssh.Host` (`SshPairingMethod`, `AdminKeysScript` for
  `administrators_authorized_keys` through one UAC step, `SshdConfig`); the key line runs only
  `hc connect` and is tagged `peguwire-device:<id>:<name>`.
- Joining side: a joined computer is a `ConnectionProfile` with `Paired` and no command, carried by
  its kind's transport (SSH: `Fili.Peguwire.Transport.Ssh`, `SshCarrier`); its key is only in the
  secret store (Desktop `DesktopSecretStores`: DPAPI on Windows, `secret-tool` on Linux, none on
  macOS).
- Pairing checks the connection before saving (`Pairing/PairingCheck.cs`), and the giving side sees
  the device arrive (`Pairing/DeviceArrival.cs`, design 19 §B).
- Tests: `ComputerPairingTests`, `JoinedComputersTests`, `PairingCheckTests`, `QrViewTests`,
  `Transports/*`, view tests of both sides.

## What the owner decided

"Pair a phone or another computer should be the same concept: any device can connect to another
device." Today the desktop only lets phones in (*Pair a phone*), and a phone only joins computers
(*Pair…*); a desktop reaches another computer only through a typed `ssh … hc connect` command in
Settings › Connections, and the + beside *Computers* opens Settings.

## The concept

Pairing has two sides, and every head shows the ones it can do:

| Side | What it does | Who can |
|---|---|---|
| **Let a device in** | Makes a key for that device, lets this machine's SSH server run only `hc connect` with it, shows the code (QR and text). Lists the devices let in, with *Unpair*. | A computer with a core and an SSH server (desktop head) |
| **Join a computer** | Reads a code (pasted or scanned), keeps the key encrypted, adds that computer and connects to it over SSH. Lists the computers joined, with *Forget*. | Every head: phones as now, and the desktop (new) |

One dialog, **Pair a device**, opened by the + beside *Computers*, the palette and the phone's
banner, shows both sides where both exist. The code and its link are unchanged
(`peguwire-pair:1:…`): a phone's code works on a desktop and the other way round. The key line keeps
its tag `peguwire-phone:<id>:<name>` (lines already written must still be found and removed), read as
"a paired device". (As built: since commit `feb5e5e`, first released in 0.1.2, the tag is
`peguwire-device:` and only that tag is found or removed (`SshPairingMethod.Tag`); the 0.1.2 notes
ask people to delete older `peguwire-phone:` lines by hand.)

On the desktop a joined computer is one more computer in the window (ADR-0015): a `Machine` whose
connection is HerdrNet's `Carrier` (the same SSH carrier a phone uses) instead of a command. It is
listed in Settings › Connections beside the typed ones (name, badge and colour editable; *Forget*
instead of a command), reached at start like them, and waits for *Reconnect* after a loss.

## Phases

| Phase | What | Main files |
|---|---|---|
| A | One dialog, two sides: *Pair a device* replaces *Pair a phone* and the phone's *Pair…*; the + beside *Computers* opens it; words say "device" | `PairingDialogs`, `MainViewModel`, `MainView`, translations |
| B | The desktop joins a computer: a secret store on the desktop, the joined computers in settings, `MachineFactory` makes a carrier `Machine` for each, Settings lists them | `Fili.Peguwire.Ssh`, Desktop head, `MachineFactory`, `SettingsViewModel` |
| C | Live: this desktop lets the Debian VM's desktop in, and the VM's desktop joins this one (both directions), by the person's hands where a key is added | — |
| D | ADR-0014 amended (devices, not phones), README, CLAUDE.md | docs |

## Record

| Phase | Status | Verified |
|---|---|---|
| A | done (2026-11-10) | One dialog, **Pair a device** (`PairingDialogs.PairDevice`): *Let a device in* and *Join a computer* as tabs where a head has both (a scanned link opens on joining), else the one it has. The + beside *Computers* opens it (Settings where nothing pairs), as do the palette's single *Pair a device…*, the phone's + and its banner (`MainViewModel.RequestPair`, one `PairRequested`). On the desktop a line under it points to typed connections (*Add a connection…* opens Settings). Words say "device": the explanation, the name, the paired list, the scan and warning texts, and the phone's directions to the computer's dialog, in four languages. Tests: the + and the palette open it, the + opens Settings where nothing pairs; 249 pass; desktop, Android and browser heads build. Live (desktop, scratch settings, by-computer sidebar): the + opened *Emparelhar um dispositivo* with *Let a device in* and the connections line; nothing added. The desktop has no joining side until phase B |
| B | done (2026-11-10) | **The desktop joins a computer.** A joined computer is a saved connection carrying its pairing (`ConnectionProfile.Paired`: name, address, port, user, server key, id) and no command; its key is in the OS store beside the settings (`DesktopSecretStores`: DPAPI for the current user on Windows, one file per pairing in `keys/`; `secret-tool` on Linux where it is installed; none on macOS yet, so a Mac offers only *Let a device in*). `JoinedComputers` (the desktop's *Join a computer*): a code adds the connection (the same computer and account again replaces the key, keeping its name and badge; a name already taken gets a number), *Forget* removes it and its key, and each one is a `Machine` over the same SSH carrier a phone uses (`IJoinedCarriers`); with no key it fails saying so, never reaching this machine's core. Settings lists it beside the typed ones, the command box saying "paired: user@host", read-only; removing it there forgets the key when saved. Fixed on the way: the registry made computers only from connections with a command, and the SSH carrier let SSH.NET's own exceptions (an unreadable key, a refused key) through, which ended the supervisor's loop and left the computer "connecting" for good; every SSH failure is now a connection error in words, and a key the computer no longer accepts says it was unpaired there. Tests: joining, replacing, a taken name, forgetting, a key that cannot be kept, a bad code, the carrier with and without a key and with an unreadable one, Settings keeping the pairing, removal in Settings forgetting the key, the registry making the computer; 259 pass; desktop and Android build. Live (desktop, scratch settings): a made-up code to a port where nothing listens (no key added anywhere) joined: DPAPI wrote `keys/fake01.key`, the settings held the pairing without the key, the computer appeared with its badge, tried three times and said it did not answer; Settings showed it read-only; *Forget* removed the key file, the connection and the node. **Not yet:** a real computer joined (phase C) |
| C | done (2026-11-11) | **Both directions, live.** *Windows joins the VM*: the VM's *Let a device in* (address `127.0.0.1`, port `2222`, the host's forward) added its `restrict,command=` line and showed the code; on Windows (scratch settings and session) *Join a computer* took it, DPAPI kept the key, and the VM's core connected over SSH (`Connected to herdr-core 0.1.20 (peguwire-linux) at ssh dev@127.0.0.1`); a shell started on the VM appeared in the Windows sidebar with its badge and opened live. *The VM joins Windows*: Windows' *Let a device in* (`198.51.100.63:22`, an administrator account, so one UAC prompt, accepted by the person) wrote the key line; the VM's *Join a computer* took the code (key in the GNOME keyring through `secret-tool`) and connected (`… (the Windows computer) at ssh …@198.51.100.63`): the computer appeared with its badge, workspaces and agents, and a Windows terminal opened live on the VM. A layout made on Windows showed the VM's own terminal in its pane and said the panes on a third computer the VM does not reach were on "a computer this window does not reach". Fixed after: the code view left an empty band under the QR code (about 90 px on the VM), because `QrView` asked for 320 square but drew whole modules only (a long code: 113 cells of 2 px, 226); it now asks for the square it draws (tests). Found preparing it: a code always offered this machine's first IPv4 address and port 22, which a device behind NAT, a VPN or a forwarded port cannot use (the Debian VM's own is 10.0.2.15, unreachable from the host; the host reaches it at 127.0.0.1:2222). *Let a device in* now shows the address and port it offers, filled in and editable (`IPhonePairing.DefaultHost`, `Offer(name, host, port)`), with a line on what they are for, checked before anything is added. The VM runs this build (`~/pw17`, its own settings), with `libsecret-tools` and `gnome-keyring` installed and an unlocked login keyring in its desktop session, so it offers both sides; the sidebar tree indents per level (`14` pass 63) |
| D | done (2026-11-11) | ADR-0014 amended (devices, not phones; what was checked live; the line about agents and SSH keys removed, as the owner never made that rule), its index row says so; README: pairing as the way to reach another machine, typed connections for the rest, the phone heads reach a computer by joining; CLAUDE.md: the pairing rule covers both sides, the desktop's secret stores and the carrier. Tests: 262 pass. **Not yet:** the QR fix seen on screen (the running builds predate it); a real phone pairing (since: a real Android phone joined over the web gateway on 2026-11-30, design 22 §L step 4; an SSH pairing on a real phone is not recorded) |

## Decided (owner, 2026-11-10)

- **A desktop keeps a joined computer's key in the OS store, Windows first**: Windows DPAPI (current
  user); Linux the desktop keyring through `secret-tool` (libsecret), the key on one line (D105,
  `OneLineSecretStore`: an unencrypted GNOME keyring cannot read back a secret on several lines), and
  where there is none, joining says so and is not offered; macOS the Keychain, built when a Mac is at hand. Never a plain file.
- **Typed connections stay** beside paired computers: pairing is the easy way, a command stays for
  hosts reached another way (a jump host, WSL, a script). Both are listed together.
