# Cross-check R07: N.E.K.O

- Repo: Project-N-E-K-O/N.E.K.O
- SHA: 119d216affcb4ecead2f341ee86681e5d92b040e
- Date: 2026-12-04
- Licence: Apache-2.0
- Method: README read (first ~20 KB; the tail was truncated) against raw files at the pinned SHA, read-only. Large files were only read in their first few KB. No code copied.

| Claim | Verdict | Code path | Note |
|---|---|---|---|
| Own agent runtime "NekoPower" runs tasks, using plugins, MCP, computer use, browser use | CONFIRMED (structure) | nekopower/__init__.py, nekopower/host/capabilities.py, nekopower/builtin/desktop.py, nekopower/builtin/browser/ | Package docstring describes runtime, host (task brain, ledger, gateway, permissions) and built-in tools. Capability register merges plugin entries, user-connected MCP tools and built-in keyboard/mouse and browser groups; the host does not implement them, an embedder supplies them. Runtime internals not read. |
| Computer use / automation | CONFIRMED | nekopower/builtin/desktop.py | One desktop action per call (click, move, drag, scroll, type, key, wait, screenshot, UI tree) driven by pyautogui, screenshot returned after each action; coordinates 0-999 normalised; length, hold and wait bounds; one thread at a time; screenshots obtained from the Electron shell over a loopback HTTP call or native grab. The model's own loop decides each step. |
| Agent actions are permission-controlled (implicit "she asks / you can take over") | CONFIRMED (design), enforcement call sites not traced | nekopower/host/permissions.py | Five modes per category (auto, first_ask, always_ask, allow, deny); a single gate used by the runtime callback and the gateway. Auto policy: keyboard_mouse, browser, run_command, outside file read/write, MCP servers, managed delivery all ask first; workdir files and plugin entries are allowed. An unreadable settings file makes everything deny. Task preferences text cannot open a permission. Grants "once" for keyboard/mouse last for the agent's current run, not per click. I did not trace that every call really passes the gate. |
| Biomimetic memory, five layers, three domains, hybrid recall | PARTLY | memory/__init__.py and tree listing (reflection, facts, persona, recent, timeindex, embeddings, analytics, anti-repeat, cold store, outbox-style workers) | Module set matches the described layers and evidence/reflection machinery. Package notes say memory LLM calls use configured model tiers (summary, correction), meaning memory consolidation sends conversation-derived text to whichever provider is configured. BM25+vector fusion, evidence scoring and crash-safe log not opened. |
| Proactive behaviour (from screen, feeds, music; anti-repeat) | PARTLY | main_logic/activity/ (tracker, state_machine, system_presence, system_signals, llm_enrichment, snapshot), memory/anti_repeat.py | Directory structure shows an activity tracker with a state machine, system presence/signals and an LLM-enrichment step, plus an anti-repetition module. Triggers, feeds (Bilibili, Twitch etc.) and default-on behaviour not read. |
| Plugin market with 100+ plugins, 10K+ downloads | UNVERIFIED | plugin/, nekopower/builtin/dsh/install.py (not read) | Market figures are a hosted-service claim, not checkable from code. Code only shows a plugin system and installer exist. |
| Telemetry "no conversation content, opt-out via DO_NOT_TRACK" | PARTLY (opt-out confirmed; content claim unchecked) | utils/token_tracker/reporting.py, utils/token_tracker/telemetry.py | Opt-out env vars are read at import and disable remote reporting. Reports go to a hard-coded plain-HTTP server by IP address, every 60 s, signed with an HMAC secret that is embedded in the source (so the signature authenticates nothing against a reader of the repo). Device ID is a hash of the OS machine id; a legacy ID from MAC and install path is sent alongside; Steam64 ID sent in release builds. Payload contents beyond README table not read. |
| Realtime voice, local ASR/TTS, vision model | UNVERIFIED | main_logic/asr_client/ (tree only) | An ASR client package with endpointing, speaker and transport parts exists; vision and TTS paths not opened. |

Verdict counts: CONFIRMED 3 (runtime structure, computer use, permission design), PARTLY 3 (memory, proactive, telemetry), REFUTED 0, UNVERIFIED 2 (plugin market numbers, voice/vision).

## Security-relevant extras

- Telemetry is on by default and goes over unencrypted HTTP to a raw IP; shared secret is public in the repo.
- Desktop control is real (keyboard, mouse, screenshots); the safeguard is the permission store's "ask first" default, but "always" grants persist to a settings file and "once" covers a whole run for keyboard/mouse.
- Screenshots are fetched via a loopback call to the app's own server with proxies disabled.
- Memory processing and vision use configured cloud model tiers; a free hosted route needing no key means content goes to the project's service by default (README says so, code path not read).
- Browser tools include a debugging-protocol driver and a headless group, each its own permission category.
- Plugins/MCP tools are exposed to task agents; plugin entries are allowed without asking under the auto policy.

## Could not read

README tail (past ~20 KB, including remaining telemetry text); nekopower runtime and gateway code; browser tool internals; the rest of permissions.py; memory facts/reflection/recall code; main_logic proactive triggers; vision and TTS code; plugin SDK and market client; config for cloud endpoints; NOTICE.
