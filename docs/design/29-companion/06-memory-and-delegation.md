# 06 — Memory, context and delegation (Stage 4)

**Status:** design, 2026-12-05. Decided in ADR-0026 (the words store) and ADR-0030 (proposals and
consent), both proposed.

## Memory

**What is kept** (D5, ADR-0026). `CompanionStore` keeps, on this device only:

- **Conversations:** for each turn, what the person saw: their words, the answer text, the brain's
  kind, the tool names used with their outcomes, the plan ids, and the usage the brain reported.
  **Tool arguments and tool results are not stored** (they can hold history or notes); logs never
  hold any of it (NFR-11).
- **Notes, written only by the person** ("shop-api tests need the db up"), each with its source
  (*typed* in the notes view, or *from conversation* when the person copied text from a turn) and
  when. A note from a conversation is shown to the person and editable before it is saved, keeps its
  *from conversation* mark, and is returned to a brain as untrusted data. **The brain has no tool
  that writes, edits or deletes a note** (a brain's text saved as a note could carry an injection
  back later).

**Nothing else.** No facts extracted about the person in the MVP: that needs F-A2-003's rule (the
companion's own words are never evidence about the person) and supersession (F-A2-014, F-A2-015)
first ([03](03-vision-and-scope.md), *Out of the MVP*). The person's words never reach labels, core
documents or logs (NFR-6), and agent reporting is unchanged (`AgentContractTests`).

**Where, per head:**

| Head | Where | Protection |
|---|---|---|
| Desktop | `companion/` in the app's local, non-roaming data folder (one store per device: one conversation can touch several computers, and each record names the cores it touched; the desktop's processes, one per core, share it under a file lock, as `settings.json` is shared), **beside** the logs folder, never under it (logs are kept 7 days and may go into a bug report), never beside the settings (which may roam) | current user only |
| Phone | the app's private data, **excluded from Android Auto Backup and device transfer** (and from iCloud backup later) | the platform's app sandbox |
| Page | the site's storage (as `SiteStorageMedium` keeps settings), under its own key | shared with nothing but Peguwire's page on that origin; **cleared whenever the browser clears the site's data**, said in the notes view |

**Plain text at rest** is a conscious residual risk ([09](09-security-and-privacy.md)): user-only
access on the desktop and the sandbox on the phone, no encryption of its own in the MVP.

**What the person can do:** view conversations; view, edit and delete notes; export both (one
readable file, the store's fields, to a place the person picks, and the app says it is a readable
copy); delete one or all.

**Deleting removes Peguwire's copy only.** No agent CLI was found to offer a command that forgets a
session ([01](01-brain-feasibility.md), finding 6: Claude's `--no-session-persistence` keeps nothing,
but then nothing can resume). The app says where the agent keeps its own sessions, and that a BR2 or
BR3 provider keeps what it received under its own terms (threat T15).

## Context per brain

| Brain | Who holds the conversation | What Peguwire sends |
|---|---|---|
| BR5 | nobody (code) | nothing leaves |
| BR1 | the agent (session id; resume, D17), except that a turn after a release of notes or history starts a new session (D32) | the person's words; tool results the agent asks for |
| BR2/BR3 | Peguwire | the person's words and answers of the **last 10 turns** (provisional), plus this turn's tool results |

**Notes and history are pulled, never pushed.** The brain asks for them with `peguwire_notes` or
`peguwire_history`; Peguwire never adds them to a turn by itself. **For BR2/BR3, a C3 or C4 result
stays in the turn it was consented for** (BR1: see *Consent inside a turn*): the window drops it
afterwards, **and the brain's answer in that turn too**, replaced by "(an answer that used your
notes)" in later windows, since an answer may quote or summarise what it was given (taint is not
washed out by a summary). Test: a canary inside a released note is absent from every later request,
result and answer alike.

