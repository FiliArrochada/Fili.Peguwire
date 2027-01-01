# Design patterns: the map

**Status:** review pass of 2026-12-23 (D100): filled from the code as it stands. The `in place` rows
describe what is there. The `proposed` and `to fix` rows are listed in [plan.md](../plan.md) *Design
patterns*, and the owner picks which are built. Each one is built as a change of its own: behaviour
stays the same, the tests are green before and after, and a new test fails when the pattern's seam
is removed.

Every feature in [built.md](../built.md) is here, named as built.md names it. A row gives the
feature, the force that asks for structure, the pattern (or "none", with why), the types, and a
status. Catalogue names follow refactoring.guru (GoF) and the usual architectural names.

## Herdr Core and the connection

| Feature | Force | Pattern | Where (types) | Status |
|---|---|---|---|---|
| Connecting to Herdr Core | a remote process that stops, restarts and drops; the app must not hammer it (ADR-0011) | State (connection states) + Retry with a bounded first try, then on request | `HerdrNet`'s supervisor, `ConnectionViewModel` (`ActionIcon` follows the state), `MachineFactory.FirstAttempts`, `CarrierWatch`, `ResumeReconnect` | in place |
| Starting a core's command line | an environment that must not leak into terminals (ADR-0016) | none: one record passed in (`ICommandEnvironment`) | `ICommandEnvironment`, `MachineFactory.AskThrough` | n/a |

## Terminals, panes and workspaces

| Feature | Force | Pattern | Where (types) | Status |
|---|---|---|---|---|
| Terminal list and states | mirror changes arrive off the UI thread, many at once | Observer, with a dirty flag synced once per UI turn | `TerminalListViewModel`, `TerminalItemViewModel`, `IUiDispatcher` | in place |
| State shown from what a program reported | one rule set, read by every view | none: pure functions (`TerminalDisplayRules`) | `TerminalDisplayRules` | n/a |
| Panes: showing and typing into a terminal | the view differs per head; input from several sources must stay in order | Bridge (`ITerminalView` over the control) + an ordered queue per source (ADR-0005) | `ITerminalView`, `TerminalSession`, `DevolutionsTerminalView` | in place |
| Workspaces and split layouts | shared state in a core several windows and agents edit | Repository over a core document, with pure edits re-applied on conflict (optimistic concurrency); Composite for the split tree | `CoreDocumentStore<T>`, `WorkspaceStore.UpdateAsync`, `WorkspaceDocument`, `SplitLayout` (`Tree.Leaves()`) | in place |
| Placing a terminal | where it goes depends on the layout only | none: a pure planner | `LayoutPlanner.Place` | n/a |
| Terminal tabs in a pane | a stack beside each pane | none: a parallel array in the same document (ADR-0020) | `WorkspaceDocument` `stacks` | n/a |
| Names, pin, keep, read and unread | small per-terminal facts | none: fields in the layout document and labels | `WorkspaceDocument` `names`, `SeenTracker` | n/a |
| End, remove, Start again | programs may only end behind a confirmed action (ADR-0009) | Facade over the dangerous calls, one gate in front | `ITerminalActions`, `TerminalLifecycle.EndConfirmedAsync`/`RemoveConfirmedAsync`, `RemovalWatch` | in place |
| New terminal and templates | a line shown before it runs; templates merged across computers | none for the dialog (a view model); the merge is a convergent merge per id (CRDT-like) | `NewTerminalViewModel`, `AgentStart.Plan`, `SavedTemplatesDocument.Merge` | in place |
| Palette, shortcuts, copy and paste | the same action reached from a chord, a palette entry and a menu | Command (a named action table, rebindable) | `ChordMap`, `MainViewModel.ChordAction`, `CommandPaletteViewModel`, `MenuEntry` | in place |
| The main window's state | every feature above ended up in one type | a Facade composing view models of its own (P1): Machines pane, sidebar tree, notices, status bar, proposals; the panes and slots stay (2,249 lines, plus four partial files, on 2026-12-24) | `MainViewModel` (+ `.Chords`, `.Notified`, `.Proposals`, `.RowMenu`), `MachinesPaneViewModel`, `SidebarTreeViewModel`, `NoticesViewModel`, `StatusBarViewModel`, `ProposalDesk` | in place |
| The main view's code-behind | drag, chords, dialogs and tree handling in one file | behaviours that listen to their own controls, made once by the view (P3): the sidebar's edge, the dividers, the tree's rows, the folds; dialogs, the palette and chords stay in the view | `MainView.axaml.cs`, `TerminalDrag`, `SidebarGripDrag`, `DividerDrag`, `SidebarTreeRows`, `SidebarFolds` | in place |

