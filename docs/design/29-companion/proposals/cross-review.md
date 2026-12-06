# Stage 3 cross-review

Claude ([proposal-claude.md](proposal-claude.md)) and Copilot ([proposal-copilot.md](proposal-copilot.md)) each wrote a proposal without
reading the other's, then reviewed the other's without seeing the review of their own. The hashes
were recorded before each exchange, in the collaboration's session folder, outside the repo.

**Both recommend M1–M4 only**, with the same brain set (BR5, BR1 Claude Code and Copilot CLI,
BR2/BR3), Gemini as a post-MVP candidate behind an ACP probe, a `peguwire mcp` helper reaching the
app over a user-only pipe, D14's check failing closed, a local store for the person's words and an
emergency stop that never touches a terminal.

**Shared framing, not independent agreement.** Claude wrote 01 and 02 and Copilot reviewed them, so
the following came from those pages, not from two separate readings:

- the merit weighting (02 §3: T1 is already one step, so the weight is on M2–M4)
- the brain set (01 § *Recommended MVP set*)
- the tool bridge (02 §2)

Where the two agree on these, the agreement is weak evidence.

**What each read.** Copilot did not read `docs/design/04`, `15`, `22` or `28` in full; its proposal
says so. Its head table agrees with the repo's `CLAUDE.md`, and Claude found no conflict (Claude's
review, minor point).

Each point below is either **resolved**, with a citation that can be checked, or **escalated** to
the owner as an entry in the [register](../register.md). R-numbers are each reviewer's own.

## Resolved

