# Claude's verdict

Written by Claude, who wrote most of the package in Stage 4, so this grades its own work. Every
claim cites a page. Stage 5 rows are `stage5-adversarial.md` § Findings. Paths are relative to
`docs/design/29-companion/`.

## The gate (the brief's §14 Phase 7)

| # | Item | State | Evidence | Stage 5 findings | Gap, and who closes it |
|---|---|---|---|---|---|
| 1 | Research is evidence-based | **met** for what the design relies on; the rest on Stage 2 evidence | The catalogue holds 145 rows from 25 references, 113 of them `verified-code` (02 §6). Copilot cross-validated it in two rounds (02 §7). The brain probes measured agents (01, table and § Containment). F1–F4 were measured in Stage 5. Step 1 re-read the 16 cited rows and the gap rows | none against the research; rows 15 and 31 corrected claims that went beyond F1 and F2 | Copilot's catalogue rows outside the cross-checked references were never checked by Claude (02 §7). They are stated, not closed |
| 2 | Existing functionality is accounted for | **met** on Stage 2 evidence | 02 §1–2: keep, extend, refactor, add, each mapped to ADRs. 05 sits inside the app's shape (projects, heads, `IDialogHost`, `CommandLine`). FR-22 and ADR-0009 hold: nothing ends a terminal. `AgentContractTests` stay unchanged (NFR-6, 12 § Migration) | 6, 14, 32 (the existing confirmation, `ILocalProcesses`, `CommandLine`), all fixed | 02 describes 0.5.0 and was not re-read in Stage 4 or 6. The phase 1 implementer re-checks it against the code. Owner: none |
| 3 | Requirements are coherent | **met as far as the review could find** | 04: FR-1 to FR-35 and NFR-1 to NFR-11, each with an origin, a design and a verification; traceability to features, decisions and threats. Stage 5 found 68 problems, and the contradictions among them were fixed and re-checked | 1, 5, 8, 9, 11, 25 to 30, 32 to 34; the re-check's R′-1 to R′-5 | Many numbers are provisional (caps, timeouts, budgets, lengths), tuned in the acceptance runs (12; ADR-0030 uncertainties). The second-round fixes were checked by Copilot alone (stage5 § Re-check) |
| 4 | Significant architectural decisions are documented | **met** | ADR-0025 to ADR-0031 (projects, words store, brain contract, containment, tool bridge, proposals and consent, speech). Register D1–D35 and Q13–Q29, all answered. Frozen names are in 05 | 28 (ADR-0025 superseded in part), 29 | ADR-0026 and ADR-0027 were not re-read by C′ in Stage 5, though Copilot reviewed them in Stage 4 |
| 5 | Security and privacy are integrated | **met**, with residual risks stated | 09: principles, T1–T17 each with a test, S1–S25, the consent matrix, containment, residual risks. Seven breaks were found and fixed in Stage 5 (rows 1–4, 6–8, 15, 22, 25). Data classes C1–C5 with D28, D30 and D32 (04) | all of Stage 5 | Several safeguards rest on facts to verify at implementation: Claude's init order (05, 09 residual), ancestor instruction files (05), Copilot's flags (12 risks), node on Linux (05). These are closed in phase 1 and before phase 4 (12) |
| 6 | The MVP is feasible | **partly** | BR5, the briefing and the confirmations reuse what exists (02 §2). BR1 Claude was measured at 2.1 s / 3.1 s, cancel at 10–44 ms (01). Containment mechanisms were measured on both OSes (F3, F4) | 1, 15, 25 | **BR2 unmeasured** (no key, D15). **Phone voice** needs a real phone (D26). **pt-PT recognition** is unverified anywhere local (07). **Copilot BR1** waits on its terms (10). The 11 § "evidence cannot exist" rule ships less rather than failing. Closed by phases 4–6 and the owner (a BR2 key) |
| 7 | Dependencies are understood | **partly** | 10: packages, copyleft refused, concepts-only references, data terms table. 01 and 05 pin agent behaviour to versions (Claude Code 2.1.337 in F2). 12 lists the risks | 20, 29 | Unread terms: Copilot CLI (10, T14) and any cloud recogniser (07, 10 question 3). The **D18 terms risk** for Claude on a subscription is accepted by the owner, not resolved. The vendors' CLIs change under us (12 risks). Closed by reading the terms before release (10); D18 stays the owner's |
| 8 | Acceptance criteria are testable | **met** | 11: levels, a pass per platform, 11 criteria. Each MVP row in 03 has a live acceptance test. Every test must fail once on a planted bug (11 § Rules). T1 is split into a deterministic gate and a reported sample | 22, 23, 24, 26 | T1's model-behaviour part is reported as a rate, not passed or failed: deliberate, since it cannot be falsified. F6 and F5 on Android need the D26 phone |
| 9 | Implementation milestones are traceable | **met** | 12: phases 1–6, each with what it proves (ADRs, threats, FRs) and a gate; the backlog with P0–P3 and its sources; 04 traceability | 25 (phase order fixed) | none |
| 10 | Material disagreements are resolved or escalated | **met** | Register: X1–X4 settled; Q13–Q29 answered as D-numbers. Stage 5's escalations were answered by D32–D35 | the escalations table | none open. This verdict's own disagreements are below, for the merge |
| 11 | No important assumptions remain hidden | **met as far as the review could find** | Looked at: 03's personas and "what would change it"; 12 risks; 09 residual risks; the register's uncertainties; the ADRs' uncertainty sections. Assumptions found **stated**: provisional numbers; D18's terms; unread vendor terms; no real phone yet | — | Two assumptions are **under-stated**. (a) The companion's value rests on agents having reporting set up (Settings › Agents); with none, BR5 has little to say. 03 implies this but does not state it. (b) The merits and the outcome rest on one person's needs (the owner, P1–P2 in 03), with no user beyond the owner. A fix in this stage, as a sentence in 03 |