## Look, accessibility and input

| Feature | Force | Pattern | Where (types) | Status |
|---|---|---|---|---|
| Themes and tokens | one set of sizes and colours, checked by a test | none: resource dictionaries | `Themes/Tokens.axaml`, `TokenTests` | n/a |
| Identity colours | one palette for workspaces and computers | none: a lookup | `IdentityPalette`, `MachineBadge.Accents` | n/a |
| State pictures and motion | many icons on one clock | Flyweight (one shared art per state) + Observer (one motion clock) | `StateArt`, `PixelIcon`, `PixelMotion`, `IPixelStepper` | in place |
| Screen readers, keyboard and focus | every icon button named | none: a rule and a test (`IconTests`) | `AutomationProperties.Name` | n/a |
| Narrow screens and touch | two layouts from one view model | none: classes on the view (`compact`, `touch`) | `MainView`, `MainViewModel.OnePane` | n/a |
| Dialogs and notices | a window on the desktop, an overlay on a phone; chords and failures around each | Strategy (`WindowDialogHost`, `OverlayDialogHost`) + Decorator (`ChordDialogHost`, `ReportingDialogHost`) | `IDialogHost` and its four classes | in place |
| The status bar's counts and the app icon's badge | numbers and words of every terminal shown, the badge redrawn as they change | a view model of its own, composed by the window (P1, step 4); Observer for the badge | `StatusBarViewModel`, `MainViewModel.StatusBar`, `MainWindow.ShowBadge` | in place |
| The notice and recent messages | one message at a time, an error kept until dismissed, the last ten kept, at most one action (*Show both*, *Show*) | a view model of its own, composed by the window (P1, step 3); the action a Command object (`NoticeAction`: its words and a delegate), as the notice cannot know what showing means | `NoticesViewModel`, `MainViewModel.Notices` | in place |
| One-time tips, Get started | shown once, remembered in settings | none | `Tips`, `GetStarted` | n/a |
| Four languages | one contract, four classes, switchable live | Strategy per language + Observer for the live switch | `IMessages`, `ITranslations`, `Localizer` (`INotifyPropertyChanged`) | in place |

## Several computers and pairing

| Feature | Force | Pattern | Where (types) | Status |
|---|---|---|---|---|
| Every computer in one window | one `Machine` per saved connection, made the same way | Factory + Registry | `MachineFactory`, `MachineRegistry` | in place |
| The sidebar's tree | one computer, a node per computer, or one list; computers away leave it | a view model of its own, composed by the window (P1, step 2); Composite for the rows | `SidebarTreeViewModel`, `ComputerNodeViewModel`, `WorkspaceTreeViewModel`, `MainViewModel.Sidebar` | in place |
| Machines a core added | the primary's list and the away computers shown once | Observer (`CoresChanged`), a filtered projection in a view model of its own, composed by the window (P1, step 1) | `IMachineSource`, `CoreMachineSource`, `MachinesPaneViewModel`, `MainViewModel.MachinesPane` | in place |
| A line per computer or machine | the sidebar shows two kinds the same way | none: a shared interface | `IComputerLine` (`ComputerRowViewModel`, `MachineItemViewModel`) | n/a |
| Saved connections, ssh asking through the app | ssh asks; the answer must not be kept | none: an askpass helper process | `SshAskpass`, `SshQuestions` | n/a |
| Pairing: four ways in | one shape, several transports, added over time (ADR-0019) | Strategy + Registry by code kind; Ports and Adapters (one project per way in) | `IPairingMethod` (Ssh, Web, Relay, Rdp), `IPairingTransport`, `PairingLink` | in place |
| A link's carrier | logging, late creation, open-watching and unpair handling around a stream | Decorator (`LoggedCarrier`, `OpenWatch`) + Virtual Proxy (`DeferredCarrier`); role interfaces for optional abilities | `IHerdrTransport`, `IWrappedCarrier`, `IRefusingCarrier`, `IUnpairingCarrier`, `IDialNotes` | in place |
| Secrets on each device | DPAPI, secret-tool, Keystore, Keychain, the page | Strategy (Bridge across heads) | `ISecretStore` and its five classes | in place |
| Cores over SSH unelevated; Herdr Core through Peguwire (`bridge`) | a narrow OS task | none: a helper program | `Unelevated`, `BridgeCommand`, `StreamBridge` | n/a |

