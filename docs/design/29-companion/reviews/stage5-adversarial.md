# Stage 5 — Adversarial review of the companion design

**Status:** fixes applied and re-checked, 2026-12-05; the owner answered Q28 and Q29 (D34, D35). Plan cb1318 (approved by the owner). Reviewers: **A** Copilot as a
security reviewer, **B** Copilot as a rubber duck, **C** a fresh Claude subagent given only the
documents; re-checks by each finding's own reviewer (**C′** for C's). Severity: **breaks** (an
attack succeeds by the design as written), **weakens** (only with an unlikely precondition or through
a gap between pages), **note**. A conflict with an owner decision is escalated whatever its severity.

## Platform facts

Checked before the reviews, in scratch folders outside the repo, recording counts, names and outcomes
only; nothing was installed, and only the test's own processes were ended.

| # | Fact | How | Result | Bears on |
|---|---|---|---|---|
| F1 | Which speech voices and recognisers this Windows 11 desktop has installed (installed ones work offline) | a C# script listing WinRT `SpeechSynthesizer.AllVoices` and `SpeechRecognizer.SupportedGrammarLanguages` / `SupportedTopicLanguages`; OS build 10.0.26100 (an LTSC edition) | voices: **en 3**, pt-PT 0, es 0, fr 0; constrained (grammar) recognition: **en-US only**; dictation (topic): en-US only. The SAPI listing threw `NotSupportedException` from .NET 10, so SAPI was not read | [07](../07-voice-vision-avatar.md) § What each head can do (Windows row lists pt-PT, es, fr voices as available), § Per language and head; [11](../11-quality.md) |
| F2 | Claude Code passes an `--mcp-config` server's `env` to the server's process, and only there | Claude Code 2.1.337, `-p --output-format stream-json --mcp-config <per-run file> --strict-mcp-config --tools "" --setting-sources project --no-session-persistence`, a C# stub MCP server recording only whether a throwaway 32-character variable is present and its length; stopped at the init event; run with and without the `env` field; the variable was never in the launching environment | with `env`: server connected at init, the stub saw the variable (length 32); control without `env`: server connected, variable absent. No assistant event before init, so the run was stopped before any model output. Both scratch folders removed. The agent's own environment did not hold the variable by construction (it was never set there); reading another process's environment was not attempted | [05](../05-architecture.md) § The BR1 child; ADR-0029; FR-28 |
| F3 | On Linux, the agent's processes end when the app is killed (SIGKILL) | the Linux test VM (Debian 13, kernel 6.12), python3 as the runtime (the VM has no node, .NET or compiler, so node stays to be verified at implementation): a parent sets `PR_SET_PDEATHSIG`(SIGKILL) on its child; the child starts a plain grandchild and one that exits on stdin end-of-file (as a stdio MCP helper does); SIGKILL the parent; run with and without the flag | with the flag: **child ended, stdin-tied grandchild ended, plain grandchild survived (1 survivor)**; control: 3 survivors. **The parent-death signal covers only the direct child**: a grandchild the agent's runtime starts survives an app crash unless it watches its stdin | [05](../05-architecture.md) § The BR1 child ("process group with the parent-death signal … end the agent and everything it started"); FR-28; ADR-0028; [11](../11-quality.md) Linux row |
| F4 | On Windows, a kill-on-close job object ends the agent and its children when the app is killed hard | a C# parent puts a node child (node 24.21.0), which starts a grandchild, into a job object with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`; `TerminateProcess` on the parent; run with and without the job | with the job: **0 survivors**; control: 2 survivors (then ended by the test) | [05](../05-architecture.md) § The BR1 child; FR-28; ADR-0028 |

## Reviewer prompts

Recorded in substance as sent, for auditing independence. The full texts are kept with the
collaboration's transcript (outside the repo).

- **A (Copilot, security):** "Attack the companion design as written … For each attack: a literal
  step-by-step sequence that follows the documents; where it succeeds; severity breaks / weakens /
  note; the fix … mark escalate if it conflicts with an owner decision. Order: the seams first (05 ×
  09 × ADR-0029; 06 × 08 × FR-15; D30 across every data-flow page; D31 against the offered-tools
  check); then D3's four scenarios; then S1–S21 and anything they miss. Cite F1–F4 … Do not soften
  an attack because you reviewed the page in Stage 4." Copilot saw the documents and F1–F4 only; it
  had reviewed the pages in Stage 4.
