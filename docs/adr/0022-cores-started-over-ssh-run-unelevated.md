# 0022 — a core started over SSH runs without the administrator's rights

**Status:** accepted (2026-11-28); built in 0.3.0.

Amends [0014](0014-phones-pair-over-ssh.md) (the key line a paired device gets) and applies
[0009](0009-viewers-never-end-programs.md) to restarting a core. `hc connect` unelevated too
(amendment of 2026-11-29) shipped in 0.3.0; the helper's path without a junction (amendment of
2026-12-03) in 0.4.1. Proven on Windows 11 (OpenSSH for Windows, its DefaultShell
PowerShell, hc 0.1.21) with a test key in `administrators_authorized_keys`: over an elevated SSH
login the helper started a scratch core unelevated, `hello` came back through it, and after the
login ended the core answered an ordinary desktop shell and ran a terminal.

**Context.** A phone paired over SSH runs `hc connect` through the computer's sshd. On Windows, sshd
gives an administrator's login the full, elevated token: UAC filters only interactive logons, and the
login's token has no filtered twin. When no core runs (a phone connecting after a restart, before
anyone logged in), `hc connect` starts one from that login, and Herdr Core labels the pipe of a core
whose token is elevated High integrity, on purpose, so an ordinary program cannot drive it. The
person then logs in, and Peguwire (and `hc` in any normal terminal) is turned away with "access
denied" until that core stops, which only an elevated program can ask. Herdr Core refuses an elevated
SSH start while the same user has a desktop session, but not before anyone has logged in, which is
exactly the case after a restart.

**Decision.**

- **An administrator's key runs a helper, not `hc connect`.** On Windows, when the key line goes to
  `administrators_authorized_keys`, it is `restrict,command="<helper> --hc <hc> --session <s>"`, where
  the helper is `Fili.Peguwire.HcConnect.exe`, a console program beside the app (when installed, one
  NativeAOT file kept at `<local app data>\PeguwireBridge\Fili.Peguwire.HcConnect.exe`, a path updates
  never break or lock; see the amendment of 2026-12-03). Elsewhere, and for a user who is not an
  administrator, the line stays a bare `hc connect`: those logins are never elevated.
- **The helper starts a missing core unelevated, then relays `hc connect`, unelevated too.** Run
  elevated, it first starts `hc server start` (which leaves a running core as it is) on a restricted
  copy of its own token made as UAC makes the filtered one: `CreateRestrictedToken` with `LUA_TOKEN`
  and the most privileges dropped, Administrators and "local account and member of Administrators"
  deny-only, then Medium integrity, the user as owner and a default DACL open to the user and SYSTEM.
  Windows reports that token as not elevated, which is what Herdr Core reads. Then it runs
  `hc connect` on the same kind of token (amendment, 2026-11-29, owner: "connecting via ssh to herdr
  core after a reboot shouldn't be elevated"), on pipes it owns, the child inheriting those three
  handles and nothing else (`PROC_THREAD_ATTRIBUTE_HANDLE_LIST`), and copies bytes both ways. Of
  everything a device's login sets going, only the helper keeps the administrator's rights, and it
  only copies bytes. If either unelevated start fails it says so on stderr and goes on as it is: a
  failed core start leaves `hc connect` to do what it always did, a failed connect start runs
  `hc connect` elevated, which beats no connection.
- **A console program of its own.** sshd runs the key's command through the account's shell, cmd or
  PowerShell (`HKLM\SOFTWARE\OpenSSH\DefaultShell`), and PowerShell neither waits for a GUI-subsystem
  program like the app nor gives it the session's input and output: run as a mode of the app, the
  login ended at once and nothing ran.
- **A locked-out core is offered a restart, behind a confirmation.** When this computer's core
  answers with "access denied" from a pipe that exists (`ICoreLockout`, the desktop on Windows), the
  banner says the core runs as administrator and its button is *Restart Herdr Core here*. After a
  yes, one elevated step (Windows asks) runs `hc server stop`, and under the same prompt gives the
  administrators' file's device lines the helper; then `hc server start` runs as the person. Its
  programs end (kept terminals come back as shells), which the confirmation says (ADR-0009).
- **Where it lives.** The helper is `src/Fili.Peguwire.HcConnect`, referenced by the desktop so it
  ships beside it; `pack.cs` builds it into `hcconnect/` and `BridgeCopy.HelperExecutable` names the
  copy a key line runs. Unelevated starts go through `Unelevated.Start`. The lockout is
  `ICoreLockout` (`ElevatedCoreLockout` on Windows), and the restart's rewrite of older device lines is
  `AdminKeysScript.SetCommand`. Why the restricted token: an administrator's SSH token has elevation
  type *default* and no linked token, and a Safer "normal user" token still reports
  `TokenIsElevated`, so Herdr Core asks for a High pipe label a Medium token may not set (`core.log`:
  ERROR_PRIVILEGE_NOT_HELD).

**Proven again for the amendment** (2026-11-29, Windows 11, OpenSSH for Windows 10.0p2, hc 0.1.21):
a throwaway key in `administrators_authorized_keys` ran the dev build's helper on a scratch session
with no core; over that elevated login both the core it started and `hc connect` ran in session 0
at Medium, not elevated, while the helper itself stayed elevated; `rpc.discover` came back through
the relay, and a normal desktop `hc` reached the core.

**Amendment, 2026-12-03: the helper's path has no junction in it.** At first a key line ran the
helper from the app's bridge copy through the `PeguwireBridge\current` junction. On a managed
Windows 11 a paired device then got "not recognized": over sshd's elevated login (High integrity,
network logon) the junction and the copy behind it were both there, and the helper read straight
from the copy, but the helper through the junction was not found. Windows' protection against
following a junction made at a lower integrity was on there (the test VM had it off). The helper is
now built as one NativeAOT file (`build/pack.cs`, into `hcconnect/` beside the app), and the app puts
it at `PeguwireBridge\Fili.Peguwire.HcConnect.exe` itself whenever it differs (`BridgeCopy`,
`FileSwap`): Windows refuses to delete a running program but lets it be renamed, so one a device is
running is moved aside and removed later. Lines written before this are not rewritten (nothing is
released as 1.0 yet): those devices are paired again.

**Consequences.** A phone may connect first after a restart and the desktop still reaches the core.
A core that does run elevated (started from an elevated terminal) now turns a device away as it
turns the desktop away, since its `hc connect` is no longer elevated: the banner's *Restart Herdr
Core here* mends both.
That core runs in the SSH login's session, so a program in one of its terminals that opens a window
shows it nowhere, and the login has no network credentials (S4U): the same as any core started over
SSH. Devices paired before this keep the bare line until the first restart from the banner rewrites
them, or until they are paired again. A key line now depends on the app being installed (its bridge
copy); uninstalling the app leaves such a device unable to connect until it is paired again. A path
with spaces in the line is quoted for cmd, which PowerShell as DefaultShell would not run (true of
the bare line too).

**Alternatives.** A Safer "normal user" token (`SaferComputeTokenFromLevel`): it keeps the token
reported as elevated, so Herdr Core asks for a High label a Medium token may not set (seen:
ERROR_PRIVILEGE_NOT_HELD). The login's linked token: there is none. The helper as a mode of the app
(see above). A shell-specific command line (`start /wait …` for cmd, `Start-Process -Wait` for
PowerShell): breaks when the DefaultShell changes. Only the restart, with no helper: every restart
of the computer would lock the desktop out again. Fixing it in Herdr Core, which would serve every
client: proposed upstream, out of this repo's hands.