Tool results carry numbers and ids from what agents reported (state, kind, usage, session ids,
advice kinds) and names. **A terminal's own name is never sent or spoken**: it is whatever its
creator set, and an agent can set it (`hc run --name …`) to any text, a secret it read included. Names
in tool results and in spoken text are the person's override from the layout document, or the
sheep's name the person gave it, or else "terminal n"; never the core's name. They pass FR-30's
character rule (letters, marks, digits, punctuation, symbols and ordinary spaces only, normalised;
no format, private-use or tag characters), are capped at 64 characters (provisional) and are marked
untrusted (threat T1).

**The sidebar's names (D77).** The sidebar shows the core's name, which a brain never sees, so a person asking
about `build-watch` was not understood. When the person's own words hold a sidebar name as a whole word (three
characters or more, at most five), Peguwire adds a line of its own saying which terminal it is (`"build-watch" is
terminal 35`), quoting the person's typing, never the sidebar's text: a core name the person did not type still
never goes. The other way, the panel shows an answer's "terminal 35" as "build-watch (terminal 35)" when exactly
one terminal has that number and its name passes the character rule; on screen only, never sent, spoken or stored.

**Earlier questions (D77).** A brain that takes them is given, with each question, the conversation's last three
questions and its own answers to them (each capped), so a follow-up ("beside terminal 35") follows the question it
answers. Only what already went to that destination goes again. An answer from a turn that read the notes or the
history is left out, since a card shares them for that turn only. BR5 (it matches the words) and BR6 (its fact
check traces names to this turn's tools) get the words alone. The store still keeps the words as typed.

## Consent inside a turn

Consent for C3 and C4 (D28) cannot be checked before the turn, because the brain asks for them
mid-turn. **The check sits in the tool layer**: before `CompanionTools` returns a C3 or C4 result to a
brain whose data leaves the device, it asks `PathConsent`. The person is asked in the conversation
(a consent card in `CompanionView`, on whichever head the turn runs; in a spoken conversation the
question is spoken and answered by the dialog's button, never by a spoken "yes"). If the person says
no, or does not answer within 60 seconds (provisional), the tool returns "not shared" and the turn
continues without it. Test: a brain-initiated `peguwire_notes` call with consent refused returns
nothing.

**The card shows what would leave**: the exact notes or history entries the tool would return (capped
as every result is, 20 items and 16 KiB, [08](08-agentic-and-integrations.md)), with where they go.
Test: the card's items equal the result returned. **A "yes" covers only the items it showed.** A
later call in the same turn whose result holds only items already shown reuses it; one that would
return anything else needs a new card, and **at most two cards per turn** are shown: a further call
that needs one gets "not shared", so a brain cannot wear the person down. A "no" is reused for the
rest of the turn. Test: after a card allowed "shop-api", a call for "token" asks again, and after two
cards it returns nothing. **The turn's clock stops while a card waits** (FR-33), so a careful reader
never loses the turn; the 60-second card timeout is set below the agent's own MCP call timeout,
which is measured at implementation.

**BR1 keeps what it received** in its session at the vendor, and a resumed turn would resend it. So
**after a turn that released notes or history, the next BR1 turn starts a new agent session** (D32):
nothing released is resent unasked. The card says so ("<vendor> keeps it with this conversation; the
next turn starts afresh"), and the conversation shows where the new session began. Test: after a
release, the next turn's start carries no resume id. What the vendor keeps of the earlier session is
under its terms (T15).

## Briefing

`BriefingBuilder` (BR5) builds the briefing from the mirror, `HistoryArchive` and `AdviceLog`, with
no brain:

| Section | Source |
|---|---|
| finished since you were last here | history entries whose turn ended after the window was last in front |
| ended, and how | terminals finished or ended, with the reported state before it |
| waiting for you | terminals needing the person, longest first |
| usage resets | `AgentReport.RateLimitedUntil` and usage windows that reset since |
| open advice | `AdviceLog` kinds still open (start fresh, may be stuck, shared tree) |

With a brain, the person may ask for it in prose; the list stays the source, and history sent to a
cloud brain asks first (C4). The briefing is offered by a passive badge, never a remark (D23, FR-18).

## Delegation

**Four verbs** (F-CP-003, concept): ask (a proposal to start), status (read tools), answer (a
proposal to send), stop (F9, and the confirmed *End* that already exists). The companion never ends
a terminal; *End* stays the person's, through today's confirmation (ADR-0009, FR-22).

**Picking an agent** (FR-5). Code, not the brain, chooses among the agents set up on the target
computer:

1. agents whose reported usage limit is not reached (`AgentReport.RateLimitedUntil` in the past);
   an agent that never reported, or whose last report is older than its usage window, is
   **unknown**, shown as such and picked only if the person chooses it;
2. among those, the fullest remaining window first, then the agent the person used last for that
   project (`ProjectId`), then the person's default;
3. none available: the proposal says so and names the earliest reset.

The brain may suggest an agent by name; the picker accepts it only if rule 1 holds. Unit-tested.

**Starting** (`peguwire_propose_start`). The brain never sees or names a folder: tool results carry
no paths. The plan names the **computer** (this one or another shown computer's core) and **a
terminal or project id** the brain saw in a result; code resolves the folder from the terminals of
that computer the person has opened (history holds project ids, never paths, so it is no source),
and *New terminal* shows the folder to the person. An id that resolves to no folder is refused. The
agent is picked by code, and the task text is at most 500 characters (provisional), passes FR-6's
character rule and is shown whole, without scrolling. *New terminal* opens filled in, **with no
default button**, so Enter does not start it; nothing starts until the person presses *Start*. The
agent's start command goes through `MainViewModel.CommandLine`, and a task text the shell would read
as more than text is refused (null), not escaped by guess.

**Answering** (`peguwire_propose_answer`). The plan is bound to the terminal's address, its start
time and the agent record's report sequence (`Seq`), and states whether Enter follows. **The agent
record is a hint, never proof**: any program in the terminal can write one (OSC 7501, `peguwire
report`, `hc label`). At confirmation, the app re-reads the terminal live (`terminal.get`, never the
mirror) and refuses unless an agent record still reports it as **needing the person** with the same
`Seq`; on this computer it also confirms an agent process under the shell (`ILocalProcesses`; Herdr
Core's `foreground` is always the shell on Windows, so it cannot tell) and refuses Enter where none
is found. On another computer no process can be confirmed: the dialog says so and only its button
confirms. **The dialog shows the terminal live**, as the app already draws it, so the person sees the
question being answered (read by the app for the person, never given to a brain, D22), and says the
agent "reports itself as <agent>". The text passes FR-6's character rule: letters, marks, digits,
punctuation, symbols and ordinary spaces only, normalised (NFC); no control, escape, format
(zero-width, bidirectional), private-use or tag characters; no line break; at most 500 characters
(provisional); Enter is sent only if the plan shows it; the bytes typed equal the text shown
(tested). **A permission or approval prompt** (the reported kind) is answered only through the
dialog's button, never by a typed or spoken confirmation (D33). This is typing into an agent, not a shell command line, so it does not use
`CommandLine`'s shell rule. Never `force` (CLAUDE.md). Tests: agent exited, target working, an
escape, a line break, a zero-width and a tag character in the text, a forged record with no agent
process, a permission prompt confirmed by voice (refused).

## Failover

A brain that fails or hits its limit ends the turn with a typed failure in words, and BR5 answers
what code can ([01](01-brain-feasibility.md) § The contract; threat T4). No silent switch to another
brain or a cloud path (D20).

**Cost and limits.** Each turn shows the usage its brain reports (tokens, premium requests, quota),
never an estimate it did not give; a figure the brain itself calls an estimate (Claude's
`total_cost_usd`) is labelled an estimate (FR-11). **On a BR1 subscription, companion turns spend
the same quota as the person's working agents**: the companion keeps a daily turn budget (30 turns,
provisional; self-tests are counted but never blocked by it), shown beside the agents' usage, and stops at it with a notice.

## Later

A watch ("tell me when t3 is done") keeps state between turns and is designed after the MVP. A
coding agent on a paired computer from a phone (`hc exec`, whole answers) comes after the MVP (D27),
reading the core only and keeping proposals out of core documents.

**Copilot review:** batch 2 (see the gate table in [00-map](00-map.md)); Stage 5 findings in
[reviews/stage5-adversarial.md](reviews/stage5-adversarial.md).