- **B (Copilot, rubber duck):** sent after A returned: "This is a different lens from A. Ignore your A
  findings … 1. Requirements that pass while the feature fails (FR-1 to FR-35, NFR-1 to NFR-11, the
  acceptance tests of F1–F9) … 2. Contradictions between pages … 3. The register against the pages
  … 4. Claims without evidence … F1–F4 count as evidence." The same severity scale and escalate
  rule.
- **C (fresh Claude subagent):** both lenses (security attacks as literal sequences, seams first, then
  D3's four scenarios and S1–S21; and rubber duck: requirements that pass while the feature fails,
  contradictions between pages, register against pages, claims without evidence), the same
  severity scale and escalate rule. Its only inputs: this folder, ADRs 0025–0031, the repo's
  `CLAUDE.md` for the existing app's rules, and F1–F4. No conversation, no code, no web, and none of
  the design author's reasoning. It wrote no files.

## Findings

A returned 16 findings (7 breaks), B 21 (6 breaks), C 31 (7 breaks). Many are the same weakness
seen by two or three reviewers; they are merged below, one row per weakness, with every reviewer's id.
Severity is the highest any reviewer gave. **Re-check** is by each finding's own reviewer: A and B by
Copilot, C by C′ (a second fresh subagent).

### Escalated to the owner

| Ids | Weakness | Owner's answer |
|---|---|---|
| C-10 (A-3 for BR1) | A BR1 session resends released notes and history on every resumed turn, with no new ask (D28) | **D32**: after a release, the next BR1 turn starts a new agent session |
| A-7, C-14, C-15, C-16, C-17, A-12 | A conversational "yes" can approve a blind "y", answer the brain's question instead of the read-back, come from cloud speech, and stands in for the button though D21 says "never replacing it" | **D33**: only a short answer (≤ 40 characters) to a question that is not a permission prompt, typed or recognised locally, as the next input after the read-back, with the live terminal shown; everything else needs the button |
| C-6 | Copilot's hidden tools were still *attempted* in Stage 1b, so only the self-test can catch a version whose blocking broke; D31 lets such a version run untested | **D34**: a Copilot version is used only after its self-test passes; D31 stays for Claude Code |
| B-3, B-19 | Would weaken D17 ("no process outlives the app") or D9/D26 (four languages) if the fix weakened them | not escalated: the fixes keep both (see rows 1 and 15) |
| A-10b | Paths sent to the brain would be a new data class | not escalated: the brain never receives a path (row 11) |
| R′-1 (from the re-check) | A phone's terminals are all on another computer, where no agent process can be confirmed, so a word confirmation there rests on a forgeable report | **D35**: the phone confirms by a tap |

### Fixed