## Agents

| Feature | Force | Pattern | Where (types) | Status |
|---|---|---|---|---|
| The `peguwire report` reporter | one record from many agents' different hooks | Adapter per agent, chosen from a list (Strategy + Registry) | `IAgentAdapter` (`ClaudeAdapter`, `CopilotAdapter`, `CodexAdapter`, `GeminiAdapter`, `OpenCodeAdapter`, `HookAgentAdapter`), `Reporter.Adapters` | in place |
| Where the reporter writes | the core, a file, a test | Strategy (sinks) | `IRecordStore`, `ILabelSink`, `IStatusOut`, `IHistorySink` | in place |
| Knowing an agent across the app | each new agent is spelt by name in about 20 files: setup plans, resume table, session ids, stats, compare, programs, Start fresh | Registry of descriptors (`AgentKind`, P2): the resume table, id shapes, counts and colours read it (step 1); setup has one `SetupKind` per agent by the same name (step 2); the reporter's adapters, a list the agents library cannot reach, are held to the same names by a test (step 3) | `AgentKinds`, `AgentSessions`, `SessionIds`, `AgentStats`, `CompareViewModel`, `SetupKinds`, `Reporter.Adapters` (`AgentKindsTests`), `AgentSkill.Agents` (`AgentTeachingTests`) | in place |
| Set up reporting | insert-only edits, shown and confirmed first | Command (a plan applied and removed byte for byte) | `SetupPlan`, `AgentSetupService`, `TextDiff` | in place |
| Context, tokens, cost and usage limits | numbers read from one record | none: a view model over the record | `AgentReport`, `UsagePace` | n/a |
| Alerts and system notifications | a change seen in one place, told in the window or by the system | Observer + Strategy for the system's notifier | `AgentAlertWatch`, `AlertDesk`, `ISystemNotifications` (Windows, Linux, Android) | in place |
| Start fresh with a handoff | a plan shown word for word, then typed | Command (a plan confirmed, then run) | `StartFresh.Plan`, `ShellCommand.CommandLine` | in place |
| Started by, session history | read-only facts | none: a copy keyed by agent, session and start | `TerminalLineage`, `HistoryArchive` | n/a |
| May be stuck, advice log, shared working tree | watches that each look at the same reports | Observer (one watch each) | `StuckWatch`, `AdviceWatch`, `AdviceLog`, `SharedTrees` | in place |
| Agents arrange the layout (`peguwire` verbs) | the app and the command must make the same edits | Command (verbs) over pure edits shared in one library | `LayoutVerbs`, `ILayoutCore`, `Fili.Peguwire.Layout` | in place |
| `peguwire mcp` | the same verbs as MCP tools | Adapter (MCP over the verbs) | `McpLayout` | in place |
| Mail and asks between agents | messages kept in a core, read once | Repository over a core document | `MailDocument`, `MailStore`, `AsksDocument`, `AsksStore` | in place |
| Waiting for mail (`inbox --wait`) | wake an idle agent without polling, across lost connections | Observer (the core's events) with retry and backoff around it | `LayoutVerbs.InboxWaitAsync`, `ILayoutChanges`, `LayoutRun.WaitAcrossLossesAsync` | in place |
| The board (design 38) | each agent's task and the lead's state kept in a core, outliving a compaction | Repository over a core document; Command over pure edits (verbs, MCP Adapter); Observer for the page and the wait | `BoardDocument`, `LayoutVerbs.Board`, `McpLayout`, `BoardStore`, `BoardViewModel` | in place |
| Leases on shared resources (design 39) | agents sharing one-at-a-time things agree without a relay, a dead holder's run may outlive it | Repository over a core document; Command over pure edits (verbs, MCP Adapter); Observer for `take --wait` and the page; free memory behind a port (a `Func<double?>` the verbs take, `FreeMemory` by default) | `LeasesDocument`, `LayoutVerbs.Lease`, `FreeMemory`, `LeasesStore` | in place |
| The person's questions (design 39) | a choice the person makes in the app reaches the asking agent, and a forged one must not pass as theirs | Repository (asks gain a question); Command (the app's answer: one mail, then the ask cleared); the asking terminal's own record checks an answer (behind a port, `IAskedQuestions`, files beside the reporter's records) | `Ask`, `LayoutVerbs.Ask`, `AskedQuestions`, `MailStore.AnswerAsync`, `AskNotice` | in place |
| Teach agents Peguwire | one file written whole, removed only while unchanged | none: a hash check | `AgentTeaching`, `AgentSkill` | n/a |
| Peguwire's tools in an agent's MCP settings (D104) | an insertion into a file the agent rewrites whole, removed byte for byte | Command, as *Set up reporting* (the same plan, undo and record), its text in the agent's own format | `AgentMcp`, `SetupPlans.Mcp`, `SetupKind.Mcp` | in place |
| Agent comparisons | a table of numbers | none: a view model | `CompareViewModel` | n/a |

