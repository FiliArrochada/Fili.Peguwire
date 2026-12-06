# 0027 — One brain contract, and BR5 is always there

**Status:** proposed (2026-12-05). Nothing is built. From the companion study's Stage 1b
(`docs/design/29-companion/01-brain-feasibility.md` § The contract) and Stage 4
(`05-architecture.md`); open to review until the companion's design is approved.

**Decision ID:** ADR-0027.

**Context.** The person picks the companion's brain among options (D3b): their coding agent (BR1),
their own API key (BR2), a model server they run (BR3), the platform's model (BR4, later), or none
(BR5). Stage 1b found them very different underneath: Claude Code speaks per-turn JSON with resume,
Copilot CLI the Agent Client Protocol, BR2 and BR3 one OpenAI-compatible HTTP wire. ADR-0025 put each
kind in a project of its own; this record fixes what they share.

**Problem statement.** What does the rest of the companion see of a brain, so that every feature works
whatever brain is chosen, a failing brain never leaves the person without an answer, and no brain is
ever switched for another silently?

**Decision drivers.**

- Features never depend on which brain is chosen.
- Nothing requires local inference (D3); a person with no brain gets a working companion (BR5).
- A failure stays a failure: no silent move to another brain or a cloud path (D20, FR-24).
- Usage is shown as the brain reports it, never estimated (FR-11).

**Decision (selected approach).**

- **`IBrain`** in `Fili.Peguwire.Companion`: `TurnAsync(BrainTurn)` streaming `BrainEvent`s (text
  delta, tool call with its outcome, typed failure, `TurnEnded` with reported usage), `CancelAsync`,
  and `BrainCapabilities` (kind, where data goes, which data classes it may receive, whether it holds
  its own conversation).
- **Who holds the conversation:** BR1 the agent, by session id and resume (D17); BR2/BR3 Peguwire,
  sending the last 10 turns (provisional) plus this turn's tool results; C3/C4 results stay in the turn
  they were consented for.
- **BR5 is code**, not a model: the briefing, status answers and the agent picker, built from the
  mirror, `HistoryArchive` and `AdviceLog`. It is the defined state with no brain, and the fallback
  when a brain fails: the turn ends with a typed failure in words and BR5 answers what code can.
- **Time targets per brain** (NFR-2): first text ≤ 5 s, whole turn ≤ 8 s; a brain is offered only
  once it meets them.
- **The phone** uses BR5 or BR2 directly in the MVP (D27); BR1 stays on the desktop (D17).

**Alternatives.**

1. One brain only (the person's coding agent).
2. A local model as the default.
3. Automatic failover to the next configured brain.

**Trade-offs.** A contract that fits a process-based agent and an HTTP chat API is a lowest common
denominator: features that only one brain has (Claude's resume, ACP's permission requests) stay inside
its project. In return, adding a brain is a project behind the same interface, and the views never
change.

**Rejected approaches.**

- *One brain only*: the owner asked for options (D3b).
- *A local model by default*: the owner has no machine to run one (D3).
- *Automatic failover*: a failover could move the person's words to a path they did not choose.

**Consequences.**

- Every feature (F1–F9) has a BR5 behaviour, tested with no brain set.
- A brain's kind is a string written to settings, frozen once published (ADR-0025).
- Each brain's usage fields map to `TurnEnded`; a brain that reports none shows none.

**Security implications.** `BrainCapabilities` drives consent (`PathConsent`, D28): what a brain may
receive is declared by its project, not by the brain itself. BR1's offered-tools check sits outside
the contract, in the core (ADR-0028). Cancel ends a BR1 brain's whole process tree.

**Performance implications.** Measured in Stage 1b: Claude Code 2.1 s to first text and 3.1 s a turn;
Copilot over ACP 2.2 s a turn. BR2 is unmeasured until a key exists (D15). BR5 answers locally.

**Reversibility.** High before release. The contract is internal; only a brain's kind string and the
settings fields are frozen once published.

**Review outcome.**

- **Copilot:** the contract was reviewed in Stage 1b and in Stage 4 batch 2 (`05-architecture.md`);
  this record in batch 5 (findings fixed, re-checked by Copilot in
  validate round 1; see the gate table in `docs/design/29-companion/00-map.md`).
- **Claude:** checked against the brief's fields; every one is filled.
- **Owner:** pending, with the companion's design (Stage 6).

**Outstanding uncertainties.**

- BR2 against a real provider (D15).
- BR4's shape, designed later.
- Whether the page can call BR2 at all (cross-origin limits, ADR-0025).
