# Cross-check R18: Lumi

- Repo: taka2360/Lumi
- SHA: 3e8e795214305e93fa7c849adc556522aad0f370
- Date: 2026-09-04
- Licence: MIT
- Method: README read against raw files at the pinned SHA (read-only fetches). No code copied.

README itself says: Phase 1 released (no history kept on disk), Phase 2 memory in progress and unreleased, Phase 3 autonomous speech "next", Phases 4a-4c (fs/browser/computer), 5 (vision), 6 (autonomous life) planned. "100% local inference", network-optional.

| Claim | Verdict | Code path | Note |
|---|---|---|---|
| Permission kernel gates every side effect ("safe autonomy") | PARTLY | core/lumi/permission/kernel.py, permission/policy.py, tools/registry.py, tools/builtin/character.py | Real machinery: a pure decision over risk level, actor, trust and grant; every decision audited; one invoke path that fails closed. Self-initiated L3/L4 are denied, tainted data at L3+ asks, L4 always asks, L2 without grant asks. But the only registered tool is a harmless L0 expression setter, so the gate is exercised by nothing risky yet. |
| Cannot click its own consent dialog (invariant 8) | PARTLY | shell/src-tauri/src/os_command.rs | The shell allowlists only two window position commands on Lumi's own windows; input and capture commands are rejected as not implemented, with comments saying the invariant-8 gaps are unresolved. Holds because the capability does not exist. |
| Proactive: has something of its own to say | REFUTED (roadmap only) | core/lumi/ (no autonomy or drives module) | Phase 3 still "next". Autonomy doc is design only (not opened). |
| Screen vision | REFUTED (not built) | core/lumi/providers; os_command.rs | No vision provider; shell rejects capture requests. |
| Voice with barge-in | CONFIRMED | core/lumi/audio/playback.py, audio/vad.py, audio/capture.py, providers/stt/faster_whisper.py, providers/tts/aivisspeech.py | Output callback checks a shared mute flag and writes silence at next callback; buffer cleared on interruption; reference kept for echo cancellation. Latency figures not verified. |
| Memory that remembers, forgets, holds contradictions | CONFIRMED in code, unreleased | core/lumi/memory/contradiction.py, decay.py, retrieval.py, reflection.py, store.py | Contradictions resolved in plain code by assertion strength; old rows never edited; weaker new claims kept at halved confidence. README admits it is not released. |
| Encrypted at rest, no plaintext fallback | CONFIRMED | core/lumi/storage/sqlite.py | Opening an on-disk database without a key raises an error; separate event, audit and memory databases. Released Phase 1 DBs are unencrypted (README-consistent). |
| Build fails on GPL/AGPL dependency | PARTLY | scripts/generate-oss-notice.mjs; .github/workflows/ci.yml | Script refuses GPL, AGPL, SSPL, proprietary and unknown licences across Rust, Python and JS. But a manual exemption list exists (includes a GPL-with-exception bootloader) and CI does not run the script, so it only bites when someone regenerates the notice. |
| Design-before-code workflow | PARTLY | docs/ (design, ADRs, roadmap); CI config | Extensive design docs exist; enforcement not verifiable from code. |

Verdict counts: CONFIRMED 3, PARTLY 4, REFUTED 2, UNVERIFIED 0 (design-first counted under PARTLY).

## Security-relevant extras

- Shell-to-core link is a token-authenticated WebSocket (server code not read).
- Setup downloads components (speech engine, STT and embedding models) only after explicit consent; acquire code states no outside contact before that. Pinning by hash per README, not verified.
- LLM is local Ollama; endpoint restriction to loopback not verified.
- CI token read-only, credentials not persisted.
- No telemetry seen in opened files.
- Repo carries AI-assistant rule files.

## Could not read

permission/grants, scope, verifiers, audit; storage/secret.py; providers/llm/ollama.py and endpoint; artifacts/install.py (hash check); transport/server.py (token auth); CONTRIBUTING, SECURITY, docs/licensing, docs/architecture/autonomy; second half of tools/registry.py invoke; tail of setup/acquire.py.
