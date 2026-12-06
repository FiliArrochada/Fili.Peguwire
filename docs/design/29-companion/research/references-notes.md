# References: licence triage notes (Stage 1)

Date of the run: 2026-12-05. Data file: `references.csv` (26 rows: 18 references R01 to R18, 8 discovery rows D01 to D08).

## Method

- Only read-only GitHub API calls (GET) and one web fetch. Nothing was cloned or downloaded.
- Per repository: the repository record (licence field, archived flag, last push, default branch), the head commit of the default branch (pinned SHA and its date), the contributor list, the root folder listing, and the licence file where the API said `NOASSERTION` or nothing.
- **A licence is taken only from the API's licence field or from the repository's own licence file.** Where neither exists it is `unknown`. Nothing was inferred from a README badge alone, except where a README is the only place a repository states its asset terms (then the column says so).
- Pinned SHA = head of the default branch on 2026-12-05. These repositories move daily; the SHA is what was looked at, not a release.
- `contributors` is the count the contributors API listed (capped at 100); the bus-factor note is the top contributor's share of the commits listed. Stars are recorded only because they were fetched; they were not used to pick the deep tier.
- GitHub rate limit: 5000 an hour, about 155 used. No limit problems.

## Choosing the deep tier (10)

Chosen by what the repository can teach about the study's domains (agentic action under permission, proactive behaviour, memory, voice, avatar, screen awareness, a body for someone else's agent), not by popularity:

| id | why deep |
| --- | --- |
| R03 airi | largest codebase, plugin and service boundaries, agent instruction files |
| R07 N.E.K.O | proactive agent, memory, plugin market, own agent runtime |
| R02 OpenAmika | memory and tool code behind a brain that is a choice of providers |
| R06 Open-LLM-VTuber | the reference voice loop with interruption |
| R05 AILIS | computer use and an evaluated agent harness |
| R18 Lumi | permission-gated autonomy and a written licensing analysis |
| R11 Mana | local-first with screen awareness; the one C# peer |
| R09 desktop-kanojo | screen-aware proactive mode; unmaintained, so concepts at a fixed date |
| R13 YUI | a body and voice for any OpenAI-compatible agent: closest in shape to a companion over a person's agent |
| R01 CapriCore | permission-based desktop tools and an initiative design |

R13 and R01 can be read deeply only for concepts (see below).

## What "concepts only" means here

Peguwire is all-rights-reserved. `concepts_only = yes` for copyleft (GPL, AGPL, LGPL for copied code), for no or unknown licence, and for licences that are not open source. A repository so marked may be read and its ideas described in our own words; none of its code, prompts, text or assets may be copied or paraphrased closely.

Eight rows are `yes`: R01 (GPL-3.0), R04 (GPL-3.0), R10 (GPL-3.0), R12 (no licence), R13 (PolyForm Noncommercial), R17 (no licence), D03 (GPL-3.0), D04 (custom "Modified MIT").
Two rows are `unknown`: R12 local-waifu and R17 lyra-companion have no licence file and no API licence.

Permissive rows (`no`) still carry duties: keep the copyright notice and licence text if any code is ever copied (MIT, BSD) and the notice and a statement of changes (Apache-2.0). Reading deeply and rewriting from scratch avoids this; the study's rule is to describe, not to copy.

## Licence caveats

- **API says `NOASSERTION` but the file is MIT.** OpenAmika, Open-LLM-VTuber, warashi, ai-desk-mate and MoHan have a standard MIT text with extra paragraphs appended (carve-outs for Live2D samples, character art or third-party parts). GitHub does not classify that as plain MIT. The code is MIT; the carve-outs are what matters.
- **YUI** is PolyForm Noncommercial 1.0.0. Its file also says commercial use is not permitted and that bundled motion files keep their authors' terms. Not open source; never copy.
- **z-waif** has a "Modified MIT" text whose modification was not analysed (D04). Treated as not permissive.
- **Code licence is not asset licence.** Several rows state a different, stricter term for art or models:
  - R02: Live2D Cubism Core is proprietary; the character Amika is (C) MekaHime Inc., no rights granted; speech model files under the FunASR model licence.
  - R10: all artwork and branding reserved; some art made with generative AI.
  - R11: artwork and Live2D avatar models proprietary, all rights reserved.
  - R13: motion files keep their authors' licences.
  - R16: character art, persona and name excluded from MIT (ASSETS-LICENSE.md).
  - R06 and R08: Live2D sample models under Live2D's sample-data terms.
  - R15: Live2D Cubism Core and sample models are not included and have Live2D's terms.