## The companion

| Feature | Force | Pattern | Where (types) | Status |
|---|---|---|---|---|
| Brains | several engines (Claude Code, Copilot, a model endpoint, local, scripted, BR5) behind one turn | Strategy, with Adapters around the agent brains | `IBrain`, `ClaudeCodeBrainAdapter`, `CopilotBrainAdapter`, `ModelBrain`, `LocalBrain`, `ScriptedBrain`, `Br5Brain` | in place |
| The companion's tools | a fixed allow-list every brain is checked against (D14) | Registry (a closed catalogue) + Proxy (checks between brain and tools) | `ToolCatalog`, `ICompanionTools`, `IToolCheckGate`, `OfferedToolsCheck` | in place |
| Consent and proposals | nothing happens without the person, re-checked live | Proxy / gate | `ConsentGate`, `AnswerCheck`, `PathConsent`, `IReleaseGate` | in place |
| Proposals in the window's dialogs | a start in New terminal, an answer beside its pane; the window lends opening and focus | a coordinator of its own, composed by the window (P1, step 5) | `ProposalDesk`, `MainViewModel.Proposals` | in place |
| Turns and memory | one conversation, stored per device | none: a coordinator over the store | `CompanionTurns`, `CompanionStore`, `IStoreMedium` (`FolderMedium`, `KeyValueMedium`: Strategy) | in place |
| The companion panel | one view model over all of it | a Facade composing view models of its own (P4): notes, BR6's model, the voice downloads, the model server, the keyed provider; the conversation, consent and briefing stay (802 lines, on 2026-12-24) | `CompanionViewModel`, `CompanionNotesViewModel`, `LocalModelViewModel`, `VoiceDownloadViewModel`, `ModelServerViewModel`, `KeyedProviderViewModel` | in place |
| The companion's voice | speech in and out differ per OS | Strategy per platform | `ISpeechIn`, `ISpeechOut`, `ISpeechModel`, `WhisperSpeechIn`, `IMicrophone` | in place |

## The Pasture

