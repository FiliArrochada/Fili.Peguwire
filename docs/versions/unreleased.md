# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Compare your agents.** A new window, opened from the chart button beside the sidebar's *Agents*
  heading or from the command palette (*Compare agents*), compares the agent sessions this device has
  kept: what each request carried before and after a fresh start, and turns, time, tokens,
  compactions, limit stops and cost by agent, by model and by project, over the last 7, 30 or 90 days
  or all time. Each number is the median of the sessions it counts, with that count; with fewer than
  five sessions it says so, and an X marks what an agent does not report. It shows measured numbers
  only, never a saving or a cause. Each agent has its own colour dot, the same in every tab, so it is
  easy to follow. Projects on this computer take their folder's name; any project can be renamed on
  this device.
- **Two agents in one folder.** When two agents on a computer work in the same working tree (the same
  repository folder, wherever in it they started), their rows and pane headers show a folder mark that
  says with whom; while both work at once it takes the warning colour and the window says so once,
  as their edits can overwrite each other. Agents in separate worktrees or clones are not marked.
  The reporter learns where a working tree begins when Peguwire next refreshes it; agents already
  running are compared by the exact folder they started in.
- **An agent that may be stuck.** When a working agent's same tool call fails three times or more in
  one turn (the same command, the same file), its row and pane header show a quiet mark that says how
  many times, and the window says so once. It says "may": a retry can be right. Peguwire never sees
  which call it was, only that it repeated. It works for Claude Code; for Gemini CLI only when a tool
  itself fails (a file not found), as Gemini does not say when a command failed; Codex does not say
  when a call failed at all.
- **How Peguwire's own advice went.** The *Agents* window has an *Advice* tab. For *start fresh*,
  *may be stuck* and two agents in one working tree, it shows how often each was shown and how often you
  acted on it (opened that terminal, or started fresh), how long it showed, and how the session went
  afterwards. It is shown as measured numbers, acted on beside not acted on, and the tab says these are
  not comparable groups: you chose when to act. The log stays on this device and holds numbers and ids
  only; Settings › Agents can clear it.
- **Update reporting.** Settings › Agents offers *Update…* where reporting was set up by an earlier
  version that added less than this one: the change is shown first, as for setting up, and *Remove*
  still gives the file back exactly as it was.
- **Claude's prompt cache and last request in Agent details.** For Claude Code, the details show the
  last request split as Claude's own status line splits it (new input, read from the cache, written to
  the cache, and output), whether the prompt cache is still warm and until when, how much the next
  request would write again once it has gone cold, and how the cache did this session (share read
  from it, tokens written, misses). The context row says when a request went over 200k tokens. A cache
  that goes cold shows as cold at its expiry time without waiting for a new report. These are the facts
  that tell whether going on or starting fresh is cheaper.

### Improved

- **A fresh-start offer that knows Claude's prompt cache.** For Claude Code, the offer to start fresh
  now counts how often the session's cache went cold (each time the whole conversation is written
  again, which a smaller fresh session pays on far fewer tokens), so a session that keeps going cold
  is offered a fresh start sooner. It also prices cache writes as Claude's one-hour cache charges them,
  so the offer comes a little later than before for a session that seldom goes cold. When the cache
  has gone cold, the offer's tooltip and the confirmation say so: going on would write the whole
  conversation again too.
- **Start fresh replaces the old agent.** The fresh agent now opens in the old one's pane, and once it
  is up and has been asked to read the handoff, the old agent is ended (the confirmation says so). The
  old terminal stays in the list, ended, until you remove it. If the fresh agent does not come up in
  time, the old one keeps running.
- **The fresh-start offer is easier to notice.** The first time it appears for a terminal, a short line
  runs twice round it. Nothing moves when motion is off in Settings or in the system.

### Fixed

- **Claude's token counts.** Agent details showed Claude's last request as the session's tokens in and
  out. Claude does not report session totals, so that row is gone for Claude; the last request is now
  shown as what it is.

## Before you update

- **To see when an agent may be stuck**, open Settings › Agents after updating and choose *Update…*
  for Claude Code and Gemini CLI, then start those agents again.