- **Live2D.** The Cubism Core runtime is proprietary Live2D software, redistributable only under Live2D's licence agreements, and publishing a product built with it may need Live2D's own SDK release licence (OpenAmika's notice says so). Sample models have their own "free material" terms, several with commercial limits. None of this is covered by an MIT or Apache licence at the repository root. The study must not assume Live2D is usable in a shipped Peguwire; the plan's VRM-versus-other question needs its own legal read.
- **VRM models.** A VRM file carries per-model usage terms in its own metadata (who may use it, commercial use, redistribution, modification). A repository's code licence says nothing about them. R05's bundled AILIS.vrm and R18's optional VRM content pack were not checked model by model.
- **Voice engines.** R18 says VOICEVOX forbids bundling and R02 names models under their own licences. Voice assets and models are a separate licence question from the code in every row.
- **R07 N.E.K.O** is Apache-2.0 but its NOTICE lists code ported or closely followed from other projects (MIT and Apache-2.0), so its code is not all original.
- **R12 local-waifu** is a paid product; the repository holds a README and images only.
- **R05 AILIS** names a demo address that is a bare IP address; it was not visited.
- Statements such as "all bundled models are MIT or Apache 2.0" (R16's description) are the author's claim and were not verified.

## Needs legal review before anything is copied or shipped

1. Any use of Live2D Cubism Core or Live2D sample models in Peguwire.
2. Any VRM or voice model Peguwire would bundle or recommend.
3. R04 and D03: the fork's own NOTICE says GPL-3.0; do not treat them as references for code under any reading.
4. D04's custom text, if it is ever to be used for more than concepts.
5. Persona text from R02: the licence note allows adapting it, but the character is excluded; a lawyer should say what "adapt" allows for a product with its own characters.

This is a developer's reading of public files and not legal advice.

## Discovery lists

### yuri-os/awesome-agentic-ai-waifus (row D01; CC0-1.0, reviewed by its author in November 2026)

The README was read through its full-stack, agentic-framework, memory and local-inference sections. **Its voice, embodiment and later sections were not read** (about half of the document). The maintainer also lists their own project (YuriOS) and discloses it.

Included as rows (what Stage 2 might read):

| id | entry | why included |
| --- | --- | --- |
| D02 | YuriOS | an always-on loop and a conservative gate on unprompted messages, tools through an MCP server with allowlist and audit log: the proactive and safety domains |
| D03 | Soul of Waifu | parent of R04; listed to record that both are GPL |
| D04 | z-waif | custom licence; memory design; recorded as concepts only |
| D05 | amica | MIT browser character; relevant to the Browser head |
| D06 | mem0 | the most used memory layer |
| D07 | letta | the paged-memory reference |
| D08 | pipecat | voice pipeline with interruption handling |

Skipped, with the reason:

| entry | reason |
| --- | --- |
| Entries already in R01 to R18 (AIRI, Open-LLM-VTuber, N.E.K.O) | already rows |
| Ikaros-521/AI-Vtuber, ardha27/AI-Waifu-Vtuber, my-neuro, kimjammer/Neuro, riko_project, vixevia, BangDreamAi, projectBEA | streaming-first or Chinese-platform streaming stacks; the study is about a person's desk companion, not live streaming |
| LingChat, AIwaifu (HRNPH) | galgame-style chat and a fine-tuning platform; no new domain beyond the rows |
| ChatdollKit and AIAvatarKit | Unity SDKs; Peguwire has no Unity path |
| aituber-kit | web stack overlaps with amica; streaming chat ingestion is out of scope |
| nekro-agent | chat-bot platform (messenger bots); not a desktop companion |
| OpenClaw, Hermes Agent, CrewAI, LangGraph, ElizaOS, Microsoft Agent Framework and AutoGen, OpenAI Agents SDK, Claude Agent SDK, LiveKit Agents, Mastra, Pydantic AI, Strands | general agent frameworks; the brain question is studied in Stage 1b from the agents' own docs, not from these |
| Model Context Protocol and its servers | a protocol, read from its specification in Stage 1b |
| Graphiti/Zep, GraphRAG, the vector stores, LongMemEval, LoCoMo | memory infrastructure and benchmarks; Mem0 and Letta stand for the domain; revisit in Stage 2 if memory needs more |
| llama.cpp, Ollama, vLLM, SGLang, LiteLLM, oobabooga, LM Studio, MLX, TensorRT-LLM | inference engines; relevant to the brain options (Stage 1b), not to companion design |
| Open and roleplay-tuned models, abliterated models (Heretic is AGPL-3.0 per the list) | model choice, not design; the list also names uncensored model builds that are not appropriate for a product |
| Prior-art lists (proj-airi/awesome-ai-vtubers, parallelarc/Awesome-AI-Waifu) | more lists; only the first was checked for metadata (MIT, 534 stars) and not read |
| Sections from voice onward (TTS, STT, avatars, image and video generation, character formats, card explorers, frontends, fine-tuning, papers, communities, creators, media) | not read in this stage |

Notes on the list's claims: its star counts and "state of the art" wording are the author's and were not checked.

### https://lutopia.app/companion/ (not read)

The fetch was refused: the host is not in the plan's allowed list for this stage, and no interactive approval was available. **It was not read and no row was made.** It is a website, not a repository; if the owner wants it read, add its host to the allowed list.

## Open items for the cross-check

- Claude is to spot-check every `concepts_only` flag and 3 random rows against the repositories.
- R14 NeuralCompanion: the contributors API returned no one; the bus factor is unknown.
- R09's successor (OpenMeido, same author) was not examined.
- docs/licensing.md of R18 and THIRD_PARTY_NOTICES.md of R02 were read only in part.
