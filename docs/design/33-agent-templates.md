# 33. Starting an agent from a template

**Status:** built (2026-12-12; unreleased): steps 1–5 of §7, what was proved live in §8. Owner's ask: "aside from the agents' *Start again* there
should be a start agent template if possible (Herdr Core templates are not working, see alternatives)";
then: "a template that starts Claude could be reused, where I simply state the folder and/or options".
How this fits the rest of Peguwire's agent work is in [agents.md](../agents.md).

## 1. The problem

Starting an agent today means *New terminal* › *Command* and typing its whole command line, such as
`codex --model gpt-6-luna -c approval_policy=on-request`, every time, on every device. On a phone,
that is the hard part. A template holds the agent and how it is started, and is **reused**: on any
computer, in any folder, the person states only the folder, any extra options and the task.

Herdr Core has templates, and Peguwire had a *Template* choice and an editor for them (0.2.0). They are
hidden since 0.5.2 (`NewTerminalViewModel.TemplatesOffered`):

- Herdr Core starts every template's command with `sh -c`, so on Windows any template fails with
  `cannot start "sh": sh: not found on PATH`, and its `shell` setting does not apply to templates
  ([herdr-core#245](https://github.com/herdrdev/herdr-core/issues/245), open on 2026-12-12; pull
  requests #35 and #502 would fix it, neither merged or released).
- A Herdr Core template sends its instructions and the task by typing them into the agent's prompt as
  its first message, which Peguwire's own rules avoid (Claude Code's prompts are menus).
- A Herdr Core template is a file on one computer, bound to it.

## 2. What a template must do

1. Be reused: one template starts its agent on any computer, in any folder, with options added at start.
2. Work on every computer Peguwire reaches, Windows first.
3. Be usable from a phone or a page, which cannot type long command lines comfortably and has no core
   of its own.
4. Take a task, delivered so the agent starts with it, without typing into the agent's prompt.
5. Show word for word what will run before anything starts (AGENTS.md: the app types only after a
   confirmation that shows what it will type).
6. Fit *Start again* and design 32: an agent started from a template is recorded and resumed like any
   other.

## 3. Alternatives

| # | Alternative | Verdict |
|---|---|---|
| A | **Wait for herdr-core#245.** | Rejected (owner, 2026-12-12): no date, still types the task into the prompt, still one computer's files. Herdr Core's *Template* choice is dropped for good (§4.6). |
| B | **The person puts `sh` on Windows' PATH** (Git for Windows). | Not the product: Peguwire never installs anything on a computer. |
| C | **Herdr Core templates whose command avoids `sh`.** | Impossible: the core wraps every command in `sh -c`. |
| D | **Saved templates in `settings.json`.** | Rejected: per device, so a template made on the desktop never reaches the phone. |
| E | **One built-in template per agent Peguwire knows**, from design 32's table, stored nowhere. | **Recommended, first** (§4.1): reuse with nothing to store or copy. |
| F | **Saved templates in a core document on every computer**, `peguwire.templates`, kept in step by Peguwire. | **Recommended, second** (§4.5): the person's own presets, on every device. |
| G | **Saved templates as files on each computer** (Herdr Core's `.md` format) through `file.*`. | Rejected: hand-editable, but copying to every computer means a file round trip per machine and per-system folder lookups. |
| H | **The agents' own presets**: Claude's `--agent`, Codex's `--profile`, Copilot's `--agent`, Gemini's extensions. | Complementary: a template's options may name one. |
| I | **The person's own scripts or aliases**, through *Command*. | Already possible; no task box and no known agent. |

## 4. The proposal

### 4.1 Built-in agent templates

*New terminal* gains **Agent** beside *Shell* and *Command*. It lists one template per agent in design
32's table (`AgentSessions`), marked by whether the chosen computer has it: *Settings › Agents* already
finds each computer's agents (`AgentSetupService`), and an agent not found there is listed last, with
the reason. Nothing is stored: the template is the table's row.

The person picks the agent, the computer and the folder, and may type:

- **Options**, added after the program (`--model opus`, `-c approval_policy=on-request`). They are the
  person's own words, typed in their own dialog, so they are taken as the person types them, as
  *Command* takes a line today.
- **Task**, the agent's first message (§4.3).

### 4.2 How it starts

The dialog builds the line it will run and shows it in full before *Start*, where the person can still
change it. The program and the task are quoted by `MainViewModel.CommandLine` for that computer's
shell, the code *Start again* uses, which refuses an argument the shell would read as more than text;
the options follow as typed. The terminal then runs exactly as a typed *Command* (`terminal.run` with
`line`), which works on Windows.

So nothing new runs commands: a template is a filled-in *Command*. *Start again* records it through
`RememberPrograms` like any agent, and resumes it when design 32's row allows.

### 4.3 How the task reaches the agent

The task goes **on the command line, through the agent's starting-prompt argument** from design 32's
table: a lone word for Claude, a positional for Codex, `-i` for Gemini and Copilot, `--prompt` for
OpenCode. Each starts the agent interactively with the task as its first message, so nothing is typed
into its prompt.

When the task or a saved template's instructions cannot go on a command line (several lines, a
character the shell refuses, too long for Windows' 8,191-character limit), Peguwire writes them to
`.peguwire/task-<date>-<time>.md` in the folder through the core's `file.write` (owner, 2026-12-12: yes),
and the task argument becomes "Read .peguwire/task-<date>-<time>.md and do what it says." The
confirmation shows the file's text and the line. This mirrors *Start fresh*'s handoff in the same
folder; the file holds only the person's own words, and Peguwire never reads it back.

An agent whose starting-prompt argument is not known yet can still be started: its task box is
disabled with the reason.

### 4.4 Remembered choices

Per device, *New terminal* remembers the last agent, options and folder used for each computer, so the
second start of "Claude in shop-api" is two taps. That memory is the device's settings, not shared.

### 4.5 Saved templates, every computer (second step)

The person's own presets: a name, a description, the agent, options and standing instructions. **No
folder and no computer**: a saved template is reused like a built-in one.

- **Where:** core document `peguwire.templates` (name frozen once published), lenient per field,
  unknown fields kept. A core keeps its documents in `docs.json` in its state folder on its computer
  (`%LOCALAPPDATA%\herdr-core\<session>\` on Windows, `~/.local/state/herdr-core/<session>/` on Linux), so
  each computer holds a copy.
- **Kept in step:** saving or deleting writes to every connected computer's core; connecting to a
  computer adds what it lacks; where two copies differ, the newer one wins (each template carries its
  `updated` time and an id); a deletion leaves a marker so an older copy does not bring it back. What
  a device shows is the merged list from every connected computer, so a phone sees them all.
- **Trust:** any client of a core can write its documents, as it can the layout. A saved template's
  options are therefore not the person's own words: they go through `CommandLine` like the program,
  and nothing runs before the person sees the line and presses *Start*.
- **Editing:** the existing editor (`TemplateEditorViewModel`), moved from Herdr Core's files to the
  document, with *Agent* in place of a free command. **+** and the pencil stay in *New terminal*.

### 4.6 Herdr Core's templates

Dropped (owner, 2026-12-12): the hidden *Template* choice, `TemplatesOffered`, `CoreTemplateFiles` and
`TemplateFolder` go once saved templates replace them; `TemplateDocument`'s parsing may stay only if an
import of existing Herdr Core templates is wanted.

## 5. Risks, riskiest first

1. **The task on the command line.** Each agent must start interactively with its task as the first
   message, not run it once and exit (Codex's `exec`, Gemini's `-p`, Qwen's positional are one-shot).
   **Proved live on 2026-12-12** (§5.1 below).

### 5.1 Spike results (2026-12-12)

Each agent was started in a new folder with a one-line task ("Reply only with the word PONG.") and with
a task file (`.peguwire/task-1.md`, asking for a word that appears nowhere else, read through "Read
.peguwire/task-1.md and do what it says."). Linux: the test machine, through Herdr Core with argv.
Windows: this PC, a scratch core, through `pwsh -Command` with the line quoted as `CommandLine` quotes
for PowerShell.

| Agent | Argument | Linux task / file | Windows task / file | After the task |
|---|---|---|---|---|
| Claude Code | lone word | (not signed in there) | yes / yes | stays open |
| Codex 0.172.0 | positional | yes / yes | (not installed) | stays open |
| Gemini 0.73.0 | `-i` | yes / yes | (not installed) | stays open |
| Copilot 1.0.124 | `-i` | yes / yes | yes / yes | stays open |
| OpenCode 1.19.6 | `--prompt` | yes / yes | (not installed) | stays open |

Every agent read the task file without asking for permission. What the spike found:

- **A new folder asks for trust first.** Claude and Copilot ask whether to trust the folder before the task runs; the task waits and runs once the person
  answers. Claude reports that question as *needs action*; **Copilot reports it as idle**, so the
  dialog should say, for a folder the agent may not know, that it may ask to trust it first.
- **Claude's trust menu may highlight "No, exit".** In this folder it did, so an Enter quit Claude. This
  is why Peguwire never presses a key in an agent's prompt: the person answers it.
- **Gemini's free tier refuses two sessions at once** (a per-minute limit); the second start failed
  its first request and worked alone. Not a template problem.
- Windows' remaining agents (Codex, Gemini, OpenCode) are not installed on this PC; their arguments
  are the same program on both systems, so only the shell quoting differs, which `CommandLine` owns.
2. **Quoting on Windows.** `CommandLine` refuses `"`, `%` and `!` for cmd, so many ordinary tasks fall
   to the task file. Measure how often on real tasks; the file path must then be smooth.
3. **Keeping saved templates in step.** Computers that are rarely connected together, a clock that is
   wrong on one of them, and deletions. Built only after built-ins prove the shape.
4. **Older viewers** ignore a document they do not know; nothing to migrate.

## 6. Decisions

| # | Question | Answer |
|---|---|---|
| 1 | Where saved templates live | A core document on every computer, kept in step (owner: "every computer"; storage as recommended) |
| 2 | May Peguwire write a task file into `.peguwire/`? | Yes (owner, 2026-12-12) |
| 3 | Per computer or every computer | Every computer: a template is reused, the folder and options given at start (owner, 2026-12-12) |
| 4 | Herdr Core's *Template* choice | Dropped (owner, 2026-12-12) |

## 7. Build order

1. Spike (§5.1): each of the five adapter agents started with a task through its argument, on both
   systems; and the task file for a multi-line task.
2. `AgentSessions` starting-prompt column (design 32 §3), with tests per agent.
3. *Agent* in *New terminal*: the list from the table and the computer's found agents, options, task,
   the line shown, the task file; remembered choices; view test.
4. Saved templates: `TemplatesDocument` (parse, lenient, `Extra`), keeping copies in step across
   computers, the editor on it; Herdr Core's template code removed.
5. Guide 02 and 03, built.md, release notes.

## 8. As built (2026-12-12)

- **Agent in New terminal** (§4.1–4.4): `NewTerminal/AgentStart.cs` plans the line; `MainViewModel`
  finds the computer's agents and system (`FindAgentsAsync`, as Settings › Agents finds them) and writes
  the task file through the core before `terminal.run`. A computer that does not say its system shows
  why nothing can start (`AgentNoAnswer`); this computer's own is known without asking.
- **Saved templates** (§4.5): `Templates/SavedTemplates.cs` (the document and its merge),
  `SavedTemplatesStore.cs` (one copy per computer, and `SavedTemplatesSync` over them). Building it
  found two things the merge must hold: an unknown field held differently by two copies must also
  resolve the same whichever copy is which (else two computers rewrite each other forever), and a save
  must be dated once and merged into every copy, not dated per copy.
- **Removed** (§4.6): the *Template* choice, `TemplatesOffered`, `CoreTemplateFiles`, `TemplateFolder`,
  `TemplateDocument` and the template methods of `ITerminalActions`. No import of Herdr Core templates.
- **Proved live on this PC:** Copilot started through cmd with `.peguwire/task-….md` holding `%` and `;`
  (it asked to trust the folder first, then answered the task's word); saved templates across two
  scratch cores: saved with one alone, copied to the other when both connected, deleted while one was
  away, and the deletion won when it came back.
- **The dialog driven on Linux** (test machine, scratch core, a build of this tree, 2026-12-12): Agent ›
  Grok Build with the task `Don't run anything; reply only with OSPREY, not $HOME.` showed and ran
  `grok 'Don'\''t run anything; …'`, and Grok got it word for word; reopening remembered agent and
  folder; *+* saved a template to `peguwire.templates` (Kimi Code was refused instructions); starting
  from it wrote the task file (instructions, blank line, task) and Grok answered it. Found: *+* started a
  new template on Claude Code whatever was chosen; it now starts from the dialog's agent and options.
- **The dialog driven on Windows** (this PC, scratch core, the debug build, in Portuguese, through UI
  Automation, 2026-12-12): Agente › Claude Code with the task `Reply only with "HERON" & nothing else,
  not %PATH%.` showed `claude "Lê .peguwire/task-….md e faz o que diz."` and why; *Iniciar* wrote the
  file byte for byte and the core ran `cmd.exe /d /s /c` with that line in the chosen folder. Claude
  then asked to trust the folder; that was not answered (it would leave a trust entry behind). A second
  run with Copilot CLI: *+* opened on Copilot with the dialog's options (the fix above, seen live); the
  saved template *Heron check* put its instructions and the task (`&`, `100%`, `%USERNAME%`) into the
  task file, Copilot was told "1. Yes" (this session only) to the folder, read the file and answered
  "Heron".

### 8.1 Starting task, the other agents (Linux test machine, 2026-12-12)

Each started on a scratch core in a new folder, as `sh -c '<line>'` (what the core runs for a line), with
"Reply only with the word PONG.". *Proved* means it answered and stayed open; those get `PromptChecked`.

| Agent | Line | Result |
|---|---|---|
| Kilo | `kilo --prompt '…'` | proved |
| Droid | `droid '…'` | proved |
| Grok Build | `grok '…'` | proved |
| Mistral Vibe | `vibe '…'` | proved |
| Cursor CLI | `cursor-agent '…'` | proved; asks to trust a new folder first, and keeps the task |
| Kiro CLI | `kiro-cli chat '…'` | proved; asks to trust a new folder first, and keeps the task |
| Pi | `pi '…'` | proved |
| Qwen Code | `qwen -i '…'` | proved |
| OpenHands | `openhands -t '…'` | the task arrived as its first message and it stayed open; its model login failed on that machine, so no answer was seen |
| Antigravity | `agy -i '…'` | proved on the free Gemini key (`--settings '{"modelProvider":"gemini"}' --model gemini-3.8-flash-low`, as design 32 runs it), in a trusted folder and in a new one, where it asks to trust it first and keeps the task. On the test machine's Google sign-in it starts with an empty prompt: that account is refused (403 "Verify your account to continue"), not the flag. A positional prompt is refused (`unexpected argument`) |
| Kimi Code, Reasonix, Goose | — | no interactive opening prompt (`-p` and `run` are one-shot) |
| Junie | `junie '…'` | one-shot by its own help (non-interactive mode); not given a task |
| Hermes, Cline | — | a prompt runs them non-interactively; not given a task |

Fifteen agents now take a task. The trust answers given in the test were removed afterwards
(Cursor's and Kiro's records for the scratch folders, Antigravity's trusted-folder entry).
