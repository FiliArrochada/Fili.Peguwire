# 0026 — The companion's words are kept on the device, apart from settings and logs

**Status:** proposed (2026-12-05). Nothing is built. From the companion study's Stage 4
(`docs/design/29-companion/06-memory-and-delegation.md`); open to review until the companion's design
is approved.

**Decision ID:** ADR-0026.

**Context.** Until the companion, Peguwire kept no one's words: agent reporting carries numbers and ids
only, logs hold no terminal bytes, labels and core documents hold no text an agent wrote. A companion
has conversations, and the owner asked that it remember notes the person gives it (D5 in
`docs/design/29-companion/register.md`). ADR-0025 left the limits of that new kind of data to an ADR
of its own; this is it.

**Problem statement.** Where and how are a person's words kept, so that they never reach places that
travel (roaming settings, logs that go into bug reports, core documents other devices read, phone
backups) and the person stays in control of them?

**Decision drivers.**

- The rule "logs, labels and core documents hold numbers and ids only" stays as it is (NFR-6, NFR-11).
- Cloud paths are opt-in and off by default (D20): a backup that uploads the store would be a cloud
  path nobody turned on.
- The person can see, export and delete what is kept (D5).
- Text a brain wrote must not come back later as something the person said (a stored injection).

**Decision (selected approach).**

- **`CompanionStore` keeps two things:** conversations as the person saw them (their words, the
  answer, the brain's kind, tool names and outcomes, plan ids, reported usage; **never tool arguments
  or tool results**), and **notes, written only by the person**. A note copied from a conversation is
  shown and editable before it is saved, keeps a *from conversation* mark and goes back to a brain as
  untrusted data. No brain tool writes, edits or deletes a note.
- **Where, per head:** on the desktop, `companion/<core id>/` in the local, non-roaming data folder,
  beside (never under) the logs and never beside the settings, current user only; on the phone, the
  app's private data, excluded from Android Auto Backup and device transfer (iCloud backup later); on
  the page, the site's storage under its own key, which the app says is cleared with the site's data.
- **The person can** view conversations, view, edit and delete notes, export both to a place they pick
  (a readable copy, said so), and delete one or all. **Deleting removes Peguwire's copy only**: no
  agent CLI offers a command to forget a session, so the app says where the agent keeps its own and
  that a provider keeps what it received under its terms.
- **Nothing else is kept** in the MVP: no facts extracted about the person.

**Amended 2026-12-17 (D76): outside the install.** On Windows the data folder named above is also where the app is
installed, and Velopack's installer, run again over an install, deletes all of it, as its uninstaller does. The
desktop's folder there is `%LocalAppData%\Peguwire Companion`. It stays after an uninstall, which the guide says. A run
with `--settings` keeps its own beside that file, as it does its keys.

**Alternatives.**

1. Keep conversations in the settings file.
2. Keep them in a core document, so every device sees them.
3. Encrypt the store with a key in the platform's secret store.
4. Keep nothing: every conversation is forgotten when the window closes.

**Trade-offs.** A store on each device means a phone and a computer do not share a conversation. In
return, nothing the person says travels without them choosing it. Plain text at rest is weaker than an
encrypted store, but user-only access and the phone's sandbox already protect it, and encryption would
add a key to lose with no protection against the person's own account.

**Rejected approaches.**

- *The settings file*: it may roam, and several windows rewrite it.
- *A core document*: every device and every agent that can read the core would read the person's words,
  and core documents are numbers and ids only.
- *Encryption in the MVP*: deferred, not ruled out; listed as a residual risk.
- *Keep nothing*: notes are what the owner asked for (D5).

**Consequences.**

- A new folder per core on the desktop; a backup exclusion rule on Android; a site-storage key on the
  page.
- The canary-phrase search (T10) must also find nothing in logs, labels, core documents, the settings
  file and the phone's backup.
- Facts about the person need a later ADR, after a rule that the companion's own words are never
  evidence about the person.

**Security implications.** Plain text at rest is an accepted residual risk
(`09-security-and-privacy.md` § Residual risks). Stored notes are returned to a brain as untrusted
data, and only the person writes them. Tool results, which can hold notes and history, are never
stored. Export writes a readable copy where the person chooses, and says so.

**Performance implications.** Negligible: small JSON files, written at a turn's end. A history window of
the last 10 turns (provisional) bounds what a BR2/BR3 turn sends.

**Reversibility.** High before release. After one, the folder name and the export format are read by
later builds, so they are frozen once published; adding encryption later is a migration on open.

**Review outcome.**

- **Copilot:** reviewed with `06-memory-and-delegation.md` in Stage 4 batch 2 (findings B2-6, B2-7,
  B2-8, B2-11, B2-13, all fixed in the text), and this record in batch 5 (findings fixed, re-checked by Copilot in validate round 1; see the gate table in
  `docs/design/29-companion/00-map.md`).
- **Claude:** checked against the brief's fields; every one is filled.
- **Owner:** pending, with the companion's design (Stage 6).

**Outstanding uncertainties.**

- ~~Whether app state from Peguwire's tools is covered by a path's consent~~ (register, Q26). *Answered
  by D30: covered by the path's one consent.* It is never
  stored either way.
- iOS backup exclusion, designed when the iOS head is.
