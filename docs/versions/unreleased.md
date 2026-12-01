# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **See how full an agent's context is, and how much of its usage limits are left.** When an agent's
  own hooks report to Peguwire, its row in *Agents* shows a thin bar for its context. The pane header
  shows the same share, how many tokens each request to the model sends (the whole conversation, sent
  again with every request, and a turn makes one per tool call), what the last turn cost, and how many
  times the conversation was compacted. Once the context is half full or was compacted, and the agent
  is between turns, the header also offers to start it fresh with a handoff, with what a fresh session
  of that agent began at on that computer ("↻ ≈ 52k"): it asks before typing anything, saying what each request sends now and what a new session would. A click on the line opens
  everything it reported: model, tokens, cost and its account's usage limits, each a small bar the way
  Claude's status line draws it, with how much is used and how long until it resets. As in that status
  line, a bar is green, yellow from 50% and red from 80%, and so is an agent's context bar. The usage
  limits take no room the rest of the time: only once a window reaches 80% or, at its pace so far, would fill before it resets ("claude 5h 75% · full ≈ 15:00"), or the agent stops on a
  limit, does the status bar say so ("claude 5h 86% · 1h0m left", "codex limited · until 15:00"),
  naming in its tooltip the sessions a fresh start would shrink; a click opens the details. Nothing
  appears for an agent that doesn't report, and nothing is read from its screen.
- **Set up reporting in Settings › Agents.** For Claude Code, Codex, Gemini CLI, OpenCode and Copilot
  CLI, on this computer and on every computer you've added, Peguwire adds the hooks that report to
  its settings. It shows you the exact change first and keeps a copy of the file, and *Remove* puts
  the file back exactly as it was. Your own Claude status line keeps working as before. Start the
  agent again afterwards; Codex asks you to accept its new hooks the first time.
- **Know when a rate-limited agent can go on, and hear when it can.** An agent that stopped on its
  usage limit shows "until 15:00" in *Agents* in place of how long it has waited, worked out from the
  limits it reported. When that time comes, Peguwire says so in its window, naming that agent's
  sessions worth starting fresh, the largest first.
- **Notifications when an agent needs you.** Turn them on in Settings › General › *Notifications*,
  and Windows or your Linux desktop tells you when an agent comes to need you or a usage limit
  resets, but only while Peguwire isn't the window in front; clicking one brings Peguwire forward with
  the agent it names open. On Android they're on unless you turn
  them off, and Android asks your permission the first time. *Keep running in the background*
  keeps the phone connected while Peguwire is out of sight, so they keep arriving; Android shows
  its own notice while it does. Turning it on asks Android once to leave Peguwire out of battery
  optimisation, and some phones (Honor, Huawei, Xiaomi) also need Peguwire allowed to run in the
  background in their own battery or app launch settings.
- **See which terminal started which.** When a program starts another terminal through Herdr Core
  (`hc run`), the new one's row says "started by" and the first one's row lists what it started, in
  their tooltips and in what a screen reader hears, by the names you see in the list.
- **Start an agent fresh, with a handoff.** For an agent that reports to Peguwire and is between
  turns, *Start fresh with handoff…* in its row's menu asks it to write what a new session needs to
  know into a new file in its folder (under `.peguwire`). Once it has, the same agent starts fresh
  in a new terminal beside it with the request to read that file as its first prompt, so anything it
  asks first, such as whether to trust the folder, is yours to answer before it reads. Tried with
  Claude Code, Codex, Gemini CLI, OpenCode and Copilot CLI. You see what will be typed before
  anything happens. The old terminal keeps running until you end it, and Peguwire never reads the
  handoff. If the agent writes nothing, nothing is started.
- **A sheepdog in the Pasture shows who has waited longest.** Of all the agents that need you, the
  dog sits beside the one that has waited the longest, and moves on once you answer it. An agent
  asking for permission stands behind a gate. A screen reader hears the same: "waited longest, the
  sheepdog is with it".
- **The Pasture is a little pixel-art farm.** Each workspace is a fenced paddock of grass with a gate,
  and its sheep are drawn sheep: an agent at work grazes, one that needs you turns and calls, one
  that has finished lies down, and one with nothing to report ambles about its own patch of the
  paddock. The state's picture still floats above each sheep, on a small bubble so it reads on the
  grass, and the workspace's colour marks its fleece. A few sheep amble at a time, so even a big flock
  stays light on your computer. The shepherd stands by the sheep you're working with: the one whose
  card is open, or whose terminal has the focus. It leans on the gate when that agent is asking your
  permission, and waits at the house door while you're away from Peguwire. A program an agent started
  in a terminal of its own (`hc run`) runs as a lamb at that sheep's feet until it ends. For an agent
  that reports to Peguwire, its fleece grows fuller as its context fills, it is shorn for a moment when
  its conversation is compacted, and a dry trough stands beside it while it waits on a usage limit. With *seasons* on, the grass
  follows the time of year, and with *day and night* on it dims at dusk and night by your clock, while
  the sheep and their pictures stay as clear as by day. High Contrast keeps the plainer drawn Pasture. With motion off, nothing ambles.
