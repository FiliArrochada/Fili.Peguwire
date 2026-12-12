# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Sixteen more agents report here and come back on Start again.** Settings › Agents can now set up
  reporting for Kilo CLI, Qwen Code, Droid, Grok Build, Kimi Code, Mistral Vibe, Cursor CLI, Kiro CLI,
  Pi, Junie, Goose, OpenHands CLI, Hermes Agent, Cline, Reasonix and Antigravity CLI. Each
  then shows its state, context and turns like the others, and Start again continues the session
  it was in. Hermes asks once, in its terminal, to allow Peguwire's hooks. Two Hermes running at once
  in one Herdr Core, or two Clines in one folder, report nothing until one of them ends.

### Improved

- **Start again brings Gemini CLI, Codex and OpenCode back to their sessions.** Starting an ended
  terminal of one of them again now continues the session it was in, as Claude and Copilot do, once
  its reporting is set up in Settings › Agents.

### Fixed

- **Start fresh keeps Codex's settings and drops what it should.** A Codex started with
  `-c key=value` lost the `-c`, and the value became a prompt; it is now kept. An OpenCode started on
  a session with `-s`, or a Claude with `--session-id`, no longer starts fresh in that same session,
  and an agent started with a prompt no longer gets that prompt again beside the handoff.
- **Start again no longer types into an agent it restarts.** On Linux, an agent installed with npm
  (Gemini CLI, for one) was started again and then had its own command line typed into it as a
  message. It is now started directly, as it was the first time.
- **Start again starts an agent the way it was started.** An agent that is its terminal's own
  program is started again by the command it was first started with, not by the file that command
  ran (Codex's changes path with every update) or the name the process gives itself (Kimi's
  `kimi-code` is no command). An agent run as a script (`node …/cli.js`) keeps its script when it is
  started again or fresh, rather than losing it as if it were a prompt. A session the agent reported since replaces the one its command line
  named, and a Gemini CLI session is resumed only once a model has answered in it, as Gemini keeps a
  session only from then on.
- **Only a real session id is ever resumed.** Start again takes only the exact session id each agent
  makes, never one that could be read as an option or with anything around it.
- **Start again no longer starts a new session in place of an agent's ended one.** When an agent
  never said which session it was in, Start again is greyed out in the terminal's menu and its
  tooltip says why; pressed from the pane or the Pasture, it says so and starts nothing. Before, it
  ran the agent again, which began a new session, or opened a bare shell. Other programs start again
  as before.

## Before you update
