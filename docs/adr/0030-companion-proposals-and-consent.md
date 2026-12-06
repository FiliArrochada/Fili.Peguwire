# 0030 — The companion proposes; the person confirms; consent is asked per path and per data class

**Status:** proposed (2026-12-05). Nothing is built. From the companion study's Stages 2–4
(`docs/design/29-companion/06-memory-and-delegation.md`, `09-security-and-privacy.md`); open to review
until the companion's design is approved.

**Decision ID:** ADR-0030.

**Context.** The owner decided that anything the companion would change is a proposal the person
confirms (D7); that approvals given in conversation are checked against the person's own words, beside
the dialog and never replacing it (D21), and narrowed to a short answer that is not a permission
prompt, given right after the read-back and recognised locally (D33); that a turn after a release of
notes or history to a BR1 brain starts a new agent session (D32); and that cloud consent is per path, asked again when where the
data goes changes and each time more than the person's words would be sent (D28). Peguwire already
types into an agent only after a confirmation showing the exact plan (CLAUDE.md, design 22 D11).

**Problem statement.** How does a brain's wish to start an agent or answer one become an action
without the brain ever acting, and how is the person asked about what leaves the device without
being asked so often that asking means nothing?

**Decision drivers.**

- The brain can never confirm, and nothing it says counts as the person's words (F-CP-005).
- Text typed into the wrong terminal, or into a shell, is the worst outcome (threat T9).
- A spoken "yes" cannot tell the person from a television.
- Consent must show what leaves, and must not tire the person into approving everything.

**Decision (selected approach).**

- **`ProposalBook`** keeps each plan bound to its exact text and target, under a plan id (a random
  128-bit value from the platform's cryptographic generator) and the plan's hash, in memory only (an
  app restart drops every proposal), at most 3 pending, each expiring after 2 minutes (provisional). Today's dialogs show it word for
  word, with **no default button**.
- **An answer** is bound to the terminal's address, start time and the agent record's `Seq`. The
  record is a hint (any program can write one): at confirmation a live re-read must still show it
  needing the person, and on this computer an agent process under the shell is confirmed
  (`ILocalProcesses`) or Enter is refused; on another computer (every terminal a phone answers
  included; D35) only the button confirms, and the
  dialog says no process could be confirmed. The dialog shows the terminal live. FR-6's character
  rule (no control, escape, format, private-use or tag characters, no line break), at most 500
  characters, Enter only if shown. **A start** names the computer and a terminal or project id, never
  a path; code resolves and shows the folder, and the command goes through `MainViewModel.CommandLine`
  (FR-32).
- **`ConsentGate`** (D33): a conversational approval counts only for a short answer (40 characters or
  fewer) to a waiting agent whose question is not a permission or approval prompt, with exactly one
  proposal pending, as the next input after its read-back (the app's own words naming the terminal,
  the text and whether Enter follows), with the terminal shown live, through the person's own input
  (typed, or recognised on the device; never cloud speech), matching a
  confirmation word in the app's language (no bare "ok"), bound to the hash, used once. Everything else
  needs the dialog's button.
- **`PathConsent`**: each brain or cloud speech path is off until turned on, naming its destination
  and data classes; asked again when the destination changes. Notes (C3) and agent history (C4) are
  asked in the tool layer each time a tool would return them to a brain whose data leaves the device,
  by a card showing the items; a "yes" covers only those items, a "no" holds for the turn, at most
  two cards a turn, "not shared" on refusal or 60 s of silence, the turn's clock paused while a card
  waits. For BR2/BR3 neither the released result nor the answer that used it is resent in later
  turns; for BR1 the next turn starts a new session (D32). App state (C2) is covered by the path's
  consent (D30).
- **The companion never ends a terminal** (FR-22): *End* stays the person's, through today's
  confirmation (ADR-0009).

**Alternatives.**

1. Every proposal confirmed in conversation.
2. Consent per turn for anything leaving the device.
3. Consent once per path, with nothing asked again.

**Trade-offs.** The person presses a button for every start and for every answer but a short one to
a plain question (D33), and answers a card when notes or history would leave; a BR1 conversation
loses its agent-side context after a release (D32). In return no brain text can act, and nothing beyond the person's words and the app state
named on the path's consent screen (D30) leaves without being seen.

**Rejected approaches.**

- *Conversational approval for everything*: AILIS's failure mode (`02-assessment.md` §5); speech
  cannot tell who spoke.
- *Consent per turn*: a question at almost every turn becomes a reflex (D28 chose per path).
- *Once per path only*: notes and history would leave unseen (D28 (c)).

**Consequences.**

- `ProposalBook`, `ConsentGate` and `PathConsent` are code in `Fili.Peguwire.Companion`, unit-tested;
  views (the dialog, the consent card) stay in the app (ADR-0025).
- Plan ids and hash formats are frozen once published.

**Security implications.** This is the companion's action boundary. Residual risks: the person
confirms the wrong plan; a spoken confirmation from another voice, limited by D33's scope; a BR1
agent's vendor keeps what was released in that session under its terms (not resent, D32); an agent
record on another computer cannot be checked against a process.

**Performance implications.** None material: in-memory plans and a hash per confirmation.

**Reversibility.** High before release; after it, plan id and hash formats are frozen.

**Review outcome.**

- **Copilot:** reviewed with `03`–`06` in Stage 4 batches 1–3 (B1-2, B1-3, B1-11, B2-1, B2-2, B2-10,
  B3-1, B3-2, fixed in the text), and this record in batch 5 (findings fixed, re-checked by Copilot in validate round 1; see the gate table in
  `docs/design/29-companion/00-map.md`); the Stage 5 adversarial review's findings in
  `docs/design/29-companion/reviews/stage5-adversarial.md`.
- **Claude:** checked against the brief's fields; every one is filled.
- **Owner:** pending, with the companion's design (Stage 6).

**Outstanding uncertainties.**

- ~~Whether app state needs its own ask~~ (register, Q26). *Answered by D30: no.*
- The provisional numbers (expiry, pending count, text length, card timeout), tuned in the acceptance
  runs.
