# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Agent history keeps more about each session.** Every session in the history now says how it
  began (a new start, a resume, or a fresh start from Peguwire, with the session it replaced), the
  context of its first request, what its turns carried in total, how long its turns took and which
  models ran them, and which project it worked in, as an id that never names the folder. Peguwire
  can later use this to show whether starting fresh saved anything.
- **Pairing tries the code before keeping it.** Pair now connects once first. When that fails, it
  says at which step it stopped (finding the computer, reaching it, checking it is the right one,
  being let in, or opening Herdr Core), what to check, and what was tried. *Copy details for help*
  copies a plain summary without your account, key or token. *Save anyway* keeps a computer you
  know is only asleep.
- **Peguwire keeps a small log of its own.** Each run writes warnings, and how pairing and
  connections went, to a file in your local app data (`Peguwire/logs`). Each file is at most 1 MB,
  and all of them together at most 5 MB, for a week. It never holds what your terminals show, your
  keys or your tokens, and your home folder and account name are written as `~` and `<user>`. Settings › General › Log turns on a detailed log at once, no restart needed
  (or `--log-level detailed` for one run). It opens the log folder, and *Copy diagnostics* copies
  the version, your computers with their addresses and the log's last lines, ready to paste where
  you ask for help.
- **Giving access says which network the address is on.** Under the address, Pair names its
  adapter (Wi-Fi, a cable, a VPN) and, on Windows, whether that network is private or public. On a
  public network it warns before you make a code: Windows lets no SSH in from there by default.
  Each of this computer's addresses is a button that fills the box. It also warns when the SSH
  server's settings (DenyUsers, AllowUsers, AllowGroups) would turn your account away.
- **Pair reads Windows Firewall instead of guessing.** The note under the address says whether
  the firewall actually lets SSH in from that network, whatever kind it is, and from whom.
- **While a code waits, Pair says what the SSH server saw.** On Windows it reads the server's
  own log: the other device reached it and was let in, or its key was refused, or it asked for an
  account this computer does not have. After 20 seconds with nothing at all, it says the
  connection stops before it gets here, and what to check.
- **The reporter on each computer keeps itself up to date.** When Peguwire connects to a computer
  where an agent was set up to report, it replaces its own reporter there with the one it ships,
  if that one is newer. The agent's settings are not touched.

### Improved

- **The cue to start fresh is more honest.** "↻ ≈ …" now names what a new session sends with its
  first request, before any work (until an agent's history has that, it still uses the size after
  the first turn). It counts what the prompt cache already makes cheap, and shows only when writing
  the handoff and starting again pays back within about 20 requests; its tooltip and the
  confirmation say after how many.
- **Start fresh shows exactly what it will type.** Its confirmation now quotes, word for word, the
  request it types into the agent, the command it starts in the new terminal, and the request to
  read the handoff, and does exactly that once you confirm. Each is set apart in a framed box in the
  terminal's font, under a line saying where it goes, so it reads as what is typed rather than as
  the dialog's own words.
- **Each agent that needs you gets a notification of its own.** Several at once no longer share one
  that the next would replace, a click opens that agent's terminal, and once you answer it (here or
  on another device) its notification goes away.
- **The sidebar remembers what you folded.** A folded list of computers or workspaces, or a folded
  agents list, stays folded the next time Peguwire opens on that device.

### Fixed

- **A computer that cannot be reached says why under its name**, not only in a tooltip, and a screen
  reader says it too. "No route to it" is now told apart from "no answer".
- **A saved connection whose command fails says why in words.** Instead of ssh's raw output, the
  banner says the computer turned the key away, its host key changed, its name is unknown, it did not
  answer, or `hc` was not found there, with what to check, and quotes the command's last line.
- **SSH pairing offers the port your SSH server really listens on**, read from its settings, instead
  of always 22.
- **A pairing code whose name or address carries a hidden character or line break is refused**, so
  it cannot fake a line in the log or in the details you copy.
- **An agent's numbers are no longer lost or reset when two of its updates arrive at once.**
  The reporter keeps every update, labels the terminal in order, and never leaves a half-written
  record behind.
- **Copilot's last turn and a Claude turn that another hook held back each count once.**
- **The reporter never answers an agent.** A hook call it cannot serve (an agent set up by a newer
  Peguwire) now exits quietly instead of printing its usage to the agent, and no hook call or
  wrapped status line can hold the agent for long.
- **On Linux the reporter keeps its records in your own folder**, no longer in the temporary
  folder every user shares.
- **Start again and Start fresh never type a command a shell could misread.** In Command Prompt a
  quote, `%` or `!` in an argument could have run something else, and in PowerShell a curly
  apostrophe (as in the French read request) ended the argument early; such a command is now
  refused with a message, and nothing is started.
- **Backups of an agent's settings stay private and few.** On Linux and macOS they are readable by
  you alone, and only the newest three per agent are kept.
- **Setting up reporting again never writes over a file you changed meanwhile.** OpenCode's plugin
  and Copilot's hooks file, which Peguwire writes whole, are now checked like every other file:
  changed since Peguwire showed you the change, or there when it was not before, nothing is written.
- **System notifications come back after a failure.** On Windows and Linux, one notification the
  system refused (its notification service restarting, say) turned them off until Peguwire was
  restarted, while Settings still showed them on; Peguwire now tries again a few minutes later.
- **The device's history keeps a resumed session beside its earlier copy** instead of replacing the
  fuller one.