| Feature | Force | Pattern | Where (types) | Status |
|---|---|---|---|---|
| The Pasture view, sheep and the flock | one sheep per agent, kept in a core document | Repository over a core document; reconciled from the terminals | `FlockDocument`, `FlockStore`, `PastureViewModel` | in place |
| The work on a farm (design 40) | the board's queue drawn beside the flock, checked without Avalonia | a pure read model over the board document (no new pattern) | `PastureWork`, `ValleyFarm.Work`, `ValleyCutawayView.WorkField` | in place |
| Looks and the bleat | looks from palette swaps, sound per head | Flyweight (shared sheets, dyed); Strategy for sound | `PastureDyes`, `PastureSprites`, `IPastureSound` | in place |
| Art | CC0 sheets, catalogued | none | `PastureSprites`, `ASSET_CREDITS.md` | n/a |

## Platforms, settings, updates and releases

| Feature | Force | Pattern | Where (types) | Status |
|---|---|---|---|---|
| Platforms (desktop, Android, iOS, page) | one app, four heads with their own services | Ports and Adapters, wired by DI (`AddPeguwire` with stand-ins) | `IUiDispatcher`, `IWindowLauncher`, `IAppVisibility`, `ISoftKeyboard`, `ILocalProcesses`, `IAppBadge` | in place |
| Settings | several windows share one file; the page stores elsewhere | Strategy for the medium; re-read before write | `SettingsStore`, `ISettingsMedium` (`FileSettingsMedium`, `SiteStorageMedium`) | in place |
| Self-update | Velopack, APK, store, page, none | Strategy, with a Null Object | `IUpdateClient` (`VelopackUpdateClient`, `ApkUpdateClient`, `StoreUpdateClient`, `PageUpdateClient`, `NoUpdateClient`) | in place |
| The log, *Copy diagnostics*, command line | plain | none | `AppLog`, `Program` | n/a |
| Packaging and releases | build scripts | none: one script per job | `build/*.cs` | n/a |

## Rows to build or fix

In order of benefit; each is in plan.md. The owner chose to build each (D101).

- **P1 `MainViewModel` is a god class (done, 2026-12-24).** About 2,400 lines plus four partial files hold the
  sidebar tree, the Machines pane, panes and slots, chords, notices, proposals and the row menu.
  Most bugs this month landed here (D99 and the pane shown twice). Proposal: take out one feature at
  a time into its own view model, which `MainViewModel` composes (a Facade over children). The first
  is the sidebar's computers and Machines pane (`SyncTree`, `PaneMachines`, `AwayComputers`), the
  part that changed most. No new pattern: plain extraction behind the existing tests.
  Built in steps (D101). Step 1 (2026-12-23): the Machines pane is `MachinesPaneViewModel`
  (`MachinesPaneTests`). Step 2 (2026-12-23): the sidebar tree is `SidebarTreeViewModel` (its nodes,
  the one-list look, the computers it hands to the Machines pane; tests in `SeveralComputersTests`).
  `MainViewModel` keeps the rows' names, mail and asks, and what is selected. Step 3 (2026-12-23):
  the notice and recent messages are `NoticesViewModel` (`NoticesViewModelTests`); `MainViewModel`
  keeps `ShowNotice`/`ShowError`, which hand on to it, and opening *Recent messages*, which needs the view.
  Step 4 (2026-12-24): the status bar's counts are `StatusBarViewModel` (`StatusBarViewModelTests`, and a
  view test that the badge follows them); the palette's hint and the window title stay, set by the chords
  and the title. The row menu stays a partial file: it calls some twenty of the window's own actions and
  holds no state, so taking it out would only add an interface. Step 5 (2026-12-24): the companion's
  proposals are `ProposalDesk` (tests in `MainViewModelProposalTests`); `MainViewModel` keeps the
  `Companion` panel, `UseProposals`, which hands on to it, and focusing the pane that shows a terminal.
  P1 ends there (2026-12-24). The panes and slots stay: `SyncSlots` reads and writes the window's
  focused pane, workspace and tab, the layout store, attaching and one-pane mode, and `Slots` is read in
  about twenty places, so taking them out would move the window's own state behind a wide interface. The
  divider held while dragged is some thirty lines, tested where it is.
