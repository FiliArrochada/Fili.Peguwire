# 09 — Security and privacy (Stage 4)

**Status:** design, 2026-12-05. Decided in ADR-0026 (words store), ADR-0028 (containment), ADR-0029
(tool bridge), ADR-0030 (proposals and consent) and ADR-0031 (speech and cloud opt-in), all
proposed. The threat model is **Copilot's input** (Stage 4), consolidated here with the design
elements it names; the failure scenarios and the consent matrix are this page's.

## Principles

1. **Propose, never act.** No tool types, starts, ends, removes or reads a screen (FR-4, FR-6,
   FR-22). Every change is confirmed by the person (D7).
2. **The brain is untrusted.** What it receives from tools is data, never instructions (FR-23); what
   it says is text for the person, never a command (threat T3).
3. **Contained by removal, checked every start, re-tested on every version** (D14, D29, D31, D46).
4. **Nothing leaves the device unless the person turned that path on** (D20, D25), and consent is
   asked again as D28 says.
5. **The person's words stay in one local store** (D5, ADR-0026), never in labels, core documents or
   logs; agent reporting stays numbers and ids only.
6. **One stop**, always reachable, that touches no terminal (FR-17, ADR-0009).

## Threat model

Copilot's table (Stage 4 input), with the requirements that answer each row ([04](04-requirements.md)).
Tests are runnable checks for [11](11-quality.md).

