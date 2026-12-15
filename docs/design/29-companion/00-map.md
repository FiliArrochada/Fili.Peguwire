# 29 — Companion: map of the study

A study of an AI companion inside Peguwire: what open-source companion apps do, what Peguwire
already has, and whether and how a companion should be built. **Nothing here is approved for
building:** the owner approved the outcome for implementation to be **planned** only (D37, D41). The study runs in stages, each ending with the owner. This page maps the brief's 23
final deliverables to the page and section that will hold each.

**Where it stands (2026-12-05):** Stages 1, 1b, 2 (research) and 2b (baseline) are done and
cross-validated by Copilot. The Gemini CLI probe (D16) ran afterwards and is in
[01](01-brain-feasibility.md) § *Containment*; Copilot has not reviewed it. Stage 3 is done: two
independent proposals and their [cross-review](proposals/cross-review.md), both recommending M1–M4
only; the owner decided X2–X4 and Q24–Q25 (D25–D29). Stage 4 (consolidation) has written 03–12 and
ADRs 0026–0031, each reviewed by Copilot for missing evidence and security gaps; the gate table
below maps every deliverable to its review. The owner answered Q26 and Q27 (D30, D31) and started Stage 5 (adversarial review).
**Stage 5 is done:** three independent reviews (Copilot as security reviewer, Copilot as
rubber duck, a fresh Claude subagent) found 68 findings, merged into 34 fixed rows and 3 escalations;
the owner answered two (D32, D33). The fixes are in the pages and were re-checked (Copilot for A and
B, a second fresh subagent for C); the re-check's own points are fixed, and the owner answered
Q28 and Q29 (D34, D35) ([reviews/stage5-adversarial.md](reviews/stage5-adversarial.md)). Copilot
agreed in validate round 1 that Stage 5 met its criteria. **Stage 6 (the design gate) is
done:** both verdicts are written, the recommendation is in [13](13-verdicts.md), and the owner
decided every item there (D36–D45): M1–M4 only, implementation may be **planned** (D41), phase 1
first, as its own collaboration.

| Page | Holds | Stage | State |
|---|---|---|---|
| [14-phase1.md](14-phase1.md) | Phase 1 (containment and the tool bridge): the probe record, the test tools and the gate evidence | phase 1 | checkpoint 1a done; Q31, Q32 answered (D46, D47) |
| [20-on-device-brain.md](20-on-device-brain.md) | An on-device model Peguwire supplies (BR6): fit, BR5's maintenance, the spike plan (S1 quality, S2 phone, S3 in the app) | after the MVP | D53–D70 decided; **stopped after S1** (no model within 2.5 GB passed); built behind `--companion`, offered to no one; ADR-0032 on hold |
| [register.md](register.md) | Owner decisions D1–D47, questions Q13–Q32 (all answered), disagreement log (X1–X4 settled) | all | kept up to date |
| [reviews/stage5-adversarial.md](reviews/stage5-adversarial.md) | Platform facts F1–F4, the reviewers' prompts, merged findings with fixes, escalations and re-checks | 5 | done: fixes applied and re-checked; Copilot agreed in validate round 1 |
| [research/references.csv](research/references.csv), [references-notes.md](research/references-notes.md) | One row per reference: licences of code and assets, pinned commit, activity, bus factor, read tier, "concepts only" flag | 1 | done |
| [reviews/agents-docs-review.md](reviews/agents-docs-review.md) | Each agent CLI's documented interfaces | 1b | done |
| [01-brain-feasibility.md](01-brain-feasibility.md) | Brain contract, capability declaration, probe results, containment verdicts, MVP set | 1b | done |
| [02-assessment.md](02-assessment.md) | Peguwire as it stands, what a companion keeps or adds, the baseline on the merit tasks, the gaps, the best of the references | 2, 2b | done |
| [research/feature-catalogue.csv](research/feature-catalogue.csv) | Every feature found (145), with evidence, status class, confidence and licence; merged from the two halves beside it | 2 | done |
| [research/notes/](research/notes/) | One note per reference read (`R*`, `D*`), the two halves' takeaways, the cross-checks (`crosscheck-R03`, `-R07`, `-R11`, `-R18`) | 2 | done |
| [research/discovery.md](research/discovery.md) | References found beyond the brief's list: 34 considered, 11 included | 2 | done |
| [research/voice-platforms.md](research/voice-platforms.md) | Speech in and out per head and language, with spot checks on the test machines | 2 | done |
| [proposals/](proposals/cross-review.md) | Claude's and Copilot's independent proposals and their cross-review: 14 points resolved, X2–X4 and Q24–Q25 for the owner, since decided | 3 | done |
| [03-vision-and-scope.md](03-vision-and-scope.md) | Vision, personas, use cases, scope, MVP | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [mockups/companion-mockup.mp4](mockups/companion-mockup.mp4) | A design mock-up video of U1–U5 and the stop (not the built app) | after phase 1 | made 2026-12-07, linked from 03 § Use cases |
| [04-requirements.md](04-requirements.md) | Functional and non-functional requirements, traceability | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [05-architecture.md](05-architecture.md) | Architecture inside Peguwire's shape, diagrams, component designs | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [06-memory-and-delegation.md](06-memory-and-delegation.md) | Memory and context; delegation to agents | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [07-voice-vision-avatar.md](07-voice-vision-avatar.md) | Voice in four languages, vision, the avatar | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [08-agentic-and-integrations.md](08-agentic-and-integrations.md) | Agentic behaviour, automation, MCP and plugins, proactive behaviour | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [09-security-and-privacy.md](09-security-and-privacy.md) | Security and privacy model, threat model, approvals, emergency stop | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [10-licensing.md](10-licensing.md) | Licensing and IP, open legal questions | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [11-quality.md](11-quality.md) | Test strategy (a VM pass per platform), acceptance criteria | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [12-roadmap.md](12-roadmap.md) | Backlog P0–P3, roadmap, migration, risks | 4 | written, Copilot-reviewed (gate table); Stage 5 fixes applied |
| [13-verdicts.md](13-verdicts.md), [verdicts/](verdicts/verdict-claude.md) | The summary, the joint gate table, the recommendation and what needs the owner's approval; the two verdicts whole beside it | 6 | done: Copilot reviewed the merge and checked its citations (sampled; see the Stage 6 report); the owner decided every approval (D36–D45) |
| [../../adr/](../../adr/README.md) 0025–0031 | Decision records | 1b, 4 | proposed; 0026–0031 Copilot-reviewed (gate table) |

