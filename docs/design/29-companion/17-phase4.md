# 17 — Companion phase 4: plan

**Status:** approved by the owner 2026-12-07 with these choices under *Decisions for the owner*: (1)
Claude reads and quotes Copilot's terms and the owner rules before any Copilot turn; (2) **the
containment probe only (3 requests)**, so Copilot is built but stays unoffered, unmeasured; (3) **BR3's
server is installed on the Windows test VM** for its measurement; (4) BR2 built, unoffered until a key
exists. No D-number given. Scope: [12](12-roadmap.md) row 4, ADR-0027;
FR-10, FR-11 and FR-24 (their phase 4 part), FR-12 and FR-13 for Copilot (D34), FR-14, FR-29; NFR-2
per brain, NFR-7, NFR-10. The way of working of phases 1 to 3 holds ([14](14-phase1.md),
[15](15-phase2.md), [16](16-phase3.md)): the riskiest part first, every test red once on a planted
bug, real agent turns counted, nothing committed, the companion behind `--companion`
(`no-release-note`).

## What phase 3 left, and what this phase meets

- The brain contract (`IBrain`), the turn runner, the panel and the store are built; the only brains
  are BR5, Claude Code (after its self-test) and the debug builds' scripted brain.
- **Copilot CLI** is technically viable over ACP with `--available-tools` (01, probed with 1.0.121,
  the version installed here), but its terms for this use were never read ([10](10-licensing.md),
  question 2): the roadmap lets it ship only after they are. Two questions stay open from the design:
  whether the person's own MCP servers and hooks (Peguwire's *Set up reporting* hooks included) still
  load in Copilot's child, and whether Copilot writes `session/new`'s `env` (the pipe secret) into its
  own session state (05 § Containment).
- **BR3** needs a model server the person runs. None runs here: the earlier Ollama on the home server
  was removed at the owner's request, so no local measurement is possible without one.
- **BR2** needs a key the owner holds (D15); there is none.

## Riskiest part first

1. **Copilot's containment as the product will run it.** A scratch harness starts Copilot over ACP
   exactly as the brain will (an empty companion folder, `--no-custom-instructions
   --disable-builtin-mcps --available-tools` naming only the seven tools, no `fs` or `terminal`
   capability, our server in `session/new`), with **a canary MCP server and a canary hook planted in
   the person's own Copilot configuration** (backed up and restored), and checks: the canaries never
   start or fire; `session.tools_updated` lists exactly our seven tools; the secret is in no file
   Copilot writes (its session state searched for the canary secret); a built-in read or execute
   fails. **At most 3 real Copilot requests.** If a canary loads, Copilot is not built in this phase
   and the finding is recorded (12 § Risks); nothing else here depends on it.
2. **The BR2/BR3 transport rules** (05 § BR2 and BR3 transport) are the part most likely to be wrong
   quietly: no redirect followed, HTTPS whenever a key is sent, "this device" judged on the address
   actually connected, a LAN host as a consented path. Proven first against an in-process test
   server, before any tool loop is written.

## Checkpoints

### 4a — Copilot CLI as a second BR1 (after the owner's ruling on its terms)

- **Terms first:** Claude reads GitHub's Terms of Service and the GitHub Copilot product-specific
  terms for driving the CLI from another program through the person's own subscription, quotes what
  bears on it in [10](10-licensing.md), and the owner rules (a D-number). No Copilot turn runs
  before that ruling.
- **`CopilotAcpBrain`** in `.Brain.Agent`: one ACP process per conversation (D17), started through
  `peguwire spawn` into the same containment as Claude (job object or process group, the
  allow-listed environment, the user-only companion folder); the client advertises no `fs` and no
  `terminal`, answers `session/request_permission` with *allow* only for the seven `peguwire_*`
  tools, and ends the brain on any other request; `OfferedToolsCheck` on every
  `session.tools_updated`, and a start with no such event refused (fails closed, 12 § Risks);
  `session/cancel` for the stop, then the tree ended.
- **The self-test for Copilot** (D34): only *passed* admits words; skipped, pending or interrupted
  refuse it. Offered in the panel only after a test the person started passed, as Claude.