| # | Ids | Severity | Weakness | Fix (where) | Re-check |
|---|---|---|---|---|---|
| 1 | A-1, B-3, B-8, C-4, C-29 | breaks | Linux: the parent-death signal ends only the direct child (F3); FR-28, S6, 11 and the phase-1 gate claimed "no descendant survives a crash" | `peguwire spawn` (setsid, parent-death signal, exec) from a long-lived thread; crash ends agent and helper, the rest swept at next start; clean close and stop end the whole tree; Windows started suspended into the job (F4) (05, FR-28, NFR-8, 09 S6 and residual risks, 11, 12 phase 1, ADR-0028) | fixed |
| 2 | A-2, C-8 | breaks | A consent "yes" reused for notes the card never showed | a "yes" covers only the items shown; a new item needs a new card; at most two cards a turn; a "no" holds for the turn (06, FR-15, 08, ADR-0030, S22) | fixed |
| 3 | A-3, C-11 | breaks | The answer of a turn that used notes carries them into later BR2/BR3 windows | that answer is replaced in later windows; canary test across later requests (06, FR-15, S23) | fixed |
| 4 | A-4, A-5, B-2, C-7 | breaks | The self-test "passes" on an error, a rate limit or a refusal; its asks are not inert; its state keyed only by version | positive evidence (a completed turn and a Peguwire read call on the pipe); error or limit is *interrupted*; production flags; inert asks; keyed by path, hash, version and launch profile; shared under a file lock (FR-13, 09 § Containment, ADR-0028) | fixed |
| 5 | A-6, C-2, B-12, B-21 | weakens | The per-turn check has no fresh data; for Claude the words were sent before the check; process model unclear | Claude: a process per turn, words over standard input only after init passes; Copilot: a tools event required at start (05, FR-12, 08, 09, ADR-0028, 12 risks) | fixed |
| 6 | A-8, C-26 | breaks | "Needing the person" rests on a forgeable record, and on Windows the foreground is always the shell; the re-check may read stale state | the record is a hint; live `terminal.get` re-read; `ILocalProcesses` confirms an agent process or Enter is refused; another computer: button only, said so (06, FR-6, 05, 09 T9, ADR-0030) | fixed |
| 7 | A-9 | breaks | Invisible and bidirectional Unicode makes "shown word for word" untrue | a character rule (L, M, N, P, S, Zs; NFC; no format, private-use or tag characters) for answers, tasks and names; typed bytes equal shown text (FR-6, FR-30, FR-32, 06, 09 T9) | fixed |
| 8 | A-10, B-17, C-12, C-13 | breaks | Terminal names set by agents flowed to brains and speech under "the person's own names" | the core's name is never sent or spoken: override, sheep's name or "terminal n" (04 C2, FR-7, FR-30, 03 F5, 06, 07, 08, ADR-0030, S25) | fixed |
| 9 | A-11, C-9 | weakens | The 60 s card and the 60 s turn cap collide; the agent's MCP timeout may be shorter | the turn's clock stops while a card waits; card timeout below the measured MCP timeout (FR-15, FR-33, 06, 08) | fixed |
| 10 | A-13 | weakens | ACP capabilities and agent-side permissions unspecified | no `fs` or `terminal` capability; permission only for the seven tools; Claude allow-list, never bypass (05, ADR-0028) | fixed |
| 11 | A-10b, C-22, C-31 | weakens | A start plan named a folder the brain cannot know; no task cap | an id, never a path; code resolves and shows the folder; task ≤ 500 characters, shown whole (06, FR-32, 08, ADR-0030) | fixed |
| 12 | A-14, C-5 | weakens | The persistent companion folder could hold planted settings or hooks | checked empty, owned and user-only before every start, fail closed (05, FR-28, 09) | fixed |
| 13 | A-15, C-19 | weakens | Redirects resend the body; loopback may forward elsewhere | no redirect followed; loopback judged by resolved address; a loopback BR3 named "may forward elsewhere" and asked like any path (05) | partly (C′); completed after the re-check |
| 14 | C-1, C-3, A-16 (1–4) | weakens | Words could go in arguments; secret lifetime undefined; calls between turns; job assigned after start; helper on `PATH`; second connection | words over standard input; a pipe and secret per agent process; one connection, 64 KiB messages, calls only during a turn; suspended start; absolute helper path; canary searched in command lines (05, FR-25, FR-28, 09 T5, T12, ADR-0029) | fixed |
| 15 | B-19, C-24 | breaks | 07 listed pt-PT, es and fr Windows voices as available; F1 found English only | installed vs installable per cell; the person installs language features, the app never does; silence with a notice otherwise (07, 11, ADR-0031) | fixed |
| 16 | A-16 (6), C-20 | weakens | An API-key BR1 user fails T12; "account kind" has no source | the person's own `ANTHROPIC_API_KEY` passes the allow-list; T12 reworded to "no key Peguwire holds"; account kind from the agent's init or dropped (05, 09) | fixed |
| 17 | C-21 | weakens | Keys needing an unlocked phone break locked-phone alerts | only the BR2 key needs the phone unlocked; pairing keys unchanged (09 T13, 11) | fixed |
| 18 | C-18 | weakens | Markdown in the brain's text could fetch a remote image carrying notes | plain text only: no images, no remote fetches, no automatic links (05) | partly (C′); completed after the re-check |
| 19 | C-27, A-16 (5) | note | One desktop process per core; the store keyed by core id | one `companion/` store per device under a file lock; self-test state the same (05, 06, FR-16, 09) | fixed |
| 20 | C-28 | note | Copilot's flags may still load the person's MCP servers, hooks or keep `env` in session state | probed before phase 4; not offered until it passes (05, 12) | fixed |
| 21 | C-29, C-30 | note | Claude's cost is an estimate; companion turns spend the agents' quota | estimates labelled; a daily BR1 turn budget (06, FR-11, 12) | fixed |
| 22 | B-1 | breaks | T1's test cannot be falsified against a real model | a deterministic gate with an adversarial scripted brain, plus a model-behaviour sample reported as a rate (09 T1, 11) | fixed |
| 23 | B-4 | weakens | F2 and F5 acceptance pass whenever BR5 answers | the same cases through a scripted brain, asserting the answer is the brain's (03 F2, 04, 11) | fixed |
| 24 | B-5 | weakens | A median over a few turns hides a long tail | p90 and at least 20 turns (NFR-2, 11) | fixed |
| 25 | B-6, B-9 | breaks | Phase 5 needed a phone that phase 6 builds; phase 2 read notes that phase 3 stores | phone voice acceptance in phase 6; phase 2 on fixture notes (12, 11) | fixed |
| 26 | B-7 | weakens | A spoken-only alert would pass NFR-9's test | each spoken alert has a window notice, tested (FR-7, 07, 11, ADR-0031) | fixed |
| 27 | B-10 | weakens | 03 gave the phone F2–F4 per head, though they depend on the brain | the heads table is per brain (03) | fixed |
| 28 | B-11, C-25, B-14 | weakens | "BR1 surviving the app"; ADR-0025 and 01 gave the phone BR1 | the session survives, not the process; "superseded in part by D27" notes (05, ADR-0025, 01) | fixed |
| 29 | B-13 | weakens | The MCP loop under NativeAOT called "unverified" though ADR-0029 decides it | "hand-written, tested in phase 1" (10, 12) | fixed |
| 30 | B-15, B-16, B-18, C-25 | weakens | 03's range D1–D29; skip wording varies; the map would read "none open" | D1–D33 and Q28; the register's D31 wording on every page; the map shows Stage 5 (03, 04, 09, ADR-0028, 00-map) | fixed |
| 31 | B-20, F2 limits | weakens | F2 does not show the agent's environment lacks the secret, or that Claude keeps no copy | "by construction, not measured"; Claude's copy checked at implementation (05) | fixed |
| 32 | C-23 | note | 05 and 06 disagreed on how an answer is typed | an answer is typed directly; a start's command through `CommandLine` (05) | fixed |
| 33 | C-6 (part) | note | "Pin the last passing version": Peguwire installs no agent; the self-test does not test the tools event | "pin" removed (NFR-10, S3, S20); the tools-event risk row corrected (12) | partly (C′); completed after the re-check |
| 34 | A-12 (part), C-15 (part) | weakens | Other input inside the 2-minute window; a plan text holding a confirmation word | any other input clears the pending approval; such a plan needs the button (FR-9, 09) | partly (C′); completed after the re-check |

