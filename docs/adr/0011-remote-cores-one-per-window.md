# 0011 — Remote cores: one per window, reached by a command, reconnected only on request

**Status:** accepted, amended by [0015](0015-every-computer-in-one-window.md) and
[0016](0016-ssh-asks-through-the-app.md) (2026-11-08); built in 0.1.0.

**One core per window is replaced by [0015](0015-every-computer-in-one-window.md)** (2026-11-10): the
desktop window shows every computer; profiles, reaching a core by a command and reconnecting only on
request stand. [0016](0016-ssh-asks-through-the-app.md) (2026-11-12) lets ssh ask its questions
through the app. The Remote Desktop exception below shipped in 0.1.2. Proven from Windows against hc 0.1.18 in a Debian VM over
`ssh … hc connect --session …`: list, attach, typing, the layout document made by the Linux app
shown here, a cut line held in *Disconnected* with no new `ssh` for 20 s, *Reconnect* reattaching;
the core's own machine (`loop/t1`) listed, attached, shown unreachable and dialled again on request.

**Context.** Herdr Core reaches other machines two ways: the person runs a client against a remote
core (`ssh box hc connect`, the protocol on stdio), or a core adds machines itself
(`hc machine add`), whose terminals join its list as `machine/tN`. `hc connect` starts a stopped
core, and hc offers no way to ask "is one running?" without starting it: even `hc server status`
starts one (tried in the VM). Over a command there is no socket to probe either, so from the app a
dropped line and a stopped core look the same. ADR-0009 says a viewer never starts a stopped core on
its own. A Linux core started over SSH also stops when that login ends unless lingering is on (hc
says so).

**Decision.**

- **Profiles**: a name and a command line (`settings.json`, per device), split like a shell into
  arguments and run without a shell. A window shows one core: `--profile <name>`, or *Start with*
  in the settings; the palette opens any other profile (or this machine, `--local`) in a new
  window, a separate process. No in-window switching: every view model holds one connection.
- **The SDK runs the command** (`HerdrOptions.Command`) instead of its local transports. It may
  start a core, so it runs by itself only for the first connection; after a loss the supervisor
  waits in `Disconnected` and runs it again once per explicit `RetryNow(startCore: true)` (the
  banner's *Reconnect*, which says it may start Herdr Core there). The same now holds for
  `Transport = HcConnect`, which had reconnected on its own. **One exception** (owner,
  2026-11-18): a computer reached through an open Remote Desktop session (ADR-0019) is dialled once
  more by itself when that session appears (`CarrierWatch`, over `IReachableCarrier`, which looks
  at its local pipe and dials nothing), whether before its first connection or after a loss. Only
  on that change: a computer whose session is there but which fails for another reason, a stopped
  core among them, still waits for *Reconnect*. Peguwire usually starts before the Remote Desktop
  window; without this, its first tries were spent and the person had to ask. Checked live with
  mstsc to a Windows VM: started after Peguwire had given up, and closed then opened again; both
  times the computer came back with nothing pressed. **A second exception** (owner, 2026-11-30,
  shipped 0.3.0): a phone whose connection was lost while Peguwire was in the background dials each
  waiting computer once when it comes back to the front (`ResumeReconnect`): exactly one attempt per
  computer per return, a loss noticed within 20 s after included (D110).
- **Machines** a core added are shown, not managed: a sidebar section from `machine.list` (read on
  connect and every 10 s: no event announces machine changes), with *Reconnect*
  (`machine.connect`) on an unreachable one. Adding, renaming, logging in and removing stay with
  `hc machine`.
- Remote-aware details: the new-terminal folder starts empty on a remote core (the core uses the
  login's home) and has no local picker; a remote core never shows the "install hc" banner; a
  command's description in logs and messages names only the program, never its arguments (key
  paths, hosts, passwords).

**Consequences.** A dropped SSH line needs one click to come back; in exchange a core someone
stopped stays stopped. Each window is a process, so `settings.json` is now written by several:
the store re-reads the file before every write. SSH must log in without asking (key or agent); a
password prompt has no terminal to appear in. (Replaced by ADR-0016, 2026-11-12: ssh asks through
the app.)

**Alternatives.** Reconnecting automatically after a loss (starts stopped cores: rejected by
ADR-0009); probing the remote socket path over SSH before reconnecting (OS-specific paths, a stale
socket looks alive, still a second command); several cores in one window (every view model and
the layout store assume one connection: a larger change for little gain over a second window).
