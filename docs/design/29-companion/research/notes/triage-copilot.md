# Triage notes (stage 2, read-only; SHA-pinned)

Method: README plus a few code files per project through the read-only GitHub API and raw file reads. Nothing cloned, installed or run. Several shell calls with pipes or redirects were refused by the sandbox, so trees were listed with plain API output and code search was used where the repository was indexed.

## R04 Yume-Companion (GPL-3.0, concepts only)
- Read: README (first ~9000 chars), tree, `app/gui/android_pairing.py`, `app/utils/organizer.py`.
- Distinct: QR pairing with refreshing code and per-device phone permissions; read-only local organizer with OS-protected secrets.
- Not backed/unread: phone control, desktop screen vision, 28-emotion classifier, Live2D/VRM (README only); the Android Kotlin app was only seen in the tree.

## R08 Warashi (MIT + Live2D carve-out)
- Read: README, tree, `memory_core.py`, `quiet_mode.py`, `topics_route.py` (first part of each).
- Distinct: person-editable core memory with cap and forget; goodnight quiet flag; proactive topic pool with optional news.
- Unread: barge-in voice code (inherited upstream plumbing; README only), deep-recall full-text module, news helper script.

## R10 Project Ciel (GPL-3.0, concepts only)
- Read: README (first 6000 chars), tree, `crates/core/src/redact.rs`, `crates/memory/src/lib.rs`.
- Distinct: private/public memory per channel; secret masking before logs. Page reading refuses private addresses and treats page text as untrusted (README claim, code not opened).
- README-only: visibility rule, Twitch/Discord, fallback between providers.

## R12 local-waifu (no licence, README only)
- Read: README (first 6000 chars). Source not in repo (closed installer, paid). All claims unverified: encrypted machine-bound character file, seven-stage bond, six-dimension mood, graph memory, local image generation.

## R14 NeuralCompanion (MIT)
- Read: README, `docs/manual/avatars.md`. No code opened (repo is large).
- Distinct: avatar as an opt-in route with real GPU cost; separate switches for screen, webcam and clipboard awareness; a phone remote add-on with an unverified legacy APK.
- Unread: room/Discord voice, MCP persona tools, memory docs.

## R15 ai-desk-mate (MIT)
- Read: README, `backend/app/providers/base.py`. Distinct only for its provider abstraction; otherwise a plain Live2D overlay. Live2D assets are not bundled (stated).

## R16 MoHan Desktop Assistant (MIT, assets excluded)
- Read: README (first 6500 chars), tree (large), `domain/flagship_action_policy.py`, `infrastructure/db_memory.py`.
- Distinct: fail-closed permission/risk policy with confirmation counts; capped, prunable, editable memory. Audit trail, emergency stop, signed updates, lunch/dinner reminders: README only. Code mixes the `lazy` import keyword (a newer Python syntax) so it targets a very new runtime.

## R17 lyra-companion (no licence)
- Read: README (first 6000 chars). Code not opened (the code search did not index it). State-driven sprite overlay is documented only.

## D01 awesome-agentic-ai-waifus (link list)
- Read: header, YuriOS, full-stack, frameworks, memory, STT/turn-taking and embodiment sections. No rows.
- Possibly MISSING from the study (check against the stage-1 list): AIRI (moeru-ai/airi), Open-LLM-VTuber (upstream of Warashi), N.E.K.O, LingChat, YuriOS (always-on mind loop, MCP tools with allowlist and JSONL audit, Telegram), LiveKit Agents, RealtimeSTT/RealtimeTTS, Moshi and Unmute, aituber-kit, ChatdollKit/AIAvatarKit, kimjammer/Neuro, my-neuro, Letta, Mem0, Graphiti/Zep, OpenClaw, Hermes Agent, ElizaOS, Warudo/VNyan/VSeeFace (VMC protocol).

## D03 Soul-of-Waifu (GPL-3.0, concepts only)
- Read: README (first 5500 chars). Distinct: approval banner with 25 s fail-safe for risky agent actions. All README only; code not opened.

## D04 z-waif (custom Modified-MIT, concepts only)
- Read: README, plus code excerpts via search: `utils/based_rag.py`, `utils/retrospect.py`. Distinct: homemade word-score RAG and rolling summaries. Alarm, Minecraft, VTube Studio, vision: README only.

## D05 amica (MIT)
- Read: README, `src/features` folder listing only (code search not available). Browser VRM character, VAD in page, Moshi folder present. No file content verified.

## D08 pipecat (BSD-2-Clause)
- Read: README, plus indexed excerpts of `src/pipecat/frames/frames.py`, `turns/user_start/*`, `observers/turn_tracking_observer.py` (indexed commit differs from the pinned one; the pinned README matched). Distinct: interruption frames, turn strategies, client SDKs including mobile.
