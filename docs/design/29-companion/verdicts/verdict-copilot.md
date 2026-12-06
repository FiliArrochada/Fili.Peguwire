I'll read the package first, then write the verdict.

# Copilot's independent verdict (Stage 6)

I wrote this from the package alone, before seeing any Claude text.

## 6. What I read, and what I sampled

**Read in full:**
- `00-map`, `02`, `03`, `10`, `11`, `12`, `register`, `reviews/stage5-adversarial`
- `references.csv`
- `04`: the FR and NFR tables and the traceability section, but not its opening lines 1–24
- `01`: lines 190 to the end

**Sampled:**
- `09`: the section headings and the residual-risks section
- ADRs 0025–0031: the status lines only, plus 0025's "Outstanding uncertainties"
- `proposals/cross-review`: a few rows
- the catalogue: row counts only (145 rows, 113 `verified-code`, matching 02 §6)

**Not read:** `05`, `06`, `07`, `08`, `01` lines 1–190, `research/notes/*`, `voice-platforms.md`, `agents-docs-review.md`, the two proposals.

**Not verified:**
- Any claim about `src/` code. I did not open code.
- Any catalogue row's evidence cell.
- Whether the four-file `crosscheck-*` list covers all ten deep reads. I only inferred this from the file names.

**Scan:** a pattern search of the whole `29-companion` folder found no drive-letter paths and no email addresses. I did not check for other workspace project names. `13-verdicts.md` does not exist yet, so none of this covers it.

## 1. The gate

I found no ground for "not met" on any item.

| # | Item | State | Evidence | Stage 5 findings that bear on it | Gap and who closes it |
|---|---|---|---|---|---|
| 1 | Research is evidence-based | **Met**, with limits | `references.csv`: 26 rows = 25 references plus D01, a link list. Ten rows are tier `deep`, which matches D11. `stars_not_evidence` is a column. Licences, pinned SHA and bus factor are recorded per row. The catalogue has 145 rows, 113 of them `verified-code` (78%), as 02 §6 says. | none on the research itself | The evidence is code **read**, never run (00-map, *Rules*). Six of the ten deep reads show no `crosscheck-*` file. That is my inference from file names, not a check. |
| 2 | Existing functionality is accounted for | **Met** | 02 §2 gives a keep / extend / introduce verdict per component and names the ground rules. §3 baselines T1–T4. §5 lists the risks to the existing app. 12 *Migration* says `AgentContractTests` stay unchanged. | #8 (names), #6 (live re-read, `ILocalProcesses`) | The baseline is one machine, a Debug build, the demo core and a pt-PT UI. T3 was never timed. So M3's baseline is a step count from code, not a measurement. 02 says so itself. |
| 3 | Requirements are coherent | **Met** after Stage 5 | 04 FR-1 to FR-35 and NFR-1 to NFR-11. 03's F-rows map to them (04 traceability). Stage 5 found 34 merged weaknesses, many of them contradictions between pages. | #27, #28, #30, #32 (contradictions, all fixed) | (a) `00-map`'s state line is stale: it says "Stage 5 is in progress", and its row for the review page says "validate round next". That is a **fix in this stage**. (b) FR-6 and FR-9 are very long compound requirements. That is a complexity risk, not a contradiction. |
| 4 | Significant architectural decisions are documented | **Met**, as far as I read | ADRs 0025–0031 all carry `Status: proposed`. D13 requires an ADR for the project split. 0025 strikes through its answered uncertainties and keeps the open ones. | #28 (ADR-0025 and 01 gave the phone BR1; now "superseded in part by D27") | I read statuses and 0025 only, not the ADR bodies. |
| 5 | Security and privacy are integrated | **Met as design**, unproven as code | 09 has a threat model T1–T17, scenarios S1–S25, containment, consent, stop and residual risks. D14, D20, D28, D30 and D33–D35 are traced in 04. Platform facts F2–F4 were measured. | #1–#12, #14, #22 (breaks, fixed). Ten of the Stage 5 re-checks (A-5, A-10b, A-13, A-15, A-16 point 5, B-1, B-4, B-7, B-10, B-18) were judged from the table, not the page text. | Everything here is paper plus four small probes. Phase 1's gate is where it is proven. Claude's init-before-input order and Copilot's flags are unverified (12, *Risks*). The Stage 5 round-2 fixes (R′-1 to R′-6) had no further fresh-reviewer pass, by Stage 5's own admission. **Closer: phase 1, a later phase.** |
| 6 | The MVP is feasible | **Partly** | 03 has nine rows F1–F9 and 12 has six phases. All time targets are provisional. Measured: Claude 2.1 s / 3.1 s, Copilot ACP 2.2 s. BR2 is unmeasured (D15). | #1, #14 (a bigger build: `peguwire spawn`, a suspended-start job, a hand-written JSON-RPC loop), #15 (voice) | **Gap:** the MVP is large for M1–M4. It needs a NativeAOT helper, process containment on two OSes, a consent gate, four languages and a four-platform pass. Voice for pt-PT depends on cloud speech whose terms are unread (see risk 2). **Closer:** the owner accepts the risk, and phase 1's gate then tests it. |
| 7 | Dependencies are understood | **Met** | 10 lists the agents' terms, speech engines, packages (none new for the helper) and data terms. 10 *Open legal questions* has six items, with Copilot's terms and every receiver's data terms marked "not read". | #29 | Understood, not resolved. The unresolved terms gate Copilot BR1 and cloud dictation (12). The MCP specification's licence is "unverified". **Closer: the owner and later phases.** |
| 8 | Acceptance criteria are testable | **Met** | 03 gives each F-row a live acceptance test. 11 has 11 acceptance criteria and a rule that a test counts only after it fails once on a planted bug. 04 gives a verification column for every FR. | #22 (T1 falsifiable), #23 (BR5 masking), #24 (p90 over at least 20 turns) | T1's model-behaviour sample is reported as a rate, not pass/fail (11). Many thresholds are "provisional". |
| 9 | Implementation milestones are traceable | **Partly** | 04 maps feature → FR, decision → FR and threat → FR. 12 names an ADR or threat per phase in its "Proves" column. | #25, #28 (phase order) | **Gap:** I found no table mapping each Must FR to its phase. For example, I could not place FR-19, FR-26 or FR-31–FR-35 in a phase from 12. I checked 04 and 12 only. **Closer:** the phase-1 planning collaboration, or a small table added here if the owner allows it. |
| 10 | Material disagreements are resolved or escalated | **Met** | register X1–X4 each have an outcome. Q13–Q29 are answered (D14–D35). D18 is the owner's accepted risk. Stage 5 escalations → D32–D35. | Stage 5 C′'s DISAGREE was closed by fixes, plus Q29 → D35 | The C′ fixes were checked by Copilot from page text and not by a third pass. That is a thin check, and Stage 5 says so itself. |
| 11 | No important assumptions remain hidden | **Met as far as the review could find** | I read the 12 *Risks* table, the 09 residual risks, 0025's uncertainties, and searched for "unverified" and "provisional". | none | My search was for stated assumptions only. The unstated ones I found: (a) nothing shows anyone wants this. The case rests on step counts and persona reasoning, not on demand (D2 says "for others", and no one else was asked). (b) The baseline generalises from one Windows machine. (c) Agent CLIs keep their flags stable. (d) Many numbers are provisional: 500 characters, 30 turns, 40 characters, 60 s. **Closer: the owner.** Item (a) should be named in the recommendation. |