- **Each sheep in the Pasture has a card, and a name of its own.** Clicking a sheep, or pressing
  Enter on it, now opens its card instead of its terminal: what it is doing and for how long, what
  its agent reported, and where it stands. *Open terminal* is the first button, so Enter twice still
  opens it, and so does a double-click on the sheep; an ended sheep's card offers *Start again*. Give
  the sheep a name, a white, brown or black fleece and a breed (plain, curly or black-faced) on its
  card: it keeps them when you start it again, and its terminal keeps its own name.
- **Keep a list of quests for each workspace.** A workspace's paddock in the Pasture has a quest board
  on its sign; open it to add what is still to do there, tick a quest done or take it off. Give a quest
  to a sheep on its card, and the sheep says it is on that quest. The list is kept on the workspace's
  computer, so everyone looking at it sees the same one. A workspace can also follow a GitHub,
  GitLab, Gitea, Jira or Azure DevOps project: its issues show on the board, open first, and one the
  tracker counts as done counts as done. They are read with that tracker's own command (`gh`, `glab`,
  `tea`, `jira` or `az`) on the workspace's computer, so it must be installed and signed in there;
  Peguwire keeps no token. Following a GitHub or GitLab project,
  the workspace earns a keepsake for each pull or merge request merged there from then on (and on
  GitHub for each release whose tag passed its checks), counted on its board; a keepsake is only for
  show.
- **A barn and a shepherd's house in the Pasture.** An agent whose terminal has ended now rests in
  its computer's barn, below the paddocks, instead of leaving trodden ground in its spot; open its
  card there to start it again. The shepherd's house at the top holds the Pasture's own settings
  (open on the Pasture, bells, seasons, day and night, and the shepherd's shirt), changed right there.
  Two more there, both off until you choose them: a bleat when an agent comes to need you while
  Peguwire is out of sight (on Windows and Linux), and *Quiet*, where the sheep stand still and
  nothing bleats.

### Improved

- **The Pasture switches with your terminals, in the same window.** It no longer opens a window of
  its own: the sheep in the bar at the top shows the Pasture in place of the terminals, and the same
  button brings them back, as do *Show the Pasture* in the command palette, Ctrl+Shift+H, and on a
  phone Back. Opening a terminal, from a sheep or anywhere else, goes back to the terminals. It works
  the same on a computer, a phone and in a browser. *Keep the Pasture above other windows* is gone
  with its window, and *Open the Pasture when Peguwire starts* now opens Peguwire on the Pasture.
- ***Next needing you* goes to the longest wait first.** Ctrl+Shift+N used to go down the list; it
  now goes to the agent that has waited longest, then the next longest, the same one the Pasture's
  sheepdog sits beside.
- **Start again tidies up after itself.** Once the new terminal is running, the ended one it replaces
  leaves the list, so you no longer have to remove it by hand. If the new one fails to start, or
  Peguwire never learnt what ran in it, the ended one stays so its last screen can tell you.
- **Copy a selection as one line.** Claude Code and similar programs break their own long lines to
  fit the pane, so on a phone a copied paragraph is full of line breaks. *Copy selection as one line*
  in the command palette joins the lines with spaces.
- **A phone's connection no longer runs with administrator rights.** On Windows, when your account
  is an administrator, a device connecting over SSH used to carry its terminals' traffic through a
  program running as administrator. Now that program runs as you without those rights, as Herdr
  Core already did. If Herdr Core itself was started as administrator, the device now gets the same
  message your desktop does, and *Restart Herdr Core here* fixes both.
- **Fold the sidebar's sections.** Click the heading of the workspaces (or computers) or of *Agents*
  to fold it, and the other takes the room: on a short screen, where the two used to crowd each
  other, give the space to whichever you need.

### Fixed

- **Start again resumes the right Claude conversation.** A Claude sitting idle used to be recorded
  without its conversation, so starting its terminal again opened a new conversation. Peguwire now
  reads the conversation from the file Claude keeps while it runs (for a Claude on another computer, the conversation that Claude reports itself, a new one after `/clear` too), and looks again at idle agents on
  this computer every half minute. A Claude started with a prompt (`claude "…"`) comes back without
  that prompt being sent again.
- **Start again no longer types an agent into itself.** A terminal started with the agent as its own
  program (`hc run codex`, `hc run claude`, or on Linux any agent) was started again with the agent,
  and then its name was typed in as if into a shell, so the agent got its own name as a first message
  (a Claude on another computer got `claude-code --resume …`). It now starts the agent as it ran, a
  Claude with its conversation, and types nothing.

- **A phone comes back connected.** After a while on the home screen or in another app, Peguwire on
  a phone used to find its connection "lost" and wait for you to tap *Reconnect*. It now connects
  again by itself as it comes back.
- **The phone's top bar sits right under the clock again.** It sometimes started far lower, with an
  empty band above it: the space kept for the status bar was taken three times over.
- **A question can no longer be minimised out of sight.** A dialog on the desktop could be
  minimised, which hid it while the window behind it still waited for an answer.

## Before you update
