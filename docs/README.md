# Peguwire's documentation

Start with the first two pages; the rest is detail behind them.

| Page | What it says |
|---|---|
| [built.md](built.md) | **What Peguwire does today**, area by area: what each feature does, its code, its docs, the release that shipped it, its limits |
| [plan.md](plan.md) | **What is left**: planned work, open bugs, what waits on the owner or hardware, docs to bring up to date |
| [decisions.md](decisions.md) | The owner's decisions in their own words, from D78 (earlier ones are in the designs and ADRs) |
| [guide/](guide/README.md) | The user guide: task pages for people using Peguwire |
| [agents.md](agents.md) | **Peguwire and agents**: how Peguwire learns about agents, what it does with them, what it never does, what each agent gets |
| [versions/](versions/README.md) | Release notes, one page per version; [unreleased.md](versions/unreleased.md) is what `master` adds |
| [relay.md](relay.md) | Running the relay |
| [live-testing.md](live-testing.md) | Trying the app live: scratch cores, driving the UI, phones, the browser, Remote Desktop |
| [adr/](adr/README.md) | Architecture decisions: one per file, with the alternatives weighed |
| [design/](#design-pages) | Research, designs and reviews, below |
| [upstream/](upstream/herdr-core-elevated-ssh-autostart.md) | Issues raised with projects Peguwire depends on |

The repo's own rules for working on the code are in [`AGENTS.md`](../AGENTS.md).

## Design pages

Each page opens with its status; what is built is in [built.md](built.md), whatever a design says.

| Page | Topic | Status |
|---|---|---|
| [04](design/04-final-architecture.md) | Final architecture | built; detail as of M3 |
| [14](design/14-ui-refinement.md) | UI refinement log (passes 1–34) | living log |
| [15](design/15-platforms-and-translations.md) | Platforms and translations | built except macOS and iOS |
| [16](design/16-multi-machine.md) | Every computer in one window | built |
| [17](design/17-pairing-devices.md) | Pairing devices | built |
| [18](design/18-ux-ui-audit.md) | UX/UI audit | fixed but the medium-width rail, two literal radii and Shortcuts on phones |
| [19](design/19-tutorial-and-onboarding.md) | Tutorial and onboarding | partly built |
| [20](design/20-pasture.md) | The Pasture (first version) | built; revised by 23 |
| [21](design/21-agent-control.md) | Agent control (`peguwire` verbs, skill, linking) | proposed, not built |
| [22](design/22-agent-observability.md) | Agent observability (with 22a–22d) | built |
| [23](design/23-living-pasture.md) | The living Pasture | built |
| [24](design/24-pasture-review.md) | Review of the Pasture | findings open |
| [25](design/25-agents-window.md) | *Agent comparisons* (the Agents window) | built |
| [26](design/26-conflicting-agents.md) | Agents sharing a working tree | built |
| [27](design/27-may-be-stuck.md) | May be stuck | built |
| [28](design/28-advice-log.md) | The advice log | built |
| [29](design/29-companion/00-map.md) | An AI companion: the study (a folder of pages) | built; on in desktop builds |
| [30](design/30-pasture-valley.md) | Pasture Valley | opt-in desktop alpha and playtest |
| [31](design/31-pasture-workbench-study.md) | Pasture and Workbench | debug comparison and study protocol |
| [32](design/32-resuming-agents.md) | Resuming agents on *Start again*: every agent's resume and hooks | partly built: 21 agents resume (0.7.0); Amp, Auggie, Codebuff, Oz, Crush and Aider not |
| [33](design/33-agent-templates.md) | Starting an agent from a template (Peguwire's own, as Herdr Core's fail on Windows) | built |
| [34](design/34-usage-pace.md) | The usage forecast from recent use: options and a recommendation | proposal |
| [35](design/35-lead-agent.md) | A lead agent that coordinates other agents: the companion mapped against the role, what is missing, Q1–Q6 | proposal |
| [36](design/36-agents-start-again.md) | *Start again* for agents (a verb and an MCP tool) and after a restart, Q7–Q12 | proposal |
| [37](design/37-lead-agent-gaps.md) | What the lead still lacks: waking an idle agent (`inbox --wait`), a board, leases, the person's queue, Q13–Q16 | built |
| [38](design/38-board.md) | The board: each agent's task, lanes, queues, the lead's schedule and grants in one place (design 37 step 2), D112–D115 | accepted |
| [39](design/39-leases-and-questions.md) | Leases on shared resources and the person's questions answered in the app (design 37 steps 3–4), D116–D118, C18–C19 | accepted |
| [40](design/40-pasture-work.md) | The Pasture shows the work: the board's queue as plots on each farm, with ids, waits and blocks, and *Start an agent on this*, D125, C20–C21 | accepted |
| [patterns](design/patterns.md) | The design-pattern map: every feature, its force, its pattern, P1–P4 to fix | review pass 2026-12-23 |

Numbers 10–12 were never used. The early pages (01–03, 05–09, 13: research, baseline architecture,
terminal bake-off, SDK API, wireframes, MVP scope, roadmap, blueprint, scorecard) were retired on
2026-12-04 once built; git history keeps them, and their decisions live on in the ADRs.