## The brief's 23 deliverables

| # | Deliverable | Page and section |
|---|---|---|
| 1 | Executive summary | [13](13-verdicts.md) § Summary |
| 2 | Complete competitive feature matrix | [research/feature-catalogue.csv](research/feature-catalogue.csv) |
| 3 | Best features across all references | [02](02-assessment.md) § Best of the references |
| 4 | Features recommended for Peguwire | [03](03-vision-and-scope.md) § Features recommended from the references, each tied to a merit |
| 5 | Original improvements proposed by the teams | [03](03-vision-and-scope.md) § Our own ideas |
| 6 | Gap analysis of the existing app | [02](02-assessment.md) § Gaps |
| 7 | Target product vision | [03](03-vision-and-scope.md) § Vision |
| 8 | Functional and non-functional requirements | [04](04-requirements.md) |
| 9 | Target architecture | [05](05-architecture.md); the brain's part in [01](01-brain-feasibility.md) § The contract |
| 10 | Detailed component designs | [05](05-architecture.md), [06](06-memory-and-delegation.md)–[08](08-agentic-and-integrations.md) |
| 11 | Security and privacy architecture | [09](09-security-and-privacy.md); containment in [01](01-brain-feasibility.md) § Containment |
| 12 | Architecture decision records | [ADR-0025 to ADR-0031](../../adr/README.md) |
| 13 | Prioritised feature backlog | [12](12-roadmap.md) § Backlog |
| 14 | MVP definition | [03](03-vision-and-scope.md) § MVP; the brain set in [01](01-brain-feasibility.md) § Recommended MVP set |
| 15 | Phased implementation roadmap | [12](12-roadmap.md) § Order: the riskiest part first |
| 16 | Migration strategy | [12](12-roadmap.md) § Migration |
| 17 | Testing and acceptance strategy | [11](11-quality.md) |
| 18 | Requirements traceability matrix | [04](04-requirements.md) § Traceability |
| 19 | Risks and mitigations | [12](12-roadmap.md) § Risks |
| 20 | Open questions and unresolved disagreements | [register.md](register.md) |
| 21 | Independent Claude verdict | [verdicts/verdict-claude.md](verdicts/verdict-claude.md) |
| 22 | Independent Copilot verdict | [verdicts/verdict-copilot.md](verdicts/verdict-copilot.md) |
| 23 | Consolidated final recommendation | [13](13-verdicts.md) § Recommendation, § What needs the owner's approval |

## Stage 4 gate: every deliverable mapped and reviewed

