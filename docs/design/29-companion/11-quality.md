# 11 — Testing and acceptance (Stage 4)

**Status:** design, 2026-12-05. How the companion is shown to work, and what counts as passing.

## Rules carried over

- **A test counts only after it has failed once on a planted bug**: break the code it guards, see it
  go red, restore it, see it green, and report the planted bug.
- **The riskiest part first**: the tool bridge and containment (ADR-0028, ADR-0029) are proven before
  the views around them ([12](12-roadmap.md), phase 1).
- **Live runs use a scratch Herdr Core session**, never the person's own core; the demo core
  (`--demo`) for anything visual.
- **Probes and live brain runs record counts, timings, tool names and outcomes only**, never prompts,
  answers or arguments ([01](01-brain-feasibility.md)).

## Levels

| Level | Where | What it covers |
|---|---|---|
| Unit | `tst/Fili.Peguwire.UnitTests` (and a companion test project beside it) | `ConsentGate` (words, binding, single use, expiry, D33's scope: length, kind, next input after the read-back, local recognition only), `PathConsent` per data class, the agent picker, `ProposalBook` (bound to target and hash, re-check), `OfferedToolsCheck`, the self-test's state machine, `BriefingBuilder` against fixed history and advice, BR5 answers, the store's export and delete |
| Contract | unit tests | the tool names and fields (frozen, [05](05-architecture.md)), object-typed schemas and object results (Gemini's strictness), the fixed tool list (FR-22), `AgentContractTests` unchanged |
| View | `tst/Fili.Peguwire.ViewTests` (headless Avalonia) | `CompanionView`, the briefing, Settings › Companion, the consent screens, the badge; every control named in the spoken tree; all four languages render |
| Integration | the demo core, UI Automation as in [02](02-assessment.md) §3 | step counts and times for F1–F4 against the baseline, with no default button counted as a step saved; proposals through today's dialogs; F2–F4 run through BR5 **and through a scripted brain** (a stub that answers from a script and calls tools), asserting the answer shown is the brain's, so the brain path is tested apart from BR5 |
| Brain | scratch folder outside the repo, scratch session, the agents installed on the machine | BR1 start, offered-tools check, self-test (passes only with a completed turn and a Peguwire tool call on the pipe; goes red on a planted open configuration; a rate-limited run is interrupted, not passed), resume, the new session after a release (D32), cancel; latency per brain over at least 20 turns, median and p90 (NFR-2); BR3 against a local server; BR2 against a real provider once a key exists (D15) |
| Security | as above, with four test tools built first ([12](12-roadmap.md), phase 1): a **network-blocking harness** that fails a test on any outbound call; a **process probe** that reads the command line and environment of the app's running children; a **log-call test** over the companion assemblies (typed fields only); and the **canary search** over logs, labels, documents, settings, crash dumps and exception text | every test in the threat model (T1–T17) and every failure scenario (S1–S25) in [09](09-security-and-privacy.md); T1 as a deterministic gate plus a recorded model-behaviour sample, which is reported, not passed or failed |
| Voice | per head and language that ships | F5, F6, F9's spoken parts; every spoken alert also has a window notice (a view test over each alert kind); the unverified cells of [07](07-voice-vision-avatar.md) resolved before a feature is offered there |

## A pass per platform

Each on the machines the workspace has ([D6](register.md)), following the test-VM notes:

| Platform | Machine | Covers |
|---|---|---|
| Windows desktop | this machine | everything; BR1 Claude and Copilot; Windows voices and constrained recognition, after a read-only listing of the installed recognisers and voices per language (F1 did this: en voices only, en-US recognition only; the Server VM's catalogue is not the desktop's); the languages a typical install lacks checked as "silent with a notice" and, where the person installs them, as working; the BR1 child started suspended in its job object: no descendant after a stop, nor after the app is killed (F4 showed the mechanism: 0 survivors, 2 without the job) |
| Windows Server | the Windows test VM | the desktop head as installed; the speech packs actually present (Stage 2 found en-US only, no pt-PT recogniser; F1 found the same on this desktop) |
| Linux desktop | the Linux test VM | the desktop head; speech-dispatcher with espeak-ng (installed for the test, removed after); no local recogniser, so typing and buttons for F6; the stop by chord and button; a BR1 run with `peguwire mcp` over its Unix socket (the socket's folder and mode checked), started through `peguwire spawn`: no descendant after a normal stop; after the app is killed with SIGKILL, the agent and the helper end, and any other descendant still in the group is ended at the next start (F3: the parent-death signal reaches only the direct child; a plain grandchild survived) |
| Android | **a real phone** (D26) | F5, F6, F9, F2–F4 on BR2 (built in phase 6), consent screens, the store, a BR2 key created to need the phone unlocked; the emulator only for non-voice checks (it took no synthetic tap and had no recogniser in Stage 2) |
| Page | headless Chrome against a loopback gateway | BR5 answers, F1, the store in site storage |
| macOS, iOS | none (no Mac) | design only |

Test installs are removed afterwards (scratch session stopped, packages removed, VMs shut down), as in
Stages 1b and 2.

## Acceptance criteria

The MVP passes when, on the platforms above:

1. **Every MVP row's live acceptance test passes** ([03](03-vision-and-scope.md), F1–F9).
2. **The baseline is beaten in steps** (NFR-4): F1 in 1 step for any n, F3 in ≤ 2, F4 in 2, F6 in 2
   on a real phone. A row that only ties the baseline is reconsidered, not shipped as a gain.
3. **Time targets** (NFR-1 to NFR-3) are met per brain, median and p90 over at least 20 turns, before
   that brain is offered; misses are reported, not hidden.
4. **Every requirement marked Must** in [04](04-requirements.md) has its verification passing.
5. **Every threat and failure test** in [09](09-security-and-privacy.md) passes, each having failed
   once on a planted bug.
6. **The data rule holds:** the canary-phrase search finds nothing in logs, labels or core documents
   (T10), and `AgentContractTests` are unchanged.
7. **Four languages:** every companion string in all four (the build insists), and every voice cell
   that ships tested in its language.
8. **No local model** is downloaded (NFR-5), and a person with no brain gets BR5 with no error.
9. **Nothing existing regresses:** the whole unit and view suites pass unchanged, not only
   `AgentContractTests`.
10. **Packages:** every new package is in `Directory.Packages.props` and in each of the four heads'
    notices (`build/notices.cs`), and none is copyleft ([10](10-licensing.md) § Packages).
11. **Release notes:** `build/release-notes.cs -- --version unreleased` passes, and each reachable
    companion change has its line ([12](12-roadmap.md) § Release notes).

**Where evidence cannot exist at the gate**, the row is reported unverified and the feature does not
ship there: with no BR2 key (D15), the phone's BR2 rows are unverified and the phone ships BR5 only for
that build; with no real phone (D26), Android's voice rows are unverified and it ships typing and
buttons.

**If the MVP fails its gate**, the recommendation falls back as [03](03-vision-and-scope.md) says:
BR5 only (briefing, spoken alerts, code answers).

**Copilot review:** batch 5 (see the gate table in [00-map](00-map.md)); Stage 5 findings in
[reviews/stage5-adversarial.md](reviews/stage5-adversarial.md).