- **Usage** (FR-11): what Copilot reports, else "not reported" (01: premium requests appear only in
  `-p`'s result, not over ACP).
- Tests on a stand-in ACP agent (as phase 1's stub): a permission for another tool ends the brain;
  a start with no tools event, or with an extra tool, is refused; the stop ends the tree; the
  secret is never in a process's arguments or environment.

### 4b — `Fili.Peguwire.Companion.Brain.OpenAi`: BR3 and BR2

- **The transport** (FR-29): an endpoint, a model name and, for BR2, a key. No redirect followed; a
  key only over HTTPS; plain HTTP only without a key, with a visible warning; the address connected
  decides "this device" (loopback) versus a path under D20 (anything else, the LAN included), and a
  loopback server is still named "a server reached on this computer, which may forward elsewhere".
- **The tool loop** over the OpenAI-compatible chat API: the seven tools as function definitions,
  each call through `ICompanionTools` with the turn's consent (notes and history still ask), results
  marked untrusted (FR-23), the turn's caps (FR-33), the stop as a cancelled request.
- **The key** (NFR-7) only in the desktop's secret store (Windows Credential Manager, the Linux
  secret service), never in settings, logs or the store; entered in Settings › Companion, shown
  masked, removable.
- **Settings › Companion**: BR3 (address, model) and BR2 (provider address, model, key), each with
  FR-10's declaration and its own path consent; both off until set and consented (FR-14), and the
  local-only switch refuses every non-loopback one.
- Tests against an in-process OpenAI-compatible server: a redirect not followed; HTTP with a key
  refused; a LAN address asks consent; a name resolving to loopback then elsewhere judged by address;
  the key absent from every log line and file; tool calls answered and refused; the stop cancels the
  request; a malformed or hostile reply is a typed failure, never shown as the brain's words.

### 4c — Measured before offered (NFR-2)

- A timing harness runs at least 20 turns per brain (median first text ≤ 5 s, whole turn ≤ 8 s;
  p90 ≤ 10 s / 15 s) and writes the figures to this record. A brain is listed in the panel only
  after its figures pass; until then the panel says it is unmeasured.
- Copilot: 20 measured turns (decision 2). BR3 and BR2: measured only when a server or a key exists
  (decisions 3 and 4); until then built, tested on the test server, and **not offered**.
- Live acceptance by UI Automation on the demo core, as phase 3: F2 through each brain that passed,
  F9 (chord) during a Copilot turn, the declaration shown per brain.

## Gate (12 row 4) and the tests that prove it

| Gate | Tests |
|---|---|
| Each brain meets its time targets before it is offered | the timing harness per brain; the panel lists only measured brains (a unit test: an unmeasured brain is not offered) |
| Copilot contained (D34, FR-12, FR-13) | 4a's probe and the stand-in agent's tests; the self-test gating words |
| FR-29, NFR-7 | 4b's transport and key tests |
| Also | FR-24's typed failures per brain; FR-11 usage or "not reported"; four languages; every new control named |

Each test fails once on a planted bug before it counts; no planted bug stays.

## Not in this phase

Speech (phase 5); the phone and the page (phase 6); Gemini, Codex and OpenCode (P3); BR4.

## Decisions for the owner

1. **Copilot's terms:** Claude reads and quotes GitHub's terms into 10, and you rule before any
   Copilot code runs live (recommended); or leave Copilot out of the MVP and build only 4b.
2. **Real Copilot requests for this phase:** 3 for the containment probe, 20 for NFR-2's
   measurement and 2 for the live acceptance, **25 premium requests** in all, each counted
   (recommended); or the probe only (3) now, measurement later, so Copilot stays unoffered.
3. **BR3's server:** build and test BR3 against the in-process test server and leave it
   **unoffered until you run a server** (recommended: nothing installed); or you name a server to
   install for the measurement (for example llama.cpp's `llama-server` with a small model on this PC),
   which downloads a model.
4. **BR2:** build it with the key in the secret store, tested on the test server, **unoffered until
   you have a key** (D15, recommended); or leave BR2 for later.

## Record

### Copilot's terms (2026-12-07)

Read and quoted in [10](10-licensing.md) § Copilot CLI's terms; the owner ruled to proceed (D51).

### Riskiest part 1: Copilot's containment (2026-12-07, Linux test VM, Copilot CLI 1.0.117)

A probe started `copilot --acp` as the brain will (an empty folder, `--no-custom-instructions
--disable-builtin-mcps --available-tools` naming only the probe's own two tools, the allow-listed
environment, no `fs` or `terminal` capability, our MCP server in `session/new` with a canary secret in
its `env`), with a canary MCP server in the person's `~/.copilot/mcp-config.json` and a canary hook on
every event in `~/.copilot/hooks/` (both removed afterwards, the folder checked back as it was). The
detectors were shown red first on planted evidence, and a free control run (no restricting flag, no
prompt) started the canary server, so their silence means something. Requests used: **2 of 3**.

| Run | Result |
|---|---|
| The flags alone (request 1) | **not contained**: the person's own MCP server started in the companion's child, and **every hook fired** (session start, prompt submitted, before and after each tool, agent stop), so a person's hook would receive the words and Peguwire's own reporting hooks would report the companion's turn. Only our tools were called, each through our permission answer; no file was created; the secret was in no file. Turn 70 s. |
| The flags and **`COPILOT_HOME` set to a companion-only folder** (request 2) | **contained**: no canary fired (no MCP server, no hook); still signed in (the folder holds only `config.json`'s `loggedInUsers` and `lastLoggedInUser`, copied from the person's; the token stays in the keyring); the secret in no file; the tool list exactly the probe's two tools. Turn 10 s. |

Findings that change the design:

- **Copilot runs with `COPILOT_HOME` set to a folder of the companion's own** (in the companion's
  user-only local folder), never the person's `~/.copilot`: their MCP servers, hooks, plugins,
  settings and trusted folders stay out. Only the sign-in's two fields are copied in, at each start.
- **The offered tools come from `session.tool_baseline`**, not `session.tools_updated` (1.0.117 logs
  no such event), in the session's `events.jsonl` under that folder, written once the prompt is sent.
  So, as Claude's init (D46), the words reach the process before the check: **no tool call is allowed
  until the baseline is read and equals Peguwire's set**, and a session with no baseline is refused.
- **That folder keeps the conversation** (Copilot's own session state, D17), so it is part of the
  companion's store for F8: export says so, and delete all removes it.

### Riskiest part 2: the transport rules (2026-12-07)

`ModelTransport` resolves every connection itself and judges the address it connects to, never the
name: an endpoint that names this computer and resolves elsewhere is refused before a byte is sent
(`PathOff`). No redirect is followed (a 307 would resend the words), no system proxy is used, a reply
is capped at 4 MiB, and a key goes only over HTTPS. Each rule has a test against an in-process
OpenAI-compatible server (`ModelBrainTests`), and each test was red on a planted bug first.

### BR3 measured (2026-12-07, decision 3)

llama.cpp's `llama-server` with a small model (about 1.1 GB, on the processor) on the Windows test
machine (set outside the repo), reached from this computer through a forwarded port, driven by the
real `ModelBrain` with fixture tools (a harness outside the repo; one warm-up turn not counted).

| Turns | Median (first text = whole turn: not streamed) | p90 | NFR-2 |
|---|---|---|---|
| 20 | 1.48 s | 2.12 s | **passes** (≤ 5 s / 8 s; ≤ 10 s / 15 s) |

Warm reruns took 1.36–2.14 s a turn. **Caveat:** the first request after the server starts took
245 s while it loaded the model, past the turn's 3-minute limit, so a server started cold fails its
first turn with a typed failure. That is the person's server, not Peguwire; when BR3 leaves the flag,
the guide must say to warm the server with one request first.

BR3 is therefore offered (`BrainOffer.Measured`: Claude and the model server only). Copilot (not
measured, decision 2) and BR2 (no key to measure with, decision 4) are built and stay unoffered: a
unit test shows the panel lists neither, whatever the head makes or a settings file names.

### Live acceptance (2026-12-07, demo core, UI Automation, the app in Portuguese)

The server set in the panel (address and model) was chosen at once; its declaration read, line by line:
where the words go (the address, "a server on this computer, which may forward your words elsewhere"),
the plain-HTTP warning, no cost, the seven tools. The path's checkbox named the same destination and was
off until ticked. F2 through BR3: two typed questions, each answered under the server's name (5.4 s and
3.0 s through the UI, tools included). Removing the server put BR5 back as the brain. No Copilot request
was spent.

### Independent review (2026-12-07)

A fresh reviewer read the change (code only, no conclusions given). Fixed, each with a test that was red
on a planted bug first (9 plants):

- **A breach could be lost:** a file request or another tool's permission sent before the offered tools
  were read, then the turn ended at once, came back completed. The baseline wait now watches for a
  breach, and a breach is checked before the prompt's answer is taken.
- **A version not reported passed** the version check; now refused, as for Claude.
- **A permission was granted when its title merely contained a tool's name**; now only a title that is
  exactly a tool's name (in any of the forms an agent gives it).
- **`localhost` tried only its first address** (often `::1`, where an IPv4-only server does not listen);
  every address is now tried, and a name of this computer is refused if any address is elsewhere.
- **Replies and messages of a wrong shape could throw** past the typed failures (model brain and ACP
  client); members are now read only from objects, and an unknown character set is a typed failure.
- **A saved server missing a field crashed the panel** at start; such a server is now not made.
- **An answer had no size limit** over ACP; past 64 KiB characters the turn ends.

Left as recorded risks (09 § phase 4): how `session.tool_baseline` lists tools is read as 1.0.117 wrote
it, and whether Copilot keeps the words anywhere else in its home, both to be checked in the end-to-end
run; the exact-title rule may refuse a real Copilot whose titles differ, which that run will show (it
fails closed); an ACP line itself has no length limit.

### Deviations from the plan above

- **The server is set in the panel's settings** (address, model, *Use this server*), beside the other
  companion settings, not in Settings › Companion, which does not exist: the companion is behind its
  flag and keeps its settings in its panel. A blank address removes it. A changed address is a new
  destination, so its path's consent is asked again (D28).
- **Local only refuses BR3 even on loopback.** Every model path counts as leaving the device, as a
  server here may forward the words elsewhere (05), so "nothing leaves this device" cannot be promised
  for it. Recorded as a residual risk in 09.
- **BR2 has no settings or key entry yet.** With no key there is nothing to measure, and an unmeasured
  brain is not offered; the key's secret-store entry comes with its measurement.
- **A bug found on the way:** the panel saved its own start-up choice (BR5, before Claude or the server
  was offered) over the person's saved brain, so the choice of Claude was lost at every start. A
  choice is now saved only when the person makes it; tested on a restart.

### 4a: Copilot CLI's brain (2026-12-07)

`CopilotRun` and `CopilotBrain` (in `.Brain.Agent`) run Copilot as the probe proved: `peguwire spawn`, the
flags, a companion-only `COPILOT_HOME` holding only which login to use (copied from the person's
`config.json` at each start), Peguwire's MCP server and its key given in `session/new`. The client offers no
file system and no terminal; a request for either, or for anything it does not know, ends the turn as a
failed check, and a permission for a tool that is not Peguwire's ends it as another tool asked (the
self-test rejects it and goes on). The bridge holds every tool call until `session.tool_baseline` is read
and is exactly the seven; no baseline in time is refused. The person's words go only to a version whose
self-test passed, as for Claude. Each turn's session folder is removed when the turn ends. Usage: Copilot
reports none over ACP, so the panel says "not reported".

Tested on a stand-in for `copilot --acp` (11 tests, each red on a planted bug: 13 plants; 16 after the
review below). **Not wired into
the desktop and not offered**: it is unmeasured (decision 2), so the head registers nothing for it yet; the
last of the three requests is kept for the end-to-end run that comes with its measurement.
