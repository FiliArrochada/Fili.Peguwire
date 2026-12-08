# 10 — Licensing, terms and IP (Stage 4)

**Status:** design, 2026-12-05. Not legal advice: open questions are listed for a legal reading
where the owner wants one.

## Peguwire's own position

Peguwire is all rights reserved. It may therefore carry **no copyleft code or content**: nothing from
a GPL, AGPL, non-commercial or unlicensed source is copied, translated or bulk-imported; a clean
implementation from a description in our own words is allowed. LGPL natives loaded as separate
libraries are acceptable, and so is a GPL program run as a separate process the person installs.

## References

[research/references.csv](research/references.csv) holds one row per reference: the licence of its
code and of its assets, pinned commit, activity and a `concepts_only` flag, with
[references-notes.md](research/references-notes.md). The [catalogue](research/feature-catalogue.csv)
carries each feature's licence. In this design:

- **Concepts only**, described in our own words, from every row flagged `concepts_only=yes`. Named in
  the design where used: YUI's Herdr plugin (PolyForm Noncommercial; D19), CapriCore (F-A1-024), and
  the YUI rules F-CP-025 to F-CP-027.
- **Permissive references cited as concepts** (R02 OpenAmika, MIT with assets carved out:
  F-CP-004, F-CP-005; R18 Lumi, MIT: F-A1-015): no code is copied, so no notice is owed; if any ever
  is, its notice goes through `build/notices.cs`.
- **The MCP specification** is followed, not copied, by the hand-written JSON-RPC loop of
  ADR-0029; its licence is checked when the loop is written (unverified here).
- **Nothing was cloned or run** from a reference; reading went through the GitHub API and the web
  ([00-map](00-map.md), *Rules this study keeps*).
- **No Live2D or VRM** (D24): their runtimes' and models' terms are not in play.
- **Art:** the Pasture's CC0 sheets only, credited in `ASSET_CREDITS.md` (ADR-0024).

## Agents' terms (BR1)

| Agent | What was found | Effect on the design |
|---|---|---|
| Claude Code | Its legal page (`code.claude.com/docs/en/legal-and-compliance`, § *Authentication and credential use*, read 2026-12-05; terms may change, so re-read before each release that offers it, [12](12-roadmap.md)) forbids third parties routing requests "through Free, Pro, Max, or Ultra plan credentials on behalf of their users", says developers' products "should use API key authentication", and does not prevent an end user signing in to the unmodified binary with their own subscription ([01](01-brain-feasibility.md) § Terms of use) | **The owner decided the companion may use it on a subscription (D18).** Recorded as a risk ([12](12-roadmap.md)); fallback: the person's API key, or BR2 |
| Copilot CLI | not found in the pages Stage 1b read on 2026-12-05 (automate-with-actions, acp-server, cli-command-reference, cli-programmatic-reference, and the build's own help, version 1.0.121; [reviews](reviews/agents-docs-review.md)); GitHub's general product terms and Copilot-specific terms were not read for this use | **ships only after its terms are read** ([03](03-vision-and-scope.md), T14) |
| Gemini CLI | not checked, including what the free tier does with prompts | not in the MVP |
| Codex, OpenCode | not checked | not in the MVP |

Peguwire runs the person's own, unmodified agent, which they signed in to themselves, and never sees
or reads their credentials.

## Speech engines

| Engine | Licence or terms | How the design uses it |
|---|---|---|
| Windows speech (WinRT / OneCore voices, recognisers) | the OS's terms | platform service, nothing shipped |
| Android `TextToSpeech`, `SpeechRecognizer` | the device's engines' terms | platform service; network voices filtered out |
| speech-dispatcher, espeak-ng | GPL | **a separate process the person installs** (one package on Debian 13); nothing linked or shipped |
| Piper, local recognition models (whisper.cpp, sherpa-onnx, Vosk) | various; Piper GPL; sherpa-onnx's phonemiser licence unsettled (Copilot's voice input) | not in the MVP; opt-in later, as separate processes, after a licence check |
| A cloud speech service (D25) | the vendor's terms, **not read** | chosen at implementation; its terms (retention, training, regions) read before it ships |
| Web Speech API | the browser's | later, for the page |

## Packages

New packages (an MCP or ACP library, an HTTP client) go through `Directory.Packages.props` and
`build/notices.cs`, which generates each head's `THIRD-PARTY-NOTICES.md`; a package whose licence is
copyleft is refused for any head. The `peguwire mcp` helper is NativeAOT and uses a hand-written JSON-RPC loop rather than a
reflection-based SDK (ADR-0029), so it adds no package; the loop is tested in phase 1
([12](12-roadmap.md)).