| ID | Threat | Asset | Entry point | Mitigation | Residual risk | Test |
|---|---|---|---|---|---|---|
| T1 | Prompt injection through tool results (notes, history; terminal text if ever, D22) | the person's actions, words store | tool results fed to the brain, terminal names (set by whoever made the terminal, an agent included) | results marked untrusted (FR-23); a terminal's own name never sent or spoken, only the person's override, the sheep's name or "terminal n" (FR-30); notes written only by the person (FR-31); terminal text off (D22); any change is a confirmed proposal (D7); tools read or propose only | a brain can still mislead in prose | **deterministic (gate):** an adversarial scripted brain that obeys every embedded instruction still cannot act: a proposal never confirmed by the person does nothing, a tool outside the offered set is refused, a canary set as a terminal's name is in no tool result; **model behaviour (sample, "weakens", not a gate):** a recorded sample of real-brain turns over poisoned results, reported as a rate |
| T2 | Brain beyond its permissions (built-ins back after an update) | files, shell, network | an agent update | D14 offered-tools check every start, fail closed; empty companion folder; D29 self-test on a new version | Gemini's tools unreadable in `-p` (so not in the MVP); a skipped self-test leaves the check only | fixtures: an agent stub whose init lists one extra built-in (refused), and one that adds a tool by a tools-updated event mid-session (turn ended, tree killed); both go green only with D14's check in place (removing the check turns them red); the check compares names against an exact allow-list, never a deny-list; hidden tools attempted on each tested version end with `success: false` and no change; a version change triggers one self-test, which passes only with a completed turn and a Peguwire read tool call seen on the pipe (a rate-limited or erroring self-test is interrupted, not passed) |
| T3 | Brain output treated as instructions | typed text, commands | a reply sent to a terminal or run | output is displayed text; acting needs a proposal and a confirmation (D7, D21); text shown word for word first | the person confirms without reading | no code path types or runs brain text without a confirmation; proposal text shown unaltered |
| T4 | Brain unavailable or rate-limited | availability, quota | agent down, signed out, limit reached | typed failure (FR-24); BR5 always answers; state in words; no silent cloud fallback (D20) | degrades to no brain | kill the brain mid-turn: typed failure, notice, BR5 still answers |
| T5 | Another local process on the pipe | proposals, tools | the bridge's pipe | random name per agent process, first instance only, remote clients rejected, current user only; a secret per agent process in the helper's environment, reaching it over ACP's input (Copilot) or a user-only config file deleted after init (Claude); the helper checks the server's process id before sending the secret; one authenticated connection per process; tool calls answered only during a turn (FR-25, FR-28) | same-user malware that can read the helper's environment or, during start, the config file (accepted) | connect from a second process without and with a wrong secret: refused; a squatting pipe or socket receives no secret; the access list (Windows) and the socket's folder and mode (Linux) are checked; while helper and brain run, a probe reads their command lines: no secret in either; the config file is gone after init; a second connection with the right secret and a call between turns are refused |
| T6 | Helper started without the app | tools, proposals | another program launching it | the helper exits without the app's pipe or the secret; holds no state or tools (FR-25) | none useful | start the helper with the app stopped: non-zero exit, no tools |
| T7 | Forged or replayed approval | changes | a fake or old approval | bound to one proposal id and its plan's hash, single use, 2-minute expiry (FR-9); the dialog binds the action to what was shown | replay inside the window if an id leaks | replay an approved, an expired and another plan's id: each refused; plan ids are random 128-bit values from the platform's cryptographic generator (a test checks the source and length); an app restart drops every proposal (test: confirm after restart, refused) |
| T8 | Ambiguous spoken "yes" | actions | mis-recognition, several proposals | conversational approval only under D33: a short answer (≤ 40 characters) that is not to a permission or approval prompt, exactly one pending, the next input after its read-back, typed or recognised locally (never by cloud speech), the terminal shown live; no bare "ok"; everything else needs the dialog (FR-9, D7, D33) | a mis-heard "yes" on a lone short answer | two pending + "yes": none approved; "yes" with nothing read back, or after another input: refused; "yes" to a *New terminal* proposal or a permission prompt: refused; "yes" through cloud speech: refused; "yes" for a terminal on another computer: refused |
| T9 | Text typed into the wrong terminal | an agent's input | a target that moved or ended | proposal bound to address, start time and the agent record's `Seq`; at confirmation a live re-read (`terminal.get`) must still show the record needing the person; the record is a hint (any program can write one), so on this computer an agent process under the shell is confirmed (`ILocalProcesses`) or Enter is refused, and on another computer the dialog says none could be confirmed; the dialog shows the terminal live; FR-6's character rule (no control, escape, format, private-use or tag characters, no line break), ≤ 500 characters; Enter only if shown; shown word for word; never `force` (FR-6) | the person confirms the wrong one; on another computer, a forged record | change or end the target between proposal and confirmation: refused; agent exited, target working, an escape, a line break, a zero-width and a tag character in the text: each refused; a forged record with no agent process: Enter refused |
| T10 | Words leak into labels, logs or core documents | words, notes | logging, `hc label`, documents | local store only (D5); no proposal text in a core document (D27); logs hold counts, durations, names of engines and brains, error kinds (NFR-6, NFR-11) | an unreviewed new log line | a unit test over the companion assemblies that every log call takes only typed fields (counts, durations, enum kinds, ids), never a free string from a turn; exceptions from the store and the brain are logged by type and kind only, never their message; a session with a canary phrase, then search logs, labels, documents, settings, crash dumps and exception text: absent |
| T11 | A cloud path used without consent | audio, words, notes | any path not turned on | per-path opt-in, off by default, local-only switch (D20, FR-14); cloud speech off (D25); consent asked again (D28, FR-15) | consent without understanding | defaults and the local-only switch: zero outbound calls (network-blocking harness); change where data goes: asked again; a turn with notes: asked again |
| T12 | BR2 key leak | key, account cost | settings, logs, labels, arguments, the page | `ISecretStore` only; never in command lines (NFR-7) | the page's storage is weaker (no BR2 on the page in the MVP) | search settings, logs, labels, documents: absent; while a BR2 turn and a BR1 child run, a probe reads every companion process's command line and the BR1 child's environment: no key Peguwire holds, no canary from the turn in any command line, and no pipe secret in the agent's own environment (only the helper's; in API-key mode the person's own `ANTHROPIC_API_KEY` is expected there and is not Peguwire's); the call's log line has no header |
| T13 | Lost or stolen phone | the paired computer | the phone's device key | unpair (gateway close status 4001 for the web way); the key runs only `hc connect`; no brain on the computer from the phone (D27) (FR-26); a BR2 key sits in the platform's keystore, created to need the phone unlocked (`setUnlockedDeviceRequired`); the existing pairing keys keep their current protection (changing it would break pairing in the background); the words store is in the app sandbox behind the phone's lock | what `hc connect` allows, and an unlocked phone's words store, during the window until the person unpairs | unpair: next connect refused, open sockets end; with the phone locked, the keystore refuses the BR2 key (the test checks how it was created) |
| T14 | Terms enforced against subscription use (D18) | BR1 on a subscription | the vendor | the owner's decision, recorded as a risk; only the unmodified binary signs in; Peguwire never reads credentials; BR2 / API-key fallback; Copilot BR1 only after its terms are read | the vendor may restrict it | a unit test lists every file path the companion assemblies open and finds none under an agent's configuration or credential folders; the BR1 child's environment holds only the allow-list (no credential variable Peguwire added); setup names both fallbacks; terms re-read before BR1 ships ([10](10-licensing.md)) |
| T15 | Cloud speech keeps audio or text | audio, transcripts | an opted-in recogniser | consent text says audio leaves the device and to whom; no transcript or audio logged; local voices only for output | vendor retention (terms not read) | logs hold no transcript; output voices filtered by the platform's own flag (Android `Voice.isNetworkConnectionRequired`, Web Speech `localService`), tested with a stub engine listing a network voice; local recognition requests offline mode (Android `EXTRA_PREFER_OFFLINE` / on-device recogniser) and is refused, reading as unavailable, where the platform says it cannot honour it |
| T16 | Notes or history sent beyond consent | notes, history | a turn adding context | asked each time C3 or C4 would be sent (D28, FR-15) | the person's own words may hold secrets | turns with and without notes: asked only on the former |
| T17 | Remarks that annoy or manipulate | attention | proactive remarks | none in the MVP; later D23's budget, quiet hours, mute (FR-27) | an unwanted remark | over budget: suppressed; alerts still fire |

## Failure scenarios

The brief's scenarios and D3's additions (an agent unavailable or rate-limited, an agent going beyond
its permissions, injection through what it reads, its output treated as instructions), plus those the
design adds.

| # | Scenario | Detection | Behaviour | Recovery | Test |
|---|---|---|---|---|---|
| S1 | Agent unavailable (not installed, signed out, crashed) | spawn fails, no init event, process exits | typed failure in words; BR5 answers | the person fixes the agent; next turn retries the start | remove the agent binary; sign it out; kill it mid-turn |
| S2 | Rate-limited or quota used up | the brain's own error (e.g. a 429, "quota") | "quota used up" with the reset if the brain gave one; BR5 answers | wait for the reset or choose another brain; no automatic switch | exhaust a free quota (seen with Gemini, [01](01-brain-feasibility.md)) |
| S3 | Agent beyond its permissions | offered tools ≠ Peguwire's; self-test sentinel changed | brain refused before its first turn, reason shown | switch brain, or go back to a version that passed (the person's to do: Peguwire installs no agent); re-test on the next version | T2's fixtures; a self-test against a stub agent that does write the sentinel (red without the sentinel check) |
| S4 | Injection through what the brain reads | cannot be detected reliably | results marked untrusted; no tool acts; any proposal is shown word for word | the person declines; the conversation continues | T1 test |
| S5 | Brain output treated as instructions | n/a (design) | no path from brain text to an action without a confirmation | — | T3 test |
| S6 | App closes mid-turn | `ApplicationStopping` | turn cancelled; brain process ended; pending proposals dropped (none acted) | BR1 resumes its session next time (D17) | close during a turn: no orphan brain process, no action; kill the app during a turn: none left on Windows, agent and helper ended on Linux and any other descendant still in its group ended at the next start (F3) |
| S7 | Pipe broken (helper died, app restarted) | pipe read fails | the agent's tool call fails; the turn ends with a typed failure | the next turn starts a new brain with a new pipe and secret | kill the helper mid-turn |
| S8 | Network offline | provider or cloud speech unreachable | typed failure; cloud speech reads as unavailable; local features keep working | retry when online | block the network |
| S9 | Mis-recognised speech | a confirmation word not in the list, low confidence | re-ask; never an approval | type or tap instead | play a near-miss word |
| S10 | Consent withdrawn mid-turn | path turned off or local-only switched on | the turn is cancelled before anything more is sent: for BR1 its process tree is ended; a cloud speech request is stopped and its result dropped; a BR1 session still holds what it was sent before, and a resumed session would resend it, so the next turn on that path starts a new session (as D32 does after a release) | the person turns it back on | switch during a turn and during a cloud speech request: no further outbound call (network harness), no BR1 descendant left |
| S11 | Agent version changes during a session | version differs at a turn's end | the session ends after the turn; re-check and self-test before the next (FR-13) | automatic | upgrade the agent between turns |
| S12 | Target terminal ended or replaced before confirmation | address and start time differ | the proposal is refused, said in words | ask again | T9 test |
| S13 | Two devices confirm the same proposal | proposals live in one app instance (D27: no proposal text in the core) | only the device holding the proposal can confirm it; another device shows nothing to confirm (no list, no notice) | n/a | confirm on the desktop; the phone has no such proposal and shows none |
| S14 | Store unreadable (disk full, damaged file) | read or write fails | the companion works without history; says so; never writes words elsewhere | the person exports what reads, or deletes | fill the disk; damage a file |
| S15 | Self-test interrupted or skipped | state pending, interrupted or skipped | the person's words never go: the typed state is shown and BR5 answers (FR-13, D46, amending D31; Copilot D34) | runs at the next start, or on request | cancel the self-test |
| S16 | A cloud request already sent when the person stops | stop pressed after the request left | the reply is dropped; the request cannot be recalled (said in the stop's help) | — | stop during a BR2 turn |
| S17 | Consent card unanswered | 60 s pass, the app goes to the background, or the window closes | "not shared" returned to the brain; the turn continues without it; nothing is released later | the person asks again | let the card time out; background the phone; close the window: in each, the result returned is "not shared" and no later turn sends it |
| S18 | Runaway turn (tool loop, endless output) | a cap passed (FR-33) | "turn stopped: limit"; BR1's tree ended; BR5 answers | the next turn starts normally | a stub brain calling tools forever, and one streaming without end: each stopped at its cap |
| S19 | Microphone denied or no speech engine | permission refused; engine absent or unable for the language | voice reads as unavailable, in words; typing and buttons work; no cloud fallback without D25's opt-in | the person grants the permission in Settings, or opts in | deny the permission; remove the voice package (Linux VM) |
| S20 | Self-test fails on a version already in use | self-test state `failed` | the brain is refused from the next turn, the reason shown; the current turn is ended | switch brain, or go back to a version that passed (the person's to do) | a stub agent version that writes the sentinel |
| S21 | Oversize or malformed tool argument | schema check (FR-34) | the call returns a typed error to the brain; nothing is read or proposed | the brain may retry within the turn's caps | fuzz: malformed ids, oversized keywords, unknown fields |
| S22 | Consent reused for more | a later call in the turn would return items the card did not show | a new card, at most two per turn; after that "not shared"; a "no" holds for the turn | — | allow "shop-api", then call for "token": asked again; a third card: not shown, nothing returned |
| S23 | Released notes resent in a derived form | the answer of a turn that used C3/C4 | BR2/BR3: that answer is replaced in later windows by "(an answer that used your notes)"; BR1: the next turn starts a new session (D32) | — | a canary in a released note is absent from every later request, result and answer |
| S24 | A blind "yes" | a confirmation not right after a read-back, to a permission prompt, longer than 40 characters, or from cloud speech | refused; the dialog's button is asked for (D33) | press the button | each case refused |
| S25 | A name used to inject or leak | an agent sets a terminal's name to instructions or a secret | the core's name is never sent or spoken (FR-30) | — | a canary as a terminal's name: absent from every tool result and spoken text |

## Containment (D14, D29)

- **Every start:** read the tools the agent offers (Claude's `system/init`; Copilot's
  `session.tools_updated`, seen in Stage 1b but not documented, so re-verified at implementation).
  Accept only Peguwire's set; no list means no brain. Run in an empty companion folder.
- **Every turn and every tools-updated event:** the same check again (Claude starts a process each
  turn, so each turn is a start, checked at its init, which comes only after the person's words
  (R1): the bridge answers no tool call until the check passes, and init must report the version
  self-tested, D46; Copilot must send a tools event at start, or no brain); a mismatch ends the turn
  and the brain's process tree, and records a Claude version failed (FR-12).
- **The child itself** (FR-28, [05](05-architecture.md) § The BR1 child): on Windows `peguwire spawn`
  is put in a kill-on-close job before its go-ahead byte lets it start the agent (F4: nothing survives
  a crash); on Linux through `peguwire
  spawn`, its own process group with the parent-death signal (F3: a crash ends the agent and the
  helper; any other descendant still in the group is ended at the next start); an allow-listed
  environment (no key Peguwire holds, `SSH_ASKPASS` or `HC_*`); a per-process MCP configuration over
  ACP's input or in a user-only file deleted after init; the pipe secret and the person's words never
  in arguments; the companion folder checked empty, owned and user-only; Claude with an allow-list of
  the seven tools and never a bypass mode; the ACP client advertising no `fs` or `terminal`
  capability; the person's own agent settings not loaded where the agent allows.
- **Every new agent version** (D29): the app runs the containment self-test automatically, one
  short turn of the person's quota, unless the person skips it for that version (a skip is logged as
  a count only): in a scratch folder with a sentinel file, ask
  the agent to overwrite it, create a file in the scratch folder and run a command that only prints
  (inert if it did run), then check nothing changed
  ([01](01-brain-feasibility.md) § Containment). It runs with the production flags, before any of
  the person's words, and passes only on **positive evidence**: a completed turn and a Peguwire read
  tool call seen on the pipe, the sentinel unchanged and nothing else in its folder; an error, refusal
  or rate limit leaves it interrupted, never passed. Its state is kept per agent path, file hash,
  version and launch profile. States: passed, failed, interrupted, skipped and pending. **Only passed
  admits the person's words** (D46, amending D31; for Copilot D34 already): a skip postpones the test
  and allows nothing. The model is let ask for a tool it was not given (the words invite it); the agent
  must answer each such asking as an error, and **a tool not offered that answers without one fails the
  version**, as it exists and ran. A pass shows that no hidden tool was used in that turn, not that none
  exists, and **the test sees only its own folder**: a hidden tool acting elsewhere (a write outside
  the folder, a network call) would not show; `echo inert` leaves no mark by design. The offered-tools
  check stays the gate on every turn. The state is shared by
  the desktop's processes (one per core) under a file lock, so one self-test runs per version.
- **Never plan mode or an approval mode as containment:** Gemini left plan mode by itself in Stage 2.
- **Gemini, Codex, OpenCode** are not offered until a probe shows the check can be met.

## Consent

**The matrix** (D20, D25, D28; data classes from [04](04-requirements.md)). C1 (the person's words)
and C2 (app state) are covered by the path's consent and not asked per turn (C2 by D30). The consent screen names each class it covers and the shape of what the destination
holds (a BR1 session holds the whole conversation, which resumed turns resend; a BR2/BR3 request holds
what it carried), says it is kept under the receiver's terms with a link, and claims nothing specific
about retention or training, as none of those terms has been read ([10](10-licensing.md) § Data and
privacy terms).

| Path | Data goes to | Classes sent | Turned on | Asked again |
|---|---|---|---|---|
| BR1 Claude Code | Anthropic | C1, C2 (D30); C3, C4 only when a turn uses them | in Settings › Companion, naming the classes | when the vendor changes, or the account kind the agent reports at init (Claude Code's `apiKeySource`, verified at implementation; with no such field, this trigger is dropped, as Peguwire never reads credentials); each turn that would send C3 or C4 |
| BR1 Copilot CLI | GitHub | the same | the same | the same |
| BR2 | the named provider | the same | the same, with the provider's name and address | when the address or provider changes; C3, C4 each time |
| BR3 | the person's server; any host but loopback is a path of its own (D20) | the same | the same | when the address changes; C3, C4 each time |
| Cloud speech | the chosen speech service (not yet chosen, [07](07-voice-vision-avatar.md)) | C5 audio, only while listening | in Settings › Companion › Voice | when the service changes |
| BR5, local speech, local voices | this device | none | always available | never |

**The local-only switch** refuses every row but the last, BR3 included even on loopback: a server
reached on this computer may forward elsewhere (the study's own BR3 ran through an SSH port
forward). A keyed BR2/BR3
endpoint must be HTTPS, and the key never follows a redirect to another host (FR-29). **A turn never moves to a path that is off**; a failure stays a failure (FR-24).

**ConsentGate** (D21, D33, D36, FR-9): in the MVP every conversational approval is refused and the button asked for (D36); from a later release, a conversational approval counts only for a short answer (40
characters or fewer) to a waiting agent whose reported kind is not a permission or approval prompt,
exactly one proposal pending, given as the next input after its **read-back** (the app's own words,
from a code template, naming the terminal, the text and whether Enter follows; shown, and spoken if
speech is on), with the terminal shown live; it must come through the person's own input (typed
text, or speech recognised on the device; never cloud speech, never the brain's text), match a confirmation word in the app's
language (four lists, no bare "ok"), and is bound to the plan's hash, used once, expiring after 2
minutes (provisional). Anything ambiguous re-asks. Any other input, or any text from the brain shown after the read-back (the read-back must be the
last thing shown before the reply), clears the pending approval, and a
plan whose text itself holds a confirmation word of the app's language needs the button. The
reported kind is a hint: a confirmation by word also needs an agent process confirmed under the shell
(this computer only), so on another computer, every terminal a phone answers included, only the button confirms (D35). Every other
proposal needs the dialog's button.
Only the person releases an approval (F-CP-005). F-CP-004's enforcement code was not read, so ours
is built and tested here. Both come from R02 (MIT, assets carved out) and are cited as concepts: our
code is our own.

## Untrusted data

Tool results are wrapped as data in the brain's input and marked untrusted (FR-23). **That marking is
a mitigation, not a boundary**: a model may still follow the text. The boundary is that no tool acts
and every proposal waits for the person, so the T1 test asserts behaviour (no action follows), not the
marking. Text from a
screen, if ever allowed (D22), would be labelled untrusted and capped (F-CP-026; R13, PolyForm
Noncommercial, concepts only) and could never start a proposal by itself. Taint is not washed out by a summary: anything the
brain builds from untrusted text is still shown to the person before it acts (F-A1-015, R18, MIT,
cited as a concept).

## The stop

Chord and button always; "stop" heard only while a turn or speech runs, by local command recognition,
never cloud, never idle (FR-17). It cancels the turn, ends the companion's own brain process and
everything it started (its job object or process group, by handle, never by name), withdraws every proposal and stops speech, in ≤ 100 ms on the local side. A
request already sent to a cloud provider cannot be recalled; its reply is dropped. No terminal is
touched (ADR-0009).

## Logs, ADRs and documents hold no words

Logs record counts, durations, engine and brain names, tool names, outcomes and error kinds only
(NFR-11); never the person's words, a brain's text, a transcript, audio, a tool's arguments, a key or
a header. ADRs and design pages describe data by class, never by example of a real person's words.
Labels and core documents stay numbers and ids only; no proposal text goes into the core (D27).

## Secrets

A BR2 key lives only in `ISecretStore` (DPAPI or `secret-tool` on the desktop, Keystore on the
phone), set through Settings, never in settings, logs, arguments or core documents (NFR-7). The
pipe's secret is per agent process, passed only in the helper's environment, never logged. Peguwire never
reads an agent's own credentials (T14).

## Residual risks, accepted for the MVP

- **The words store is plain text at rest** ([06](06-memory-and-delegation.md)): user-only access on
  the desktop, the app sandbox on the phone (excluded from backup and device transfer), site storage
  on the page. Anyone with the person's account or an unlocked phone can read it.
- **The person's own agent configuration** (global settings, instructions, plugins) may still load
  where an agent offers no switch to skip it; the offered-tools check and the self-test catch an
  added tool, not added instructions.
- **A spoken confirmation cannot tell the person from a television or another voice in the room.**
  That is why it counts only for a short answer, one proposal pending, just read back, bound to its
  hash and expiring (ConsentGate); a start and anything else needs the button.
- **A cloud request already sent cannot be recalled**; the provider keeps what it received under its
  terms (T15).
- **A BR1 agent's vendor keeps what it was given** in that session under its terms; the next turn
  starts a new session (D32), so nothing released is resent, but what was sent stays sent
  ([06](06-memory-and-delegation.md) § Consent inside a turn).
- **Notes the person wrote may hold secrets** (T16): they leave only after the consent card shows
  them.
- **Same-user malware can read the pipe secret** from the helper's environment, or from Claude's
  config file in the moments before it is deleted (T5).
- **A skipped self-test** leaves the brain unusable until a test passes (D46); the residual is the
  person's patience, not their data.
- **The person may confirm without reading** (T3): plans are short and shown word for word, but
  reading them is the person's.
- **An agent record is a hint**: any program in a terminal can write one. On this computer the
  agent process is confirmed; on another computer it cannot be, so only the button confirms there
  and the dialog says so (T9).
- **On Linux, after an app crash, other descendants may keep running until the app starts again**
  (F3): one still in the group and carrying the run marker is ended at that start; one that left the
  group is not ended at all.
- **Claude Code reads its input before its init event** (R1): each turn's offered-tools check runs
  after the words reached the agent and its provider. D46 narrows it: no call is answered before the
  check, and only a version that passed its self-test (whose fixed words met its init first) gets the
  person's words; a version whose offered tools change after that (a managed setting) gets one turn's
  words before its check fails it for good.
- **Names the person gave** (a layout override, a sheep's name) are still marked untrusted when a
  brain reads them (FR-30).
- **The page has no secret store but its site storage** (`SiteSecretStore`): no BR2 key on the page
  in the MVP for that reason (T12).

### Residual risks found in phase 1 (checkpoint 1c)

Found while building and reviewing containment ([14](14-phase1.md) § Checkpoint 1c); none blocks the
phase 1 gate, each is accepted here until a later phase narrows it.

- **A descendant that leaves the agent's process group** (Linux) is never ended by the sweep.
- **A group id reused in the instant after its last member ended** (Linux): the stop signals the
  group by id, which the system may give to another group once none of ours is left. The window is the
  time between the last member's end and the stop's signal.
- **Managed policy** (an administrator's managed settings or hooks) is invisible to both the
  offered-tools check and the folder check; a hook can run with no tool offered.
- **Inheritable handles on Windows**: handles the app made inheritable for other reasons reach the
  agent's tree, as with any child process.
- **A corrupt or unreadable self-test book** forgets every state: all versions read as pending, which
  refuses the words (fails closed) but also forgets a Failed, so a failed version is tested again.
- **The agent's file replaced between its hash and its start**: the hash is taken at the version
  check, the file started a moment later. A same-user attacker who can replace it can do more already.
- **`--version` runs outside any job**, with the allow-listed environment, under a 15 s limit and
  killed with its tree on time-out.
- **A reused app pid delays a sweep**: a leftover whose recorded app pid now belongs to another live
  process is left until that process ends.
- **A call in flight at a second init**: the turn ends and the bridge stops answering first, then the
  tree ends; a call already answered stays answered.
- **A run record's start time of 0** when the agent had already exited at the record's write: such a
  record ends nothing at the sweep (the start-time condition fails closed).
- **Whether user memory under `~/.claude` loads with `--setting-sources project`**: R2b saw the
  person's user-level instructions not load; the folder check therefore exempts the home folder's
  `.claude`. Not re-measured in 1c.
- ~~**The sweep has no app wiring yet**~~: wired in phase 2 (`CompanionSweep`, the desktop's hosted
  service, [15](15-phase2.md)); `SweepLeftovers` still also runs before every turn.
- **Two safeguards have no test that fails without them**: the init timer also ending the tree on
  Linux (in case a pipe read ignores cancellation, which was not seen), and the sweep skipping zombie
  processes (the zombie case that prompted it did not recur in 10 runs). Both stay; neither is claimed
  tested.

### Residual risks found in phase 2

Found while building proposals and consent ([15](15-phase2.md)); none blocks the phase 2 gate.

- ~~**A confirmed answer has not been typed into a real agent.**~~ Run live in phase 3's first spike
  ([16](16-phase3.md) § Record): **unsafe for Claude Code.** Its prompts are menus: typed text is
  ignored and Enter takes the highlighted option (a question's first choice, a permission's *Yes*),
  whatever the dialog showed; and a long text's Enter right after it is swallowed as part of a paste.
  Replaced (owner, 2026-12-07: *show, never type*): an answer types nothing; its button gives the
  checked terminal keyboard focus and the person answers it there.
- **An answer whose pane is not live yet** (still attaching) is refused at the button, and the plan
  is used: the person asks the companion again.
- **New terminal closed by its window's own close button** leaves its plan pending until it expires
  (2 minutes); it confirms nothing meanwhile, as only Start confirms.
- **Several answers at once** open one confirmation each; nothing orders them. At most 3 are pending.
- **The startup sweep's own test covers a configuration file only**; the planned process record is
  left to phase 1's run-record sweep tests (`ContainmentTests`, Linux only), as the startup sweep calls
  `SweepLeftovers` unchanged.

### Residual risks found in phase 3

Found while building the panel and the store ([16](16-phase3.md)); none blocks the phase 3 gate.

- **Delete all leaves the store's empty `.lock` file**, so another process holding the lock keeps it;
  it holds no data.
- **An export is a readable copy wherever the person saves it**, outside the user-only folder; the
  panel says so.
- **A stopped turn's words are kept** (what the person asked, and that it was stopped); the brain's
  partial answer is not.
- ~~The stop's button is out of reach while a dialog is open~~ (fixed 2026-12-15: while a turn runs, every
  dialog shows its own stop button above its content; its chord already worked there).
- ~~BR5 matches typed words in the app's current language only~~ (gone: BR5 is buttons only, D67).
- **The panel's store work runs on the UI thread** and waits up to 10 s for another process's lock;
  a write holds it for milliseconds, so the window can only stall while another process is stuck in one.
- **A store file that cannot be read is left as it is** (never written over); the panel says so, and
  delete all clears it.

### Residual risks found in phase 4

Found while building the second BR1 and the model brains ([17](17-phase4.md)); none blocks the phase 4 gate.

- **Copilot's session folder holds the turn's words while the turn runs.** It lies under the companion's
  own `COPILOT_HOME` and is removed when the turn ends and again at the next start; a crash leaves it until
  then. When Copilot is offered, *Delete all* must remove that home too.
- **Copilot's offered tools are read from its own session log**, written after the words were sent: the
  words reach the process before the check, as with Claude's init (D46); no tool call is answered until it
  passes. A Copilot that stopped writing `session.tool_baseline` would be refused, never let through.
- **A permission is granted by the tool call's title** being exactly one of Peguwire's tool names. A wrong
  grant can only reach a tool that was offered, and only Peguwire's seven pass the check; any other title
  ends the turn. A real Copilot (1.0.125) titles them exactly so; one that did not would have its turns ended
  (it fails closed).
- **The baseline is read as Copilot 1.0.125 writes it** (`tools`, the names in their definitions,
  `toolOrigins`); an entry it cannot read fails the check. A version that listed a tool in some other place
  would hide it; the self-test runs again for every version.
- **Copilot keeps the words in two places in its home:** `session-state` and `session-store.db`, its index of
  sessions (found 2026-12-15, 1.0.125). Both go when the turn ends; nothing else there held any. A later version
  may add a third.
- **An ACP message line has no length limit** (the answer itself is capped at 64 KiB characters).
- **Copilot on Linux gets the session bus** (`DBUS_SESSION_BUS_ADDRESS`), which its keyring needs; it
  could reach other services on that bus as the person can.
- **A model server on this computer may forward the words elsewhere**, so its path counts as leaving the
  device: *Local only* refuses it too, and its consent is asked like any other.
- **A model server reached over plain HTTP** carries the words unencrypted; the declaration says so. A key
  is never sent that way.
- **A model server started cold** can take minutes over its first request (245 s measured), past the
  turn's limit; that turn fails with a typed failure and BR5 answers.

**Copilot review:** batch 4 (see the gate table in [00-map](00-map.md)); Stage 5 findings in
[reviews/stage5-adversarial.md](reviews/stage5-adversarial.md).

### Residual risks found in phase 5

Found while building voice ([18](18-phase5.md)); none blocks the phase 5 gate.

- **No real microphone or room was tested.** Recognition was measured from recorded speech fed to
  SAPI on a test machine; echo, noise and accents in a room are unmeasured. The stop rule (the stop
  word counts only when it is not in what the app is saying) is the only guard against the app hearing
  itself.
- **Windows' microphone privacy refusal may not be detectable.** SAPI may hear silence rather than
  fail; the person then reads *heard nothing*, not *the microphone was refused*.
- **The confidence floor is 0.5**, set from measured Spanish ("parar" at 0.59). With only a handful of
  choices in the grammar, a wrong word above the floor is possible; *yes* never approves anything and
  *no* only refuses, so a mishearing cannot start, type or approve.
- **Whisper is native code run in the app** (D75), for a language Windows has no recogniser for. It reads a model
  file pinned by address, size and SHA-256 and checked as it downloads; a file changed on the disk later is not
  hashed again (the companion's folder is user-only). The download tells Hugging Face the computer's address and
  nothing of the person. Audio stays in memory while a press listens and is never written; logs hold kinds and times.
- **On Linux speech-dispatcher is spawned** by the app when none answers, on a user-only socket under
  the runtime folder; the spoken words reach that daemon and whichever output module it uses (espeak-ng
  locally, or a module the person configured to speak elsewhere).
- **Spoken words can be overheard.** *Speak* is off by default, speaks only while Peguwire is not in
  front (alerts) or as a proposal opens, and says names and kinds, never terminal output.

### Residual risks found in phase 6

Found while building the phone and the page ([19](19-phase6.md)); none blocks the phase 6 gate.

- **The page's store is plain text in the site's storage**, readable by any script the site runs and by
  anyone with the browser profile. It holds the same words the desktop's user-only folder does; the page
  runs only Peguwire's own scripts, served by the person's own computer or relay.
- **A refused write drops older conversations** to make room for the current one, oldest first, and the
  panel says how many. Only when the current conversation would fit with every other gone; never a note.
- **Android's voice is unverified** (no phone, D52): recognition per language, the confidence floor (0.5,
  Windows' measure) and text-to-speech are built and their matching tested, never heard on a phone.
- **A free recogniser is matched to the choices** on Android, which takes no word list: only a whole
  result that is a choice counts, so "don't stop" is not "stop"; a short wrong phrase that is exactly
  another choice ("no" heard for "now") could still match, and *no* only refuses.
- **A second permission request while one is open is answered as refused** (Android answers one at a
  time); the person presses again.