No fix changes a D-number: D32 and D33 are new decisions the owner gave for the escalated rows, and
every other fix applies an existing decision.

### Re-check

**A and B, by Copilot:** every id it read in the pages is fixed; ten (A-5, A-10b, A-13, A-15, A-16
point 5, B-1, B-4, B-7, B-10, B-18) were judged from the table, not the page text. **Position:
AGREE.** New points: R-1 (weakens) a "plain question" kind is forgeable, so a word confirmation also
needs an agent process confirmed, and on another computer only the button confirms (FR-9, 09);
R-2 (weakens) Claude's Stage 3 proposal still described names the old way: a note that the later
pages hold; R-3 (note) "pipe" and "Unix socket": no change, 05 already says a Unix socket on Linux;
R-4 (note) the Linux residual risk now says leftovers may run until the next start.

**C, by C′ (a second fresh subagent):** C-1 to C-31 checked; **position: DISAGREE**, with C-6, C-15,
C-18 and C-19 partly fixed and one new break. Each was then fixed:

- C-6: Q28 added to S15, the skipped-self-test residual risk and 12's quota row; "pinned" removed
  from T2.
- C-15: any brain text shown after the read-back clears the pending approval; the read-back must be
  the last thing shown before the reply (FR-9, 09).
- C-18: a test named: an image-address canary makes no outbound call (05).
- C-19: the local-only switch refuses BR3 even on loopback (09).
- C-3: the last "per run" wording made per agent process (05, 09 T5).
- R′-1 (breaks): R-1's rule left the phone, whose terminals are all on another computer, unable to
  confirm by word, against 03's F6 row. The phone confirms by a tap for now (03, FR-9, 09,
  ADR-0030) and the choice went to the owner as **Q29**.
- R′-2 (weakens): self-tests are counted in the daily BR1 budget but never blocked by it (06, FR-11,
  12).
- R′-3 (weakens): the Linux sweep ends only processes still in the group, started no earlier than the
  agent and carrying the run marker; a reused group id is left alone (05, 09).
- R′-4 (note): 12's migration names both new verbs, `mcp` and `spawn`.
- R′-5 (note): FR-12 and 08 make "before the words" conditional on Claude's init order; the other
  case is a residual risk (09).
- R′-6 (note, unverified): whether Claude Code reads instruction files from the folder's ancestors is
  checked at implementation, and any found refuse the start (05).

These round-2 fixes were checked by Copilot from the page text in validate round 1 (not by a further
C′ pass): all fixed. Its own points: V-1, 03's header now names Q28 and Q29; V-2, this note; V-3,
the run marker is named in 05's allow-list as the one added variable, not a secret; V-4, FR-9's
tests list a word confirmation refused with no agent process confirmed and on another computer.