- **P2 Agents known by name in about 20 files (done, 2026-12-24).** Adding an agent means finding every
  switch (AGENTS.md: "find an existing one, e.g. `OpenCode`"). Proposal: one `AgentKind` descriptor
  per agent in `Fili.Peguwire.Agents` (name, resume form, session id rule, programs, setup plan
  factory), and a Registry the switches read. The force is real: 21 agents resume today (design 32), and six more wait in it.
  Step 1 (2026-12-24): `AgentKind` and `AgentKinds.All` in `Fili.Peguwire.Agents`, one per agent with its
  command line, id shape, what its reporter counts and its comparison colour; `AgentSessions`,
  `SessionIds`, `AgentStats` and `CompareViewModel` read it (`AgentKindsTests`). Step 2 (2026-12-24):
  setup's seven switches on `SetupAgent` (folder, settings file, second file and its text, skill file,
  title, plan, programs) are one `SetupKind` row per agent in `AgentSetup/SetupKinds.cs`, in the app
  because a plan is the app's; a test holds its names to the `AgentKind`s', and `SetupKindsTests` pins
  every agent's folders, files and title as they were before the move. Step 3 (2026-12-24): the reporter's
  adapters stay a list in the command (an adapter is the command's code, which the agents library cannot
  reach), held to the kinds' names by `AgentKindsTests`; the skill's readers (`AgentSkill.Agents`, in the
  layout library, which stays reference-free) were already held to the setup rows with a skill file by
  `AgentTeachingTests`. The local brain's names stay as written: they are the words its fact check
  accepts beside what the terminals report, and taking every agent would loosen the check. P2 ends there.
- **P3 `MainView.axaml.cs` code-behind (done, 2026-12-24).** Drag-and-drop, chords and tree handling. Proposal:
  move each into an attached behaviour (`TerminalDrag` already is one in part). Lower risk, lower
  gain. Step 1 (2026-12-24): the sidebar's edge is `SidebarGripDrag`, which listens to its grip itself
  and is made once by the view; a view test drives it on controls of its own (no main view), beside the
  main view's. Step 2 (2026-12-24): the dividers are `DividerDrag`, over the layer of thumbs, reaching
  the layout through `IDividerTarget` (preview, cancel, store), so its view test records the calls on a
  bare layer. Step 3 (2026-12-24): the tree's handling is `SidebarTreeRows` (Esc, right presses, the
  menus a right click and the ⋮ open, row icons, open state) and `SidebarFolds` (the two headings' folds,
  saved only when the person changes one), each with a view test on bare controls. The code-behind went
  from 1,251 lines to 1,058. What stays is the view's own: dialogs and confirmations, the palette, the
  drawer and insets, and drawing a row's menu from `MainViewModel.RowMenu`. The chord handler stays: six lines that hand the key to `MainViewModel.ChordAction`.
- **P4 `CompanionViewModel` (done, 2026-12-24).** 1,185 lines. Same remedy as P1, once P1 has shown the shape.
  Step 1 (2026-12-24): the notes are `CompanionNotesViewModel` (draft, search, edit, delete, a copied
  line's mark), telling a store failure through the panel's one message line; the view binds
  `Notes.*`, and a view test clicks the rows' buttons, whose bindings are by name. Step 2 (2026-12-24):
  BR6's model is `LocalModelViewModel` (what it is, why a device cannot run it, download, cancel, removal
  refused while a turn runs), made only where the head can run BR6 and the settings block's own data
  context, so a device without it shows no block; it tells the panel when the model arrives or goes, and
  the panel offers its brains again. Step 3 (2026-12-24): getting the microphone's voice is
  `VoiceDownloadViewModel` (the offer, Peguwire's speech model with its progress, cancel and removal, the
  system's language), keeping the language offered; push to talk stays in the panel, since what it hears
  runs a turn, and makes the offer through it. Step 4 (2026-12-24): BR3's server is `ModelServerViewModel`
  and BR2's provider `KeyedProviderViewModel` (its key only in the secret store), each made only where
  the head offers it and its settings block's own data context; each holds its brain and tells the panel
  the brain made or removed, and the panel lists, chooses and declares it. The panel went from 1,185
  lines to 802. The conversation, the consent card, the briefing and the path's consent are the panel's
  own: they are what a turn reads and answers, so taking them out would only pass the turn back. P4 ends there.
