# Unreleased

<!-- The next version's notes, written as each change lands; build/bump.cs makes this page the
version's. A sentence or two of summary, then each change as one item with a bold headline under
Added, Improved or Fixed (empty groups are left out). Before you update: what a person must know or
do first. The rules are in README.md. -->

## What changed

### Added

- **Talk to the companion on Linux.** Press the microphone and say one of its questions, *yes*, *no* or
  *stop*, as on Windows. Linux has no speech recogniser of its own, so the first press offers to download
  one that runs on your computer (190 MB); what you say stays there and is never saved.
- **A lead agent hears its mail while idle.** `peguwire inbox --wait` waits until messages arrive for a
  terminal or its role, then says only how many. A lead runs it in the background: when it ends, Claude
  Code and Copilot CLI take a turn by themselves to read the mail, so you no longer type to wake the lead.
- **A board for agents and their lead.** `peguwire board` keeps each agent's own line saying what it is
  doing now, and the lead's lanes, queues and next checks, in your computer's Herdr Core, so a lead that
  restarts or compacts reads its state back instead of losing it. A check that falls due wakes the lead as
  mail does. A lead can note what you allowed a terminal and until when; agents are only ever told how many
  such notes there are, and never take one as your approval. To see it, open *Board* from a computer's menu
  in the sidebar, from the button beside the sidebar's heading when the sidebar lists no computers, or from
  the palette: each agent with its state and its line, the lanes and queues, the next checks, what waits on
  you, and those notes, marked as an agent's words that you should check in that terminal. The companion can
  tell you how many lanes, queued items and checks due the board holds, never what they say. Each *Show*
  button says whose terminal it shows, to a screen reader too.
- **Agents take turns at what only one may use at a time.** `peguwire lease take stryker --ttl 2h` gives
  an agent a lease on something like a mutation run or a test machine, and refuses, saying who holds it,
  while another agent does. With `--wait` the agent waits its turn, first come first served, and with
  `--min-free 6` it also waits until your computer has that much memory free. A lease runs out after its
  time even if the agent forgets to give it back. Nothing is ever stopped for a lease: it only lets
  agents agree. The *Board* page lists each lease, who holds it until when, and who waits for it.
- **Answer an agent's question with a button.** `peguwire ask "Which cache?" --option "Memory" --option "Disk"`
  shows the question in Peguwire with a button for each choice, and with `--own` a box for your own words, on
  every computer and phone watching. Your choice goes back to the agent as a message, so it carries on without
  you typing in its terminal. The agent is told it is a record of your choice, never your permission for
  anything, and a message only pretending to come from you is called out as not an answer.

### Improved

- **Computers that are not connected no longer fill the sidebar.** Under *Machines*, their lines now wait
  behind an (i) button beside the heading, which still says how many are not connected. Press it to show
  them, with why and their reconnect button, and again to hide them.
- **The Pasture's settings on a phone and in the browser.** Settings now shows them there too: opening on
  the Pasture, seasons, quiet sheep and the shepherd's shirt. The bleat stays a computer's, as a phone or
  a page has no sound for it.
- ***Show both* on the shared working tree notice.** When two agents start working at once in the same
  folder, the notice now offers *Show both*: the two side by side, wherever they are, without changing
  any workspace. Close a pane or open a workspace to go back. The *may be stuck* notice offers *Show*.
- **Give Claude Code Peguwire's tools from Settings.** Settings › Agents › *Peguwire's tools (MCP)*
  adds Peguwire's MCP server to Claude Code's own settings, so you no longer run `claude mcp add` yourself.
  The change is shown first, and *Remove* takes out just that server. Codex, Gemini CLI, OpenCode, Copilot
  CLI, Kilo CLI, Qwen Code, Droid, Cline, Kiro CLI, Cursor CLI, Pi, OpenHands CLI, Grok Build, Mistral
  Vibe, Junie, Kimi Code, Hermes Agent, Goose, Reasonix and Antigravity CLI get it the same way, in their own settings. A server you add with the agent's own `mcp add` after Peguwire's stays when
  you remove Peguwire's.
- **Teach more agents Peguwire.** Settings › Agents now teaches the Peguwire skill to Kilo, Qwen Code,
  Droid, Kimi Code, Mistral Vibe, Cursor, Kiro, Pi, Junie, Goose, OpenHands, Hermes and Cline too, each in
  its own skills folder, shown first and removed again as before.

### Fixed

- **Starting Peguwire again while it is busy brings the open window forward.** The open app made its
  listener only once its background work got round to it, so a second start made in a busy moment found
  nothing there and opened a second Peguwire on the same computers. It now listens from the start.
- **Agents read names and messages as written.** The `peguwire` command's JSON output wrote an apostrophe,
  `<`, `&` and letters outside English as escape codes (`don\u0027t`). It now writes them as they are.

- **Peguwire no longer uses more memory the longer you work.** Every terminal you had shown stayed in
  memory after you switched away from it, about 15 MB each, so a window left open for days could reach
  several gigabytes. A pane's memory is now freed when it closes; its program keeps running as before.
- ***Let them* links another computer again.** Letting this computer's terminals reach a joined computer
  always failed with "This computer's terminals may not reach it", because Peguwire noted your consent
  only after asking Herdr Core to link. It now notes it first, and takes it back if the link fails.
- **Joining a computer no longer breaks a Linux keyring kept without a password.** Peguwire kept a joined
  computer's key on several lines, which GNOME Keyring cannot read back from a keyring stored
  unencrypted, so every password in it was lost at its next start. Keys are now kept on one line, and
  one kept before is rewritten the first time Peguwire reads it.
- **The keyboard focus ring stays inside what scrolls.** In Settings, a field scrolled half out of
  sight drew its focus ring over the dialog's title. The ring now stops at the edge of the scrolling
  area, as the field does, a field or button tabbed to at that edge scrolls into view with its whole
  ring, and a list, menu or sidebar row draws its whole ring inside the row.
- **No "This computer" house in the Pasture on a phone or in the browser.** Before you pair one with a
  computer, the Pasture showed an offline house with *Reconnect*, though there is no computer to reach.
  It now shows an empty meadow that says to pair a computer, with a button to do it, and once you
  pair, the house carries the computer's own name.
- **A phone back in front dials each lost computer once.** A computer already waiting for you was dialled
  twice, and when two computers lost their line in the seconds after you came back, only the first was
  dialled again. Each now gets exactly one attempt per return; after that, *Reconnect* is yours.
- **No old terminal left in a pane after you reconnect.** A terminal closed while Peguwire was away kept its
  pane, and since a computer reuses terminal addresses, a new terminal could show up there. Those panes
  are now emptied when the computer is reached.
- **`peguwire again` starts Codex, Copilot and other script agents on Linux and macOS.** When Herdr Core
  ran with a shorter PATH than your shell's, as it does when started as a service, an agent that is a
  Node script ended at once ("env: 'node': No such file or directory"). It now starts the script through
  the interpreter your shell would use. And when a program does end at once, `again` says so and keeps the
  ended terminal in its place, instead of reporting it started and removing it.
- **A shared working tree names only who is working at the same time.** With three or more agents in one
  folder, a working agent's folder mark also named those already finished as "working at the same time".
  It now names only those working too; an idle agent's mark still names everyone it shares the folder with.

## Before you update
