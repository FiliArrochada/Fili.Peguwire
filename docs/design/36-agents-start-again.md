# 36. *Start again* for agents, and after a restart

**Status:** decided (2026-12-22): the owner answered Q7–Q12 as D88–D93 ([decisions.md](../decisions.md)):
the call removes the ended record (not the recommendation; ADR-0009's second amendment), names, a
workspace or `--restarted`, the verb and the app's offer, the restart notice, no task riding along,
and the agent as the terminal's own program. Built 2026-12-22 (built.md *Again*, *After a restart*).
The §7.1 spike found a Windows core cannot start a bare `claude` or `copilot` (it takes them for
scripts and fails on `sh`) but starts a full path, `node <script>` or a `.cmd` by path: `again` finds
the program's path itself (`ProgramPath`).

The owner asked "can we make it available?": *Start again* (built.md *End, remove, Start again*) as a
`peguwire` verb and a matching MCP tool, so an agent can bring back ended agent terminals.

## 1. Why

After the computer restarted, a lead agent had to bring back 14 ended agent terminals. No verb or tool
could, so it went around Peguwire: `hc run` with each agent's resume line, the workspace and sheep
labels copied by hand. That left the ended records and the display names behind, so it then renamed
the new terminals and removed the ended records, each with the owner's go-ahead. The app's *Start
again* does all of that in one press: the same folder, name, labels, workspace and pane; the agent's
own session resumed; the ended record removed once the new one runs.

## 2. What *Start again* does today (the app)

`TerminalLifecycle.StartAgainCoreAsync`, per ended terminal:

1. **Refuses an agent that would begin a new session** (`ResumesNothing`, `NotResumable`, design 32 §6):
   one that reported with no command recorded, or whose recorded command names no session.
2. **Reads what ran** from the layout document's `Programs` (by address), which the app records from
   this computer's processes (`ILocalProcesses`, `ClaudeSessions`), every 30 s while it runs.
3. **Starts a new terminal** with the ended one's folder, name (unless a live terminal took it), labels
   (all but the read mark and the old agent report), keep and computer (`AgainOptions`).
4. **Runs the agent**: as the terminal's own program when it was (`RunsItself`, argv as recorded), or
   **types the line into the new shell** after `ShellCommand.CommandLine` checked it, so quitting the
   agent leaves the shell as before.
5. **Takes its place** in every layout that showed it (`Replacing`, which also moves `Programs`).
6. **Removes the ended record** once the new one runs (ADR-0009's exception, allowed because the press
   is the person's).

A workspace's menu has *Start all again*. Nothing offers it across workspaces or after a restart.

## 3. Where a verb collides

- **The verbs never end, remove, type into or focus a terminal** (AGENTS.md, design 21 §6). Step 4's
  typing and step 6's removal are both out, as written.
- **Starting a program on an agent's call is a new power.** Today an agent starts programs itself with
  `hc run`; Peguwire's verbs start nothing.
- **ADR-0009's removal exception is tied to the person's press.** An agent's call is not that.

What makes it safe enough to consider: the verb would start **only what Peguwire itself recorded as
resumable**, in an **ended** terminal's place, never a command the caller gives. An agent can already
run anything with `hc run`. The verb adds only the bookkeeping (place, names, labels) and the rules that
refuse a wrong resume.

The alternative that needs no new power (Q9): no verb at all, only the app's restart offer (§5), so
bringing terminals back stays the person's press. It covers the restart case that prompted this, but not
an agent bringing back one terminal it needs mid-task.

## 4. Proposed shape

`peguwire again <t>...`, `peguwire again --workspace <w>`, `peguwire again --restarted` (Q8); MCP tool
`peguwire_start_again` with the same three forms. Per terminal, in order:

1. **Ended only.** A live terminal is refused.
2. **Resumable only**, by the app's own rules: the same `ResumesNothing` test over `Programs`, plus the
   session the agent itself reported last (label `peguwire.agent`), as design 32 §4 already lets it
   replace the one a command line named. Refused, with the app's own reason, otherwise.
3. **This core only**: `Programs` are recorded for this computer's processes; another computer's
   terminal is refused (the app falls back to the agent's name in the shell's folder there, which is
   not a resume).
4. **Starts the agent without typing** (Q12): the recorded argv as the new terminal's own program, the
   way `RunsItself` already does, so nothing is ever typed. The cost: quitting the agent ends the
   terminal instead of leaving a shell.
5. **Same folder, name, labels, workspace and pane** (`AgainOptions`, `Replacing`): the app's own edits.
6. **The ended record** (D88): removed by the call once the new terminal runs, as the app does (rm only;
   a failed start leaves it; told to `RemovalWatch` first). ADR-0009's second amendment.
7. **Says what it did** per terminal: started as `t12`, or refused and why. Exit 0 when all started,
   1 when any was refused, as the other verbs do.

## 5. A restart offered by the app (Q10)

Herdr Core says why a terminal ended: `reason` is `stopped_by_restart` when nothing ran it any more
after a restart (also `host_shutdown` when Windows ended the session). When the app connects and finds
two or more ended that way, it offers once, as a notice: "*n* terminals ended when the computer
restarted. *Start them again…*". The confirmation lists each terminal and, for any that cannot resume,
why. The person's one press then runs today's *Start again* for each, removal included, because it is
the person's action. This needs no verb, and it is the path the person is most likely to want.

## 6. A task riding along (Q11)

Design 33 gives a **new** agent its first task through the agent's starting-prompt argument or a
`.peguwire/task-…md` file, never typed. Whether an agent takes a prompt **together with** its resume
argument (`claude --resume <id> "<task>"`) is not proved for any agent. Recommendation: not in the first
step; prove it per agent later, as design 33 §8.1 did for starting tasks.

## 7. Work, riskiest first

1. **Spike: running each agent's resume line as the terminal's own program**, on Windows and Linux, on
   a scratch core: npm shims (`.cmd`), interpreters (`node …/bin/gemini`) and agents that need a shell
   to find themselves. `RunsItself` covers only agents started that way; for agents started from a
   shell this is unproved. If it fails for some agents, the verb refuses those (Q12 (b) is the other way).
2. **Move the resume table into a library the command can use**: `AgentSessions` and the
   `ResumesNothing` rule live in the app today (`Common/`, `Shell/TerminalLifecycle`). They move to the
   AOT-safe agents or layout library, so the app and the command share one table, as the layout edits
   already are.
3. **The verb and the MCP tool**, under the same rules as the layout verbs (argument checks, `-`
   refused, own connection, retries on a version clash).
4. **The ended record removed by the call** (D88): `RemoveOnAsync` after the new one runs, as
   `StartAgainCoreAsync` does; no replaced mark and no app confirmation.
5. **The app's restart offer** (Q10).
6. **The skill text, `--skill`, docs and the release note.**

## 8. Rules that hold whatever is chosen

- Never a command the caller supplies: only what `Programs` and the agent's own report recorded.
- Never ends anything, never types, never focuses; the only record the verb removes is the ended one
  it replaced, once its replacement runs (D88).
- A start that fails leaves the ended terminal as it was.
- No terminal bytes, arguments or session ids in logs.
