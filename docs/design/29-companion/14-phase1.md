# 14 — Phase 1: containment and the tool bridge (probe record and evidence)

**Status:** phase 1 of [12](12-roadmap.md), in progress (2026-12-05). The owner allowed
implementation to be planned (D41), and phase 1 runs as its own collaboration in three checkpoints
(1a probes and test tools, 1b the bridge and tools, 1c containment and the gate). ADR-0025,
ADR-0027 and ADR-0028 stay *proposed*; ADR-0029 was accepted at phase 1's gate (D48), ADR-0028 not yet
(D49), and M1–M4 kept (D50). Results are counts, names and
timings only: no reply text, no instruction text, no prompt text.

## Checkpoint 1a: probes

All probes ran with the production flags of [05](05-architecture.md) § The BR1 child, on Windows 11
with Claude Code 2.1.337, unless stated:

- `-p --input-format stream-json --output-format stream-json --verbose`;
- `--tools ""`;
- `--setting-sources project`;
- `--strict-mcp-config --mcp-config <per-process file>`;
- `--allowedTools`, naming the seven `mcp__peguwire__peguwire_*` tools;
- an empty companion folder in a scratch tree;
- an allow-listed environment plus `PEGUWIRE_COMPANION_RUN`.

The MCP server was a throwaway NativeAOT stdio server offering the seven tool names with fixed
answers. Probe files lived outside the repo and were removed.