## The outcome I recommend

**M1–M4 only**, as 03 proposes. The reasons:

- M2 and M4 save steps that scale: 4 to 2 for a delegation, n + 1 to 1 for a catch-up (02 §3).
- M3 is the only way to answer away from the desk without a keyboard (02 §3, T3).
- M1 adds only the "why" and "which first" questions, because "who needs me" is already one step.
- M5 is presentation (D8, D24).

**Build order versus release order.** 12 rightly builds the riskiest part (containment, the bridge)
first. But F1 (the briefing) and F5 (spoken alerts) need no brain, and could **ship** before any brain
does, if phase 1 fails or takes long. I would say so in 12 as a release option. It is not a design
change.

**What would change it** (03):

- **BR5 only**, if delegation cannot reach 2 steps within the time targets, or if D18's terms are
  enforced against subscription use.
- **Nothing**, if containment cannot be proven for any agent in phase 1 *and* BR2 has no key. The
  companion would then be BR5 alone, which F1, F5 and the code answers cover without the rest.

## Top risks

1. **D18:** using Claude on the person's subscription may be against its terms (01 § Terms of use;
   12). This is the largest product risk, and it is the owner's.
2. **Containment rests on the vendors' switches.** The check and the self-test detect a regression;
   they do not prevent one (ADR-0028). D34 narrows this for Copilot.
3. **Scope.** 35 FRs, 25 failure scenarios and six phases for an MVP. The design is careful, and also
   heavy. The risk is that phase 1 to 3 take long before anything ships (hence the release-order
   point).
4. **Voice in pt-PT** has no confirmed local recogniser on any shippable head (07). D9's promise, for
   input, rests on the cloud opt-in.
5. **Quota.** A BR1 companion spends the same quota as the person's working agents. The daily budget
   bounds it (06), but the value-per-turn is unmeasured.

## What I would not build

As the package already says:

- M5's avatar beyond the sheep
- screen reading (D22)
- the companion's own proactive remarks (D23)
- Gemini, Codex and OpenCode until a probe passes
- BR4
- facts extracted about the person
- a phone reaching BR1
- free cloud dictation in the first release (P2 in 12, an extra data path for one merit's
  convenience)

## Where I disagree with the package

1. **12 should name a release option**, separate from the build order: F1 and F5 can ship without a
   brain. This affects the roadmap's wording only.
2. **03 should state the two under-stated assumptions** of gate item 11.
3. **The recommendation must not claim agent-as-brain or Herdr-pane watching as differentiation.**
   Both exist in the references:
   - agent-as-brain: F-A1-007 (AILIS, CapriCore)
   - watching and answering Herdr panes: F-CP-025 (YUI's plugin)

   What is ours is the containment check and the per-version self-test, picking the agent by its
   reported usage limits, a brain-free agent briefing, and a confirmation bound to what was shown
   plus the terminal's identity, built on agents' own reports rather than their screens. Each is
   "none found among the 145 rows from 25 references".