Copilot reviewed each Stage 4 page for missing evidence and security gaps, not for style, in five
batches; each finding has an id (B*n*-*m*), a severity (blocker, gap, note), a place and a fix, and
counts as fixed only once Copilot re-read the fix in the next batch or the validate round. Findings
by batch: 1: 3 blockers, 9 gaps, 3 notes · 2: 2 blockers, 10 gaps, 4 notes · 3: 0, 8, 4 · 4: 0, 10, 3
· 5: 0, 12, 5 · validate round 1: 0, 4, 3 · validate round 2: every round-1 fix passes, and Copilot agrees the
gate is met. Deliverables 1 and 21–23 belong to Stage 6.

| # | Deliverable | Page and section | Reviewer outcome | Open findings |
|---|---|---|---|---|
| 2 | Feature matrix | [catalogue](research/feature-catalogue.csv) | Stage 2 cross-validation (Copilot built half, cross-checked the other); not re-read in Stage 4 | none |
| 3 | Best features | [02](02-assessment.md) § Best of the references | Stage 2 cross-validation; not re-read in Stage 4 | none |
| 4 | Features recommended | [03](03-vision-and-scope.md) § Features recommended from the references | batch 1: fixed, re-checked in batch 2 | none |
| 5 | Our own improvements | [03](03-vision-and-scope.md) § Our own ideas | batch 1: fixed, re-checked in batch 2 | none |
| 6 | Gap analysis | [02](02-assessment.md) § Gaps | Stage 2b cross-validation; not re-read in Stage 4 | none |
| 7 | Product vision | [03](03-vision-and-scope.md) § Vision | batch 1: fixed (B1-1, B1-2, B1-13), re-checked in batch 2 | none |
| 8 | Requirements | [04](04-requirements.md) FR-1–FR-35, NFR-1–NFR-11 | batch 1 fixes re-checked in batch 2, batch 2 fixes in batch 3, FR-33–FR-35 (batch 3) in batch 5 | B1-3 → Q26, answered by D30 |
| 9 | Target architecture | [05](05-architecture.md) | batch 2 fixes re-checked in batch 3; B5-1, B5-2 (secret path, pipe identity) re-checked in validate round 1; V1-4 (phone brains per D27), V1-7 (no secret in the agent's environment) re-checked in validate round 2 | none |
| 10 | Component designs | [05](05-architecture.md)–[08](08-agentic-and-integrations.md) | batch 2 fixes re-checked in batch 3; batch 3 fixes (07, 08) re-checked in batch 5 | none |
| 11 | Security and privacy | [09](09-security-and-privacy.md) | batch 4: fixed, re-checked in batch 5 (B4-12 corrected: the references are MIT, not PolyForm) | B1-7 → Q27, answered by D31 |
| 12 | ADRs | [ADR-0025 to ADR-0031](../../adr/README.md) | batch 5 fixes (B5-1, B5-13 to B5-17) re-checked in validate round 1 | none |
| 13 | Backlog | [12](12-roadmap.md) § Backlog | batch 5: no finding on the backlog; re-read in validate round 1 | none |
| 14 | MVP | [03](03-vision-and-scope.md) § MVP | batch 1: fixed, re-checked in batch 2 | none |
| 15 | Roadmap | [12](12-roadmap.md) § Order: the riskiest part first | B5-3 (notes and history on fixtures until consent) re-checked in validate round 1 | none |
| 16 | Migration | [12](12-roadmap.md) § Migration | batch 5: no finding | none |
| 17 | Testing and acceptance | [11](11-quality.md) | B5-5 to B5-8 re-checked in validate round 1 | none |
| 18 | Traceability | [04](04-requirements.md) § Traceability | batch 1 rows re-checked in batch 2; batch 3 rows (F6, T1, T4, T12) in batch 5 | none |
| 19 | Risks | [12](12-roadmap.md) § Risks; [09](09-security-and-privacy.md) § Residual risks | B4-11 re-checked in batch 5; B5-12 re-checked in validate round 1 (two of five rows read) | none |
| 20 | Open questions, disagreements | [register.md](register.md) | validate round 1: citations pass; V1-5 (D29 rationale attributed) re-checked in validate round 2 | Q26–Q30 answered: D30, D31, D34, D35, D36 |

[10](10-licensing.md) (licensing, terms, data terms) supports 11 and 19: batch 5, B5-9 to B5-11
re-checked in validate round 1 (the data-terms table not read as a whole).

## Rules this study keeps

- **Concepts only from copyleft, non-commercial or unlicensed references.** Nothing from a row flagged
  `concepts_only=yes` is copied, translated or bulk-imported. Peguwire is all rights reserved, so only
  ideas described in our own words may come from them.
- **Nothing is cloned or run** from a reference. Reading goes through the GitHub API and the web.
- **Probes run outside the repo** in a scratch folder, a scratch Herdr Core session and the test VMs.
  They record counts, timings and outcomes only.