## 2. Outcome: M1–M4 only

**Reasons:**
- "Nothing" discards a brain-free slice (F1, F5, BR5) that spends no quota, adds no data path and needs no terms. 03 calls this the first slice.
- "All" includes M5 (a face) and M7 (general help). Those conflict with D8, D24 and D12, and 02 §4 treats the face as presentation, not a gap.
- M2 and M4 have measured step baselines (T2: 4 steps; T4: n + 1) that a companion can beat.
- M1 is the weakest of the four. T1 is already one step, and 02 says so.

**What would change it:**
- BR5 only: phase 1 fails its gate for Claude and Copilot, or D18's terms are enforced, or pt-PT voice cannot ship.
- Nothing: the owner decides the large containment build is not worth a feature set that mostly delivers briefing and ordered lists.
- All: people using the MVP ask for a face.

**Staging:** I would have the owner decide the outcome per phase gate. The cheap, safe slice (phase 3's BR5 and briefing) should not wait on phases 1–2's heavy security build for BR1.

## 3. Top risks

1. **D18's terms** (10, *Open legal questions* 1). The owner chose to proceed, and the Claude terms text remains a risk for BR1 on a subscription.
2. **pt-PT voice.** F1 found the Windows desktop has en voices only, and en-US recognition only. X3's evidence says no local pt-PT recogniser exists on any head. So P2 (the European Portuguese speaker) depends on cloud speech, whose terms are unread (10). M3 is the merit with the biggest real gain (02 §3), and it is the most exposed.
3. **Containment rests on agents' own enforcement** (D14). Copilot's hidden tools were still attempted (01). Claude's init-before-input order and Copilot's flags are unverified.
4. **Complexity of the consent rules** (FR-6, FR-9, D33). Each fix added a clause. The rules are long and easy to get subtly wrong, and Stage 5's rounds show how many weaknesses were there.
5. **Time targets and BR2 are unmeasured.** The risk is a brain that meets no target and is therefore never offered.
6. **Independence is thinner than the plan's wording.** Claude wrote the package. Stage 5 reduced that, but one of its re-check rounds was by Copilot alone.

## 4. What I would not build

- Terminal text for a brain (D22, as decided).
- Anything that ends or removes a terminal, or stops a core (FR-22).
- A spoken or typed "yes" that approves a *New terminal* proposal, or any permission prompt.
- Cloud speech that confirms anything.
- Facts extracted about the person; the companion's own remarks.
- Live2D or VRM faces; built-in integrations.
- BR1 on the phone in the MVP (D27).
- Copilot as BR1 until its terms are read and its self-test passes (D34).
- A local model download.

## 5. Where I disagree with the package

1. **The desktop word confirmation (D21, D33) buys little for its cost.**
   - It saves one tap.
   - It rests on a local recogniser. F1 shows only en-US exists on this desktop, and X3's evidence says none exists for pt-PT.
   - It carries the most intricate rule in the package (FR-9).
   - Two of Stage 5's escalations (D33, D35) and several fixes came from it.
   - I would offer the owner the option of the button only in the MVP, with the word confirmation held for later.
   - This does not contradict D33. D33 narrows an allowed behaviour and does not require it. It is a question for the owner, not a design change.
2. **The package has no stated differentiation.**
   - 03's "Features recommended from the references" lists what to adopt.
   - 02 §6 lists what is strongest in the references.
   - Neither says what Peguwire offers that the references do not.
   - Any such claim must be of the form "none found among the 25 references read, 10 of them in depth, in a 145-row catalogue (list: `references.csv`, `feature-catalogue.csv`)". I did not check the catalogue for it. I did not find the claim made.
3. **Stale map.** `00-map`'s state line and its Stage 5 row are out of date (item 3 above).
4. **A thin base for "phased and traceable".** No Must FR is mapped to a phase (item 9).

**Position of this verdict:** M1–M4 only, with the conditions above. I recommend nothing be built beyond planning until the owner decides separately on each approval.