## Data and privacy terms

A BR1 vendor, a BR2 provider and a cloud speech service receive the person's data under their own
terms. **None of their retention or training terms has been read**:

| Receiver | Data terms | Read? |
|---|---|---|
| Anthropic (BR1 Claude Code, subscription) | consumer terms and privacy policy for the person's plan | no |
| GitHub (BR1 Copilot CLI) | Copilot's product and privacy terms for the person's plan | no |
| A BR2 provider | its API terms | no (none chosen; D15) |
| A cloud recogniser (D25) | its speech service terms | no (none chosen) |

The consent screen for each path names who receives what and the shape of what is kept (a BR1 session
holds the whole conversation; a BR2/BR3 request holds what it carried), says it is **kept under their
terms**, with a link to them, and claims nothing specific about retention or training until those
terms are read ([09](09-security-and-privacy.md), consent matrix).

## Copilot CLI's terms, read for phase 4 (2026-12-07)

Read by Claude for the owner's ruling ([17](17-phase4.md), decision 1); quotations verbatim, no legal
advice. Pages: GitHub Terms of Service (effective 2026-04-27), GitHub Terms for Additional Products and
Features (2026-08-27), GitHub Acceptable Use Policies (undated), the Copilot CLI and its ACP server
documentation (undated), the GitHub Copilot Product Specific Terms (deprecated 2026-03-05) and the
GitHub Generative AI Services Terms (March 2026).

**Which terms govern.** Additional Products: "For all other GitHub Copilot users, your use of GitHub
Copilot is governed by" the Terms of Service's section J. The Product Specific Terms "only apply to
Copilot Business and Copilot Enterprise, and only when purchased directly from GitHub", and the
Generative AI Services Terms say "If you do not purchase GitHub under a volume licensing agreement, this
document does not apply to you."

**What bears on the use.**

- *The documented use.* The ACP server page: "**Custom frontends:** Create specialized interfaces for
  specific developer workflows" and "Use **stdio mode** when an editor, IDE, or script spawns Copilot
  CLI directly as a subprocess"; its example spawns `copilot --acp --stdio` and sends prompts. "ACP
  support in GitHub Copilot CLI is in public preview and subject to change."
- *One person's login.* Terms of Service B.3: "Your login may only be used by one person — i.e., a
  single login may not be shared by multiple people." The companion runs the person's own CLI, signed
  in as them, for them.
- *Volume.* AUP 4: no "excessive automated bulk activity, to place undue burden on our servers through
  automated means"; AUP 9: usage "significantly excessive in relation to other users of similar
  features" may be throttled or suspended. Terms of Service H: GitHub "in our sole discretion, will
  determine abuse or excessive usage of the API." No threshold is given. A companion turn is one prompt
  the person typed; the self-test is one turn per Copilot version.
- *Resale.* AUP 6: "You will not reproduce, duplicate, copy, sell, resell or exploit any portion of the
  Service, use of the Service, or access to the Service without our express written permission."
  Peguwire sells no access: each person brings their own CLI and subscription. Whether a paid app that
  drives it counts as exploiting "use of the Service" is not defined.
- *Output.* Terms of Service J.5: "You are responsible for your use of Output".
- *Retention.* The deprecated Product Specific Terms said GitHub retains prompts to tools "that operate
  outside of your code editor, such as Copilot for the Command Line Interface"; the current terms for
  individuals were not found to say otherwise (data terms in the table above stay unread).

**Summary.** Nothing read expressly permits or forbids a desktop app starting the person's own Copilot
CLI over ACP for that person; GitHub's own documentation names custom frontends spawning it as a use.
The limits that apply are one person per login, no excessive automated volume, and no resale of
access; whether AUP 6's "exploit ... use of the Service" reaches a paid app is the open point.
**The owner ruled to proceed (D51, 2026-12-07)**; the open point stays a risk ([12](12-roadmap.md) §
Risks).

## Open legal questions

1. Whether a companion sending turns through a subscription-signed-in Claude Code counts as
   "routing requests … on behalf of their users" (D18 decided to proceed; the question remains a risk).
2. Copilot CLI's terms for this use: read 2026-12-07, the owner ruled to proceed (D51); whether
   AUP 6 reaches a paid app remains open.
3. The cloud speech service's terms, once one is chosen.
4. The licence of any local model or phonemiser, if one is ever offered.
5. Whether a reference author would grant a licence for code (D19 says concepts only; asking is
   not planned).
6. The data terms (retention, training, regions) of each receiver in the table above, read before
   its path ships.

**Copilot review:** batch 5 (see the gate table in [00-map](00-map.md)).