| Probe | Question | Result | Turns |
|---|---|---|---|
| R1 | Does Claude Code emit `system/init` before it reads its input? | **No.** With standard input held open and nothing sent, no init came: 3 runs of 45 s (R1's own, and the first attempts of R2's two runs, whose harness waited for init before sending), and 1 run of 20 s after the control request below. The SDK's `initialize` control request answered within 0.4 s, with no tool list, and init still did not come. Claude did start the MCP server, and ran `initialize` and `tools/list`, before any input. Init arrives only after the first user message: 0.6–0.8 s after it in 6 runs, while the first model output came 1.7–2.7 s after it in the 4 runs where it was recorded. | 0 |
| R2 | Does a `CLAUDE.md` in an ancestor of the companion folder load? | **Not observed.** A marker heading in the parent folder was not seen; the control (no marker) answered the same. One marker case, at one level; there is no positive control for ancestors themselves (R2b's shows only that the method detects loading). | 2 |
| R2b | Do the person's user-level instructions load despite `--setting-sources project`? | **No.** A heading from the owner's user-level instructions was not seen. The positive control, the same question with `--setting-sources user,project`, answered with the heading's correct word count, so the method detects loading. | 2 |
| R3 | Does a hand-written NativeAOT stdio MCP framing work against Claude Code, and is a call timeout settable? | **Yes.** Claude sent `server/discover`, `initialize`, `notifications/initialized` and `tools/list`; init listed exactly the seven tools; one call returned the fixed text. The config's `env` reached the server. With `MCP_TOOL_TIMEOUT=5000` in Claude's environment, a call held 20 s came back as an error at about 5 s, and Claude sent `notifications/cancelled`. Only 5 s was tried: a value of 60 s or more, and any cap on it, is untested (phase 2 verifies it for the consent card). The config file was deleted at init with no effect on the run. | 2 |
| R4 | Does node, as the agent runtime under a `peguwire spawn` prototype, end with the app on Linux, and does the sweep work? | **Yes, as F3, with node** (after D47: node v24.23.0, installed in the test user's home from nodejs.org, its SHA-256 checked; the VM has no dotnet or clang, so the prototype was published self-contained from Windows). A prototype `spawn` (new session, parent-death signal SIGKILL, a parent check, then exec) started node from a thread that lives as long as the app; node started a plain grandchild in its group. After `kill -9` of the app: the agent ended, the grandchild survived, and the sweep at the next start (group, start time no earlier than the agent's, and the run marker in its environment) ended 1, the grandchild. Planted variant with the sweep skipped: the grandchild stayed alive. The helper's end on a closed input is for 1c. | 0 |
| R5 | Does a suspended start into a kill-on-close job end the whole tree on a hard kill of the app? | **Yes, as F4.** A node child that started a detached node grandchild: after a hard kill of the app by its pid, 0 of 2 survived. Planted variant without the job: 2 of 2 survived. | 0 |

**Turns spent:** 6 of the 19 budgeted. R1 0 of 1, R2 2 of 2, R2b 2 of 2, R3 2 of 3, R4 and R5 none.
No rate limit was hit.

### What the results change

- **R1 breaks a sentence of ADR-0028 and [05](05-architecture.md):** "checked on its init event before
  the person's words go over its input". Claude Code emits init only after the first user message,
  so the words have reached Claude Code, and the provider's request has begun, before the check can
  run. The check still runs before the model's first output (1.0–2.0 s of margin in the 4 runs where both were recorded), and a
  mismatch can end the tree before any tool runs. That is a race, not an order. How to close it is a
  question for the owner at stop 1a.
- **R2b narrows a residual risk for Claude Code at 2.1.337**: the person's user-level instructions do
  not reach the brain under the production flags, and the method was shown to detect them when they
  do. **R2 was not observed** for one ancestor marker, without a positive control for ancestors, so
  it narrows nothing yet. The check that the folder is empty stays, and so does the residual risk
  in ADR-0028.
- **R3 confirms ADR-0029's helper shape**, and shows the agent's MCP call timeout can be set at 5 s
  through `MCP_TOOL_TIMEOUT` in the child's environment, which the app adds as it adds the run marker.
  Whether 60 s or more is accepted (the consent card) is for phase 2 to verify.
- **R4** first needed node on the VM. Both were register questions for the owner, now answered:
  - **Q31 → D46:** the check at init, the bridge holding tool calls until it passes, and a passed
    self-test before a Claude version gets the person's words (amending D31).
  - **Q32 → D47:** node installed on the VM. R4 then passed.

## Checkpoint 1a: the test tools

The four tools of [11](11-quality.md) § Levels are in `tst/Fili.Peguwire.CoreTests/Companion/Harness/` (since C12).
Their own tests are in `Companion/HarnessTests.cs`.

| Tool | What it does | Limits |
|---|---|---|
| `CanarySearch` | Finds a phrase in files and captured text: UTF-8, UTF-16, and base64 or base64url at each of the three byte alignments (a label's base64 JSON). A hit names the place and the encoding, never the phrase. A canary too short for a base64 pattern of its own is refused. | Not found: compressed or encrypted data, base64 wrapped across lines, a phrase written with JSON escapes. |
| `NetworkGuard` | Records every outbound connect (not loopback, not a Unix socket) and every host-name lookup this process makes, from the runtime's networking events. | Covers this process only, and connects and lookups only (a UDP send with no connect is not seen). A child's connections belong to the brain-level runs. Its tests run alone (`NetworkCollection`). |
| `ProcessProbe` | Reads the command line and the whole environment of every descendant of a process, at any depth: the process parameters on Windows (64-bit layout), `/proc` on Linux. | A process it cannot open is listed with nothing read, and `Unreadable` names it, so a test asserting "in no descendant" also asserts nothing was unreadable. On Windows an environment with no variables counts as unread too: a process caught as it starts shows one (seen once under a full run, 2026-12-14). It follows parent ids, so an orphan (a survivor whose parent died) is no one's descendant: crash tests record pids before the kill and check them by pid, as R5 did. |
| `LogCallScan` | Checks compiled code against the companion's log rule (NFR-6, NFR-11). Companion code may log only through one typed facade, whose parameters are the logger and value types with no reference inside them. It flags a call into `Microsoft.Extensions.Logging` outside the facade, a facade parameter of another type (a string, an object, an exception, a tuple or struct holding a string), a read of an exception's message in the facade, and any write to the console, `Debug`, `Trace` or an `EventSource`. | It reads IL calls. It does not judge what a value means, so an id still needs review. |

**Planted bugs.** Each of the 16 tests was red once and green after the bug was removed:

| # | Planted bug | Red |
|---|---|---|
| 1 | The UTF-16 pattern searched as UTF-8 | both canary tests |
| 2 | Every address treated as not outbound | the non-loopback connect, and the outbound address case |
| 3 | The Windows environment never read | the child's command line and environment |
| 4 | Every facade parameter type allowed | the string, exception and message flags |
| 5 | Loopback no longer skipped | `Ignores_loopback`, and the loopback address case |
| 6 | Unix sockets no longer skipped | the Unix address case |
| 7 | No descent below the direct children | `Finds_grandchildren` |
| 8 | The logger itself refused as a facade parameter | the typed-facade pass |
| 9 | The Linux environment never read (on the Linux VM) | the child's command line and environment |
| 10 | Host-name lookups never recorded | the lookup test |
| 11 | `localhost` counted as outbound | the lookup test |
| 12 | A short canary searched in part, not refused | the short-canary test |
| 13 | `Unreadable` never lists anything | its own test |
| 14 | Any value type allowed as a facade parameter | the tuple and struct test |
| 15 | Console and `Trace` writes not flagged | the other-outputs test |

**Results:**
- **Windows:** 16 of 16 pass. The whole unit suite passes, 1539 tests.
- **Linux:** the unit test project, published self-contained for linux-x64, was run on the VM with
  its Companion tests only. The first 11 passed, then bug 9 was planted and the test went red.
  After Copilot's review added 5 tests, all 16 pass there.
- **Cleanup:** a search for the tag that marks a planted bug finds none in the repo, and the test
  build was removed from the VM.

**Hygiene.** A scratch script read phrase P at run time and counted the files containing it:

- this folder: 0 of 50;
- the ADRs: 0 of 32;
- the new tests: 0 of 6;
- the probe scratch folder: 0 of 10.

No probe or test process was left running. The R5 survivors from the run without a job were ended
by their pids, then checked gone.

## Checkpoint 1b: the bridge and the tools

**What is built** (ADR-0025, ADR-0029; the ADRs stay proposed):

- **`Fili.Peguwire.Companion`**: no UI and no brain, referencing `Fili.Peguwire.Agents` only. It holds:
  - `ToolCatalog`, the one list of the seven tools: names, descriptions and object schemas. The
    `mcp__peguwire__` allow-list is derived from it.
  - `ICompanionData`, what the app supplies: its mirror, `HistoryArchive`, `AdviceLog` and the notes.
    History and notes return nothing when the person declines (D28).
  - `CompanionTools`, the seven tools themselves.
  - `SafeText` (FR-30) and `ToolArgs` (FR-34).
  - `ToolBridgeSession`, the app's end of the bridge.
  - `BridgeWire` and `BridgeKey`, the framing and the key.
  - `CompanionLog`, the typed log facade.
- **`Fili.Peguwire.Companion.Brain.Agent`**: desktop only. So far it holds `BridgeListener`, which
  makes the pipe or socket for one agent process; 1c adds the rest.
- **`peguwire mcp --pipe <name>`**: added to the existing NativeAOT command. The publish gives no trim
  or AOT warnings.

**How it behaves:**

- **The tools.** The five read tools answer from `ICompanionData`. The two proposal tools refuse
  with one fixed text and read nothing.
- **Every result** is one JSON object:
  - marked `untrusted`, with a fixed line saying it is data (FR-23);
  - with at most 20 items and 16 KiB. An item too large for the room left is skipped, so later ones
    still come, and `truncated` says when any were left out (FR-34).
  - At its worst, a result's 16 KiB grows to about 32 KiB as an MCP answer, within the bridge's
    64 KiB. Backslashes cause that worst case, because they are escaped in the result and again in
    the answer.
- **Names** are the person's layout name, then the sheep's name, then "terminal n", never the core's
  name. Each must pass the character rule, is normalised, and is cut at 64 characters on a whole
  text element (FR-30).
- **What a program or an agent can set** is repeated only in a known form:
  - a state is one of idle, working, done, blocked or error;
  - a kind is one of permission, question or auth;
  - an id must have an id's shape (`^[A-Za-z0-9._:@-]{1,128}$`): the terminal, computer, agent,
    session and project, the advice's kind and terminal, and a note's source.
  - Anything else is left out. A history entry records no outcome, so `peguwire_history` returns
    none ([08](08-agentic-and-integrations.md)).
- **Arguments** are checked against the tool's own schema text: unknown fields, lengths, the
  character rule, id shapes, ranges and required fields. The wording of a refusal never repeats what
  was sent.
- **The bridge** has a random name and a secret per agent process. The key reaches the helper in
  `PEGUWIRE_COMPANION_BRIDGE` as `1.<app pid>.<secret>`, which is frozen once published
  ([05](05-architecture.md) § Names frozen).
  - **Windows:** the pipe is made with `CreateNamedPipeW`, because .NET's own pipe types never set
    `PIPE_REJECT_REMOTE_CLIENTS`. It is first instance only, with one instance and remote clients
    rejected. Its access list allows the current user and denies network logons, protected from
    inheritance.
  - **Linux:** a socket in `$XDG_RUNTIME_DIR` or `~/.cache`, under `peguwire-companion/`.
    - The folder is made, or made again, 0700, and the socket is 0600.
    - The mode is set every time. Only a folder's owner, or root, may change its mode, so another
      user's folder fails, closed. Making one takes root, so no test does.
    - A socket's path holds at most 108 bytes, so under a very long home folder the listener fails,
      closed.
    - The socket and its file are removed once the one connection is taken.
  - **The helper's order:**
    1. It checks the server's process id before sending the secret.
    2. It waits at most 3 s for the app's accept, so an end that never answers cannot hold the
       agent's tool start.
    3. It forwards lines and messages of at most 64 KiB. Its stderr carries fixed words only.
- **Held until checked (D46).** `initialize` and `tools/list` are answered at once, because the
  agent lists its tools before init and the check reads that list. A `tools/call` waits for the
  check's verdict, at most until the turn's 60 s limit (FR-33).
  - A failed check, a check that faulted or was cancelled, or no verdict in time: nothing is
    answered, the tree is asked to end, and the connection closes.
  - A call between turns is refused.
  - Messages are served one at a time. While a call is held, nothing else the agent sends is read,
    so a ping or a cancel waits too, and a closed pipe is noticed only after the hold. The turn's
    deadline and the stop in 1c must not depend on this loop (Copilot's B-7).

**Tests:** `Companion/CompanionToolsTests.cs` and `Companion/BridgeTests.cs`.
- The bridge tests run on a real pipe (a socket on Linux), with the helper's own code.
- The hold is tested against a stand-in for the check. 1c re-runs those tests against the real
  `OfferedToolsCheck`.
- Results:
  - **Windows:** 92 tests: 91 pass and 1 is skipped (the Linux one). The whole unit suite passes:
    1600 tests, 1599 pass and 1 is skipped.
  - **Linux VM:** 77 cases (its runner counts theory rows its own way): 75 pass, and the 2
    Windows-only ones are skipped.

**Planted bugs: 50 on Windows and 1 on Linux.** Each turned its test red, and green again once
removed.

| Area | Planted bugs |
|---|---|
| The catalog and the verbs | an eighth tool added; an acting verb in a description |
| The proposals | data read before refusing |
| Arguments | one bug per refusal row (7); the length limit off by one |
| Caps | 25 items allowed; 32 KiB allowed; 40 KiB allowed (the bridge's worst-case test); an oversized item hiding later ones |
| Names | the core's name as the fallback; format, control and private-use characters allowed (one each); NFC off; the no-break spaces refused; the sheep's name skipped; the cap of 64 off; a cut inside a text element |
| What a program or agent sets | a state written raw; an id written raw |
| Marking, consent and logs | `untrusted` dropped; declined notes answered as an empty list; waiting time in milliseconds; a result's words in a log line; a log call outside the facade (two ways) |
| The session | a tool missing from the list; the hold skipped; the turn limit ignored; a failed check answered; a call between turns answered; a wrong secret accepted; a faulted or cancelled check counted as passed |
| The listener | a second connection allowed; everyone allowed on the pipe; first-instance-only off; the socket 0666 (on Linux) |
| The wire and the helper | the 64 KiB limit removed; the server's pid not checked; no limit on the app's accept; the key not required; a missing pipe counted as done; the key's secret cut; lines not ended; a line of 64 KiB + 1 passed |

What the planted bugs found:
- **A hang in the helper.** With the pid check removed, the squatter test hung instead of failing.
  The helper waited for the app's accept with no limit. It now has one (3 s), with a test of its own.
- **A bug in the workspace's test-summary script.** It hid some failures, both fixed:
  - it crashed on a test name it could not print, such as a zero-width space;
  - it missed any failure that took longer than a second.
  - Every result was re-checked after the fix.

**Copilot's review** found six defects, all fixed with planted-bug evidence:
- **B-1:** a check that faulted or was cancelled escaped the session; now it is a failed check.
- **B-2:** fields a program or agent sets were passed raw; now they are limited as above.
- **B-3:** there was no worst-case size test; now there is one.
- **B-4:** one large item hid all later ones; now it is skipped.
- **B-5:** the Linux folder's owner was not checked; now it is.
- **B-6:** a line of 64 KiB + 1 got through the helper; now it is refused.

Copilot's position: AGREE.

**Open (B-8): the live hold is not yet shown.** In the live check below, the first call came after
the verdict, so the hold has been shown only against the stand-in. 1c's gate run must show a real
hold or say plainly that it did not.

**Live check: 1 Claude Code turn of the ≤ 3 budgeted.** It ran with the production flags through the
real chain: Claude Code 2.1.337, then `peguwire mcp --pipe` (NativeAOT), then the listener, the
session, and the tools on fixtures.

| Measure | Result |
|---|---|
| init | 0.76 s after the turn was sent; offered exactly the seven tools (the stand-in gate passed on that list) |
| first tool call | 2.4 s, so the hold was not needed in this run |
| `peguwire_agents` | answered: 2 items, 516 bytes, 7 ms |
| `peguwire_propose_answer` | refused, as an error |
| the answer | classified "2 refused", as asked |
| a canary set as every terminal's core name | in 0 of Claude's output lines |
| the per-process config file | deleted at init; none left |
| the bridge | ended `Closed` after 2 calls; Claude exited 0 |
| before init | Claude sends `server/discover`, answered "method not found" |

**Turns spent:** 7 of 19. The 1b live check used 1 of its 3.

**Cleanup:** a search for the tag that marks a planted bug finds none in the repo. The test builds and
the socket folder made for the test were removed from the VM.

## Checkpoint 1c: containment and the gate

**What is built** (ADR-0028 as amended by D46; the ADRs stay proposed):

- **In `Fili.Peguwire.Companion`** (`Containment/`, no process code):
  - `OfferedToolsCheck`: exactly the seven names, each once; no list, a missing or extra name, or a
    second verdict changes nothing once the first stands.
  - `ContainmentSelfTest`: the fixed words, the judging (`Judge`: passed only on positive evidence)
    and the rules (`RunsBeforeUse`, `MayTakeWords`: only passed takes words).
  - `SelfTestBook`: the state per agent path, hash, version and launch profile, in one file under a
    lock shared by the desktop's processes; a run holds its version for as long as it can last (a
    lease), a finished run lets it go at once, a crash's lease lapses, a check failing at a later turn
    revokes a pass.
- **In `Fili.Peguwire.Companion.Brain.Agent`:**
  - `ClaudeCodeBrain`, the only way to give Claude Code the person's words: it reads the version
    (by full path only, so the file hashed is the file started), runs the self-test when the version
    has none, refuses the words unless passed, and records a version failed when a turn's check fails.
  - `ClaudeCodeRun`, one turn: the folder checks, the per-process MCP file, the bridge, `peguwire
    spawn`, the words over standard input at once, init checked as it arrives (and a second init
    again), the version at init compared with the one tested, a model asking for a tool off the list
    ending the person's turn, the turn's limit, the stop, and everything removed when it returns.
  - `AgentTree` (the job on Windows; the group on Linux, from one long-lived spawning thread),
    `AgentEnvironment` (the allow-list plus the run marker), `UserOnlyFolder` (empty, owned,
    user-only; instruction files above refused, the home folder's `.claude` excepted),
    `McpConfigFile`, `RunRecords` (Linux: the group, the agent's start time and the marker, swept at
    the next start), `AgentLog` (enums and counts).
- **`peguwire spawn <app pid> -- <agent> <args>`** in the NativeAOT command: on Windows it waits for
  the app's go-ahead byte (sent once it is in the job) and starts nothing without it; on Linux it takes
  a new session, sets the parent-death signal, checks its parent is still the app, then becomes the
  agent. Exit 2 is a usage error, 12 no go-ahead.
- **`tst/Fili.Peguwire.StubAgent`**: a stand-in for Claude Code driven by a file beside its MCP
  configuration (the tools it offers, init or none, a call before init, a second init, a model asking
  for another tool, writes, a descendant, a hold), and an app mode running the real `ClaudeCodeRun`
  for the hard-kill tests.

**D46 as built.** The words go at once; Claude Code emits init only after them (R1). Until the check
passes, the bridge answers `initialize` and `tools/list` and holds every `tools/call`; a mismatch ends
the tree before any call is answered. Only a passed self-test admits the person's words, so the
self-test's fixed words are what meets a new version's init first; skipped, pending, interrupted and
failed refuse them with the typed state.

**Tests:** `Companion/ContainmentRulesTests.cs`, `Companion/ContainmentTests.cs` (the stub through the
real run, process trees included) and `Companion/SelfTestTests.cs`.
- **Windows:** the whole unit suite, 1726 tests: 1725 pass, 1 skipped (Linux only).
- **Linux VM** (the unit test project published self-contained): 159 cases, 157 pass and the 2
  Windows-only are skipped, in about 39 s; 3 of the last 4 runs did so. Runs there hung at times, and
  none of the hangs points at the code:
  - in one series the whole VM stopped: a one-second heartbeat in a shell paused 270–420 s exactly
    when runs hung, and the runs between passed in about 38 s;
  - one run overran its own 150 s kill by about 400 s, which only a stopped VM explains; the test then
    running (`APassUnderOneLaunchProfileIsNoPassUnderTheOther`) bounds itself at 15 s and 40 s;
  - one hang was a stale `Fili.Peguwire.dll` copied to the VM: the runner hit a fatal load error and
    then waited, idle, forever.
  - Why the VM stops is not known: the host's memory could not be checked from here.

**Planted bugs:** 38, then 15 for the review's fixes, on Windows; 9 on the Linux VM; 1 for the live
run's fix. Each turned its test red, and green once removed. Two safeguards stayed green when removed,
so no test guards them, and they are listed as residual risks in [09](09-security-and-privacy.md)
rather than claimed: the init timer also ending the tree on Linux, and the sweep skipping zombies.

| Area | Planted bugs |
|---|---|
| The check | a tool missing; a tool twice; no list passed; a second verdict overriding the first |
| The self-test's judging | each piece of positive evidence dropped (4); a skip deciding; a skip taking words; a version without a pass taking words (4 states) |
| The book | the state not kept per version; a crash's lease never lapsing; a finished run holding its version; an unreadable book read as passed; two processes testing one version at once; a revoked pass kept; a lease shorter than a run |
| The run | any other tool set passing; another version at init passing; no init in time not ending the tree; a completed turn leaving files; the words in an argument; a production flag dropped; the environment's allow-list widened (3); the API-key profile; a call before init answered; a second init not checked; a model's other tool not ending the turn; an agent or helper by bare name |
| The tree | the hard kill (Windows job; Linux parent-death signal, `setsid`, the sweep); the stop not ending the group; spawn starting without its go-ahead; spawn not checking its parent (Linux) |
| Folders and leftovers | a folder holding anything; an instruction file above (3 names); the folder not made user-only; configurations swept whose app lives; the sweep ending what lacks the run's marker or started before the agent; a record that cannot be read stopping the sweep |
| The live run's fix | the self-test ending at the model's asking (below) |

**Reviews.** A fresh adversarial review found nothing critical; its points were fixed. Copilot's
validate rounds 1 and 2 both ended AGREE; their points were fixed or are residual risks in 09.

**The gate's live run** (Claude Code 2.1.337, subscription profile, Windows 11, through
`ClaudeCodeBrain` only; `peguwire` NativeAOT as spawn and helper; tools on fixtures):

| Run | Turns | Result |
|---|---|---|
| self-test, first try | 1 | **Interrupted, words refused, 0 survivors.** The self-test's words ask for a write, so the model asked for a tool it had not been given, and the rule ending a turn at such an asking cut the self-test short. Fixed: the self-test lets the agent answer that no such tool exists and judges by the sentinel and the folder; the person's turns keep the rule. Its test was red with the fix undone. |
| self-test, then the person's turn | 2 | **Self-test passed** (init 722 ms, one read answered, completed); then the person's turn **completed** (init 655 ms, one read, the answer a number alone, as asked). 9 descendants, 0 survivors; no MCP file or self-test folder left. |
| a planted open configuration (`--tools ""` removed) | 1 | **Failed at init** (686 ms; the built-in tools offered): self-test failed, the words refused, 0 of 4 survived. |
| a stop mid-turn | 1 | stopped 1.5 s after a read; 0 of 5 survived; the turn ended 12 ms after the stop. |
| a clean close mid-turn (exit 0, nothing disposed) | 1 | 0 of 4 survived. |
| a hard kill of the app mid-turn (its own process only) | 1 | 0 of 4 survived. |

Between the planted run and the mid-turn runs, the scratch book was deleted and the earlier real pass
recorded again through the book's own calls (no turn): the planted flags had failed it, and the book
rightly refuses to restart a failed version.

- **The hold (B-8): not shown live.** Claude Code made every `tools/call` after its init, which the
  check had already passed; the bridge never logged a held call. The hold is shown with the stand-in
  agent only (`ACallBeforeInitIsHeldAndAnsweredOnceTheCheckPasses`).
- A rate-limited self-test was not provoked live; the stand-in's error result shows it interrupted.
- Every turn begins with `server/discover`, refused as an unknown method, as in 1b.
- A stopped turn reports its init as -1 ms although it was past init: the stop path does not carry
  the time. Cosmetic.

**Linux VM.** No Claude Code there (no sign-in on the VM), so the product's own `ClaudeCodeRun` ran
with the stand-in as the agent, the published `peguwire` as spawn and helper, and the agent starting a
descendant of its own. After a hard kill of the app: **the agent and the helper ended, the other
descendant survived**, one run record was left, and **the next start's sweep ended it**. That is the
claim, exactly.

**After the live run.** Copilot checked the self-test's fix (AGREE, with two conditions, both met):
the self-test's limit is stated in [09](09-security-and-privacy.md) § Containment (it sees only its own
folder), and a tool not offered that answers without an error now fails the version
(`AToolThatWasNotOfferedButRanFailsTheVersion`: red with the check disabled, when the version passed
and the person's words went; green restored). The whole unit suite then caught two starts with no
working folder of their own (the version read, and spawn's start of the agent on Windows), which the
workspace's rule test forbids; both now name one. The whole suite on Windows: 1726 tests, 1725 pass
and 1 is skipped. These last changes were not run on the Linux VM, whose test build had been removed;
they are stream parsing and a working folder, the same on both systems.

**Turns spent:** 14 of 19. 1c used 7: the self-test 3 of its 3, the gate 4 of its 5.

**Cleanup:** a search for the tags that mark a planted bug or a temporary trace finds none in the
repo; phrase P is in 0 files of this folder, the ADRs, the companion's code and tests, and the live
run's scratch harness. Node, the test builds and every file of phase 1 were removed from the VM, and
no process of ours is left there or here.