| # | Topic | Claude | Copilot | Evidence | Resolution |
|---|---|---|---|---|---|
| 1 | Brain projects | one per agent (`.Brain.ClaudeCode`, `.Brain.CopilotAcp`, `.Brain.OpenAiCompatible`) | one per option (`.Brain.Agent`, `.Brain.OpenAi`) | [ADR-0025](../../../adr/0025-companion-in-its-own-projects.md) § Decision and *Rejected approaches* ("A project per agent"); D13 "per brain option" | **Copilot's.** Claude's proposal departed from ADR-0025 without saying so. (Claude R6, Copilot R1) |
| 2 | A tool to answer an agent | `propose_answer` | only `propose_start`, though its own spoken "yes" needs one | CLAUDE.md: the app types into an agent only after a confirmation that says what it will type; 02 §3 (T3 is answering) | **Claude's.** `propose_answer` joins the MVP. (Claude R1, Copilot R5) |
| 3 | `propose_watch` ("tell me when t3 is done") | listed in §5 with use case U6, but no MVP row | none | Copilot R5: a watch keeps state, and the proposal does not say where | **Dropped from the MVP.** U6 is post-MVP. (Copilot R5) |
| 4 | Memory | conversations only: view, export, delete | person-written notes with source, an editor and keyword recall | D5: "its source, an editor, export and deletion"; F-A2-005 | **The union.** The conversation store (view, export, delete, asking a BR1 session to forget), plus notes the person writes, with source and an editor. Extracted facts stay out. (Claude R4, Copilot R12) |
| 5 | The page head's brain | F1–F4 on BR2 | BR5; BR2 untested there | ADR-0025 § *Outstanding uncertainties*: CORS and mixed content untested | **BR5 on the page in the MVP.** BR2 there only after a probe. (Claude R8, Copilot R2, first half) |
| 6 | Securing the pipe | per-run random name, current user | the same, plus a per-session secret in the helper's environment | Copilot R4: any process of the same user that can list the pipe could propose plans | **Add the secret.** (Copilot R4) |
| 7 | Word-checked consent (D21) | per-language confirmation list; one proposal on screen | read-back, bound to the plan's hash, used once, expiring; an ambiguous word re-asks | 02 §5 (AILIS approved on "ok"); D21 | **The union.** No bare "ok" in any list, binding to the plan's hash, single use, expiry, a read-back for spoken approvals, and the dialog always shown. (Claude R-better list, Copilot R9) |
| 8 | Briefing on return; a spoken "stop" | offered when the window returns after a gap; "stop" heard as a word | briefing on request only | D23 (the companion's remarks have a budget); CLAUDE.md (opening the app announces nothing). Listening for "stop" only while something is in flight is design reasoning (no microphone open by default), not a decision on record | **A passive badge** on the companion button, not a remark. "Stop" is listened for only while a turn or speech is in flight. (Copilot R10) |
| 9 | The D18 fallback | every MVP row survives on BR2 or an API-key BR1; Copilot implied as a fallback | the same, and "M6 does not survive: cost becomes money" | 01 § *Terms of use* (Copilot's terms not found) | **Copilot is not a verified fallback.** Under BR2 or an API key, "no new subscription" (M6) is not claimed. (Claude R-better list, Copilot R11) |
| 10 | Targets | median turn ≤ 8 s; stop < 100 ms | first text ≤ 5 s; stop ≤ 1 s | 01: 2.1 s to first text, 3.1 s a turn (Claude), 6.4 s (Gemini); cancels in 10–44 ms; BR2 timed only on a CPU BR3 | **Both turn measures, as provisional targets:** first text ≤ 5 s and whole turn ≤ 8 s, measured on the first build. Stop ≤ 100 ms. (Claude R10, Copilot R13) |
| 11 | Choosing the agent | code chooses from reported usage limits | not stated | [02](../02-assessment.md) §3, T2 ("the agent chosen from reported usage limits"); 02 §4, M2's gap ("nothing picks an agent by its usage limits") | **Code chooses.** The brain may only suggest. Added to the delegation row. (Claude R9; Copilot accepted it in validation) |
| 12 | Voice answers | "speak the answer" as one row | only yes-style words local | [voice-platforms](../research/voice-platforms.md) summary: Windows has local constraints (commands) only, "no local free dictation found" | **Split the row:** local yes/no and fixed answers are MVP rows; free-text dictation depends on escalation X3. (Copilot R6) |
| 13 | Spoken alerts | a row of their own, needing no brain | folded into the phone row (MVP-b) | Copilot's own "what would change my recommendation" keeps spoken output when M3's input waits | **Their own row**, so spoken output ships even if voice input waits; Q25's "spoken output only" fallback is this row. (Claude, minor point; Copilot accepted it in validation) |
| 14 | A D14 acceptance test | none | inject an extra tool, and expect a refusal before the first turn | D14 | **Copilot's test is adopted.** (Claude R-better list) |

## Escalated to the owner

| # | Topic | Claude | Copilot | Register |
|---|---|---|---|---|
| E1 | The phone's brain in the MVP, and how a proposal reaches the app from a paired computer | phone on BR5 and BR2; BR1 over `hc exec` after the MVP; no proposal text in a core document | BR1 over `hc exec` in MVP-b, with plans in a short-lived core document `peguwire.proposals`; Copilot concedes the document for the MVP if the route is deferred, and keeps it as an ADR candidate | **X2** |
| E2 | Cloud speech input (pt-PT free dictation) in the MVP | names the gap and leaves the choice open (Android's recogniser behind D20's opt-in) | none in the MVP; the owner decides | **X3** |
| E3 | When and where the containment re-probe runs | D14's words ("re-runs the containment probe for each new agent version") settle *whether*; only *when* is open. Offered as a runtime self-test on each new version, at one turn's quota | D14 does not say who runs it, or whether at run time or in Peguwire's release process; a runtime self-test as optional or on request, never the primary guard, which is the offered-tools check | **X4** |
| E4 | Consent per task (D4) or per path (D20) | per path (missed D4) | raised the question | **Q24** |
| E5 | A real phone for M3's acceptance | an Android phone named in the test | real phone only; without one, M3 is spoken output only | **Q25** |

Claude's open questions Q1–Q4 are covered:

- **Q1** became E3.
- **Q2** became E1.
- **Q3** (no voice input on Linux) folds into E2: a cloud recogniser is Linux's only route.
- **Q4** (when the briefing appears) is resolved by row 8.

## Where each found the other better

- **Claude on Copilot's:**
  - the consent spec
  - the M6 point under D18's fallback
  - the injected-tool acceptance test
  - the pipe secret
  - new advice rules belonging to the advice log, not the companion
  - the real-phone rule
  - notes, one project per option, D4's wording and the page head
- **Copilot on Claude's:**
  - the brain-free briefing first, with its test
  - `propose_answer`
  - the quota acceptance test
  - proposals kept in the app
  - the out-of-MVP list
  - the conversation store with "forget"
  - the diagram's confirmation path
  - the < 100 ms stop target
  - the per-head voice table

## Fidelity

- **Copilot's proposal** (`proposal-copilot.md`) was transcribed from its message with Read and Write, because
  a hook blocks shell copies of the collaboration's messages. Its lines match the message; only the
  trailing blank lines were reduced to one newline. The comparison was by reading, not by machine: the
hook also kept the shell from hashing the message itself.
- **Copilot's own check, by reading:** in its review it compared the file's first sixty lines with its
  reply; in validation, lines 60–195 against its message, line by line, and the line counts (195 and
  196, the trailing newline). All identical. Lines 13–59 were compared only against its own text, not
  the message.
- **Hashes:** the SHA-256 values (`0cd2d383…`, `162b9c97…`) were computed on the saved files, and the
  repo copies match the session drafts. No hash of Copilot's message itself was possible.
