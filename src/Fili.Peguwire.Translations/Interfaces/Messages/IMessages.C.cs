namespace Fili.Peguwire.Translations.Interfaces;

public partial interface IMessages
{
    string Common_Cancel { get; }
    string Common_Save { get; }
    string Common_Browse { get; }
    string Common_Remove { get; }
    string Common_Default { get; }
    string Common_NextStart { get; }
    string Core_NotConnected { get; }
    string Common_NoFile { get; }
    string Common_Ok { get; }
    string Common_Close { get; }
    string Common_Done { get; }
    string Common_Back { get; }
    string Conn_NotHc { get; }
    string Conn_Retry { get; }
    string Conn_StartCore { get; }
    string Conn_Pair { get; }
    string Conn_NotConnected { get; }
    string Conn_NotPaired { get; }
    string Conn_NotPairedNote { get; }
    string Conn_NotPairedNoteBrowser { get; }
    string Conn_NextTry { get; }
    string Conn_NextTryAlone { get; }
    string Conn_Via { get; }
    string Conn_Because { get; }
    string Conn_NoReasonGiven { get; }
    string Conn_ConnectingTo { get; }
    string Conn_CannotReachVia { get; }
    string Conn_DisconnectedFrom { get; }
    string Conn_TurnedOff { get; }
    string Conn_TurnedOffNote { get; }
    string Conn_Connect { get; }
    string Conn_Disconnect { get; }
    string Conn_Lost { get; }
    string Conn_Connecting { get; }
    string Conn_NoAnswer { get; }
    string Conn_CmdKeyRefused { get; }
    string Conn_CmdKeyRefusedHint { get; }
    string Conn_CmdHostKey { get; }
    string Conn_CmdHostKeyHint { get; }
    string Conn_CmdNoHc { get; }
    string Conn_CmdNoHcHint { get; }
    string Conn_CmdNoHcPairedHint { get; }
    string Conn_CmdNoHelper { get; }
    string Conn_CmdNoHelperHint { get; }
    string Conn_CmdNoAnswer { get; }
    string Conn_CmdRefused { get; }
    string Conn_CmdNoRoute { get; }
    string Conn_CmdNoSuchName { get; }
    string Conn_CmdNoSuchNameHint { get; }
    string Conn_CmdEnded { get; }
    string Conn_CmdNoReply { get; }
    string Conn_CmdSaid { get; }
    string Conn_CannotReach { get; }
    string Conn_Reconnecting { get; }
    string Conn_ReconnectingNote { get; }
    string Conn_NotFound { get; }
    string Conn_NotFoundNote { get; }
    string Conn_Incompatible { get; }
    string Conn_IncompatibleNote { get; }
    string Conn_Stopped { get; }
    string Conn_StoppedNote { get; }
    string Conn_LockedOut { get; }
    string Conn_LockedOutNote { get; }
    string Conn_RestartHere { get; }
    string Chord_NotAShortcut { get; }
    string Chord_NeedsKey { get; }
    string Chord_NeedsModifierMac { get; }
    string Chord_NeedsModifier { get; }
    string Chord_FocusLeft { get; }
    string Chord_FocusRight { get; }
    string Chord_FocusUp { get; }
    string Chord_FocusDown { get; }
    string Chord_ClosePane { get; }
    string Chord_NextTab { get; }
    string Chord_PreviousTab { get; }
    string Chord_FocusSidebar { get; }
    string Compare_Title { get; }
    string Compare_Open { get; }
    string Compare_TabFresh { get; }
    string Compare_TabAgents { get; }
    string Compare_TabModels { get; }
    string Compare_TabProjects { get; }
    string Compare_Computer { get; }
    string Compare_AllComputers { get; }
    string Compare_Period { get; }
    string Compare_Days { get; }
    string Compare_AllTime { get; }
    string Compare_ColAgent { get; }
    string Compare_ColModel { get; }
    string Compare_ColProject { get; }
    string Compare_ColSessions { get; }
    string Compare_ColPairs { get; }
    string Compare_MTurns { get; }
    string Compare_MActive { get; }
    string Compare_MCtx { get; }
    string Compare_MCompactions { get; }
    string Compare_MLimits { get; }
    string Compare_MCost { get; }
    string Compare_MPremium { get; }
    string Compare_MBefore { get; }
    string Compare_MAfter { get; }
    string Compare_MFreshTurns { get; }
    string Compare_MFirstRequest { get; }
    string Compare_NTurns { get; }
    string Compare_NActive { get; }
    string Compare_NCtx { get; }
    string Compare_NCompactions { get; }
    string Compare_NLimits { get; }
    string Compare_NCost { get; }
    string Compare_NPremium { get; }
    string Compare_NBefore { get; }
    string Compare_NAfter { get; }
    string Compare_NFreshTurns { get; }
    string Compare_NFirstRequest { get; }
    string Compare_TooFew { get; }
    string Compare_NotReported { get; }
    string Compare_CellTip { get; }
    string Compare_TooFewTip { get; }
    string Compare_Mixed { get; }
    string Compare_ProjectNumber { get; }
    string Compare_Rename { get; }
    string Compare_RenameTitle { get; }
    string Compare_Empty { get; }
    string Compare_FreshCount { get; }
    string Compare_Note { get; }
    string Compare_Seconds { get; }
    string Compare_CostPerTurn { get; }
    string Compare_TabAdvice { get; }
    string Compare_ColAdvice { get; }
    string Compare_ColActed { get; }
    string Compare_ColShown { get; }
    string Compare_NShown { get; }
    string Compare_Acted { get; }
    string Compare_NotActed { get; }
    string Compare_AdviceFresh { get; }
    string Compare_AdviceStuck { get; }
    string Compare_AdviceSharedTree { get; }
    string Compare_MShowed { get; }
    string Compare_NShowed { get; }
    string Compare_MTurnsAfter { get; }
    string Compare_NTurnsAfter { get; }
    string Compare_MCostAfter { get; }
    string Compare_NCostAfter { get; }
    string Compare_MCompactionsAfter { get; }
    string Compare_NCompactionsAfter { get; }
    string Compare_AdviceNote { get; }
    string Compare_StuckSoon { get; }
    string Compare_AdviceEmpty { get; }
    string Compare_CellTipShown { get; }
    string Compare_TooFewTipShown { get; }
    /// <summary>New terminal opened from a companion's plan: {0} the agent code picked.</summary>
    string Companion_ProposedStart { get; }
    string Companion_TaskLabel { get; }
    /// <summary>The plan behind New terminal expired or was used; the next Start is the person's own.</summary>
    string Companion_ProposalGone { get; }
    /// <summary>The answer dialog's title: {0} the terminal's name.</summary>
    string Companion_AnswerTitle { get; }
    /// <summary>{0} the terminal's name, {1} the agent its record names.</summary>
    string Companion_AnswerLead { get; }
    string Companion_AnswerShown { get; }
    string Companion_AnswerUnconfirmed { get; }
    string Companion_AnswerGo { get; }
    string Companion_AnswerGone { get; }
    string Companion_AnswerMoved { get; }
    string Companion_AnswerNotWaiting { get; }
    string Companion_AnswerChanged { get; }
    string Companion_AnswerNoAgent { get; }
    string Companion_AnswerExpired { get; }
    string Companion_AnswerNotShown { get; }
    /// <summary>BR5's questions, as buttons.</summary>
    string Companion_AskNeedsMe { get; }
    string Companion_AskFinished { get; }
    string Companion_AskAdvice { get; }
    string Companion_AskUsage { get; }
    string Companion_AskBriefing { get; }
    /// <summary>BR5's answer to words that are not one of its buttons (buttons only, D67): followed by its questions.</summary>
    string Companion_Br5Intro { get; }
    /// <summary>Where the text box would be while BR5 is the brain: it takes no typed words, only its buttons.</summary>
    string Companion_ButtonsOnly { get; }
    string Companion_NobodyWaits { get; }
    string Companion_AsksLink { get; }
    /// <summary>{0} the terminal's name, {1} whole minutes waiting.</summary>
    string Companion_Waits { get; }
    string Companion_NothingFinished { get; }
    /// <summary>{0} the agent, {1} the time.</summary>
    string Companion_Finished { get; }
    /// <summary>{0} the terminal's name, {1} how it ended.</summary>
    string Companion_Ended { get; }
    string Companion_NoAdvice { get; }
    /// <summary>{0} the terminal's name, {1} the advice.</summary>
    string Companion_AdviceFor { get; }
    string Companion_NoUsage { get; }
    /// <summary>{0} the agent, {1} the window (5h, 7d), {2} the time.</summary>
    string Companion_UsageReset { get; }
    /// <summary>{0} the agent, {1} the window (5h, 7d), {2} the time.</summary>
    string Companion_UsageFull { get; }
    string Companion_BriefingEmpty { get; }
    /// <summary>A terminal the person named nothing: {0} its number.</summary>
    string Companion_TerminalN { get; }
    /// <summary>The companion panel's title and its button's name.</summary>
    string Companion_Title { get; }
    string Companion_Close { get; }
    /// <summary>The stop (FR-17): ends the turn and withdraws suggestions.</summary>
    string Companion_Stop { get; }
    string Companion_Stopped { get; }
    string Companion_Ask { get; }
    string Companion_AskLabel { get; }
    string Companion_Busy { get; }
    string Companion_Thinking { get; }
    /// <summary>Who said a line of the conversation.</summary>
    string Companion_You { get; }
    string Companion_Br5Name { get; }
    string Companion_ClaudeName { get; }
    string Companion_Br5Instead { get; }
    /// <summary>{0} the brain's name.</summary>
    string Companion_FailMissing { get; }
    /// <summary>{0} the brain's name.</summary>
    string Companion_FailNotSelfTested { get; }
    /// <summary>{0} the destination.</summary>
    string Companion_FailPathOff { get; }
    /// <summary>{0} the brain's name.</summary>
    string Companion_FailError { get; }
    /// <summary>{0} the brain's name; the provider gave no reset.</summary>
    string Companion_FailQuota { get; }
    /// <summary>{0} the brain's name, {1} when the provider said it resets (a time, or a date and time).</summary>
    string Companion_FailQuotaUntil { get; }
    /// <summary>{0} the brain's name.</summary>
    string Companion_FailContained { get; }
    /// <summary>{0} the brain's name.</summary>
    string Companion_FailStart { get; }
    /// <summary>{0} the brain's name.</summary>
    string Companion_FailTimedOut { get; }
    string Companion_FailStopped { get; }
    /// <summary>{0} input tokens, {1} output tokens, {2} the cost.</summary>
    string Companion_Usage { get; }
    string Companion_UsageNone { get; }
    string Companion_Unknown { get; }
    string Companion_Questions { get; }
    string Companion_Badge { get; }
    string Companion_Notes { get; }
    string Companion_NoteText { get; }
    string Companion_NoteSave { get; }
    string Companion_NoteEdit { get; }
    string Companion_NoteDelete { get; }
    string Companion_NoteSearch { get; }
    string Companion_NoteFromConversation { get; }
    string Companion_CopyToNote { get; }
    /// <summary>{0} the destination.</summary>
    string Companion_CardTitle { get; }
    /// <summary>{0} the destination.</summary>
    string Companion_CardNotes { get; }
    /// <summary>{0} the destination.</summary>
    string Companion_CardHistory { get; }
    string Companion_CardFresh { get; }
    string Companion_CardShare { get; }
    string Companion_CardRefuse { get; }
    string Companion_Settings { get; }
    string Companion_SettingsNote { get; }
    string Companion_Brain { get; }
    /// <summary>{0} the destination.</summary>
    string Companion_SendsTo { get; }
    string Companion_StaysHere { get; }
    string Companion_CostNone { get; }
    string Companion_CostPlan { get; }
    string Companion_CostKey { get; }
    string Companion_UsesTools { get; }
    string Companion_ContainedNote { get; }
    /// <summary>{0} the destination.</summary>
    string Companion_PathOn { get; }
    string Companion_PathNotes { get; }
    string Companion_PathHistory { get; }
    string Companion_LocalOnly { get; }
    /// <summary>{0} the folder.</summary>
    string Companion_StoreAt { get; }
    string Companion_ElsewhereKept { get; }
    string Companion_Export { get; }
    string Companion_Exported { get; }
    string Companion_DeleteAll { get; }
    string Companion_DeleteAllConfirm { get; }
    string Companion_Deleted { get; }
    string Companion_StoreBusy { get; }
    string Companion_StoreFull { get; }
    string Companion_StoreDropped { get; }
    string Companion_SiteStorage { get; }
    string Companion_StoreUnreadable { get; }
    /// <summary>The exported file's heading.</summary>
    string Companion_ExportTitle { get; }
    /// <summary>Runs its safety self-test: fixed words, none of the person's data.</summary>
    string Companion_TestClaude { get; }
    string Companion_TestingClaude { get; }
    string Companion_TestPassed { get; }
    string Companion_TestFailed { get; }
    /// <summary>The list of what was asked and answered in the companion panel, for a screen reader.</summary>
    string Companion_Conversation { get; }
    /// <summary>The list that declares where the chosen brain sends data, what it costs and whether it uses tools (FR-10), for a screen reader.</summary>
    string Companion_Declaration { get; }
    /// <summary>A brain that answers from a script, offered only in development builds for acceptance runs.</summary>
    string Companion_ScriptedName { get; }
    /// <summary>The name of a model server the person runs (BR3), as a brain in the list.</summary>
    string Companion_ServerName { get; }
    /// <summary>The model server's address field (an OpenAI-compatible address, up to /v1).</summary>
    string Companion_ServerAddress { get; }
    /// <summary>The model server's model name field.</summary>
    string Companion_ServerModel { get; }
    /// <summary>The button that sets (or, with a blank address, removes) the model server.</summary>
    string Companion_UseServer { get; }
    /// <summary>A model server's address on this computer, {0}; it may still forward the words elsewhere.</summary>
    string Companion_ServerHere { get; }
    /// <summary>The declaration's line for a brain reached over plain HTTP.</summary>
    string Companion_PlainHttp { get; }
    /// <summary>The model server's address or model was refused before anything was sent.</summary>
    string Companion_ServerRefused { get; }
    /// <summary>The model server was removed.</summary>
    string Companion_ServerRemoved { get; }
    /// <summary>The model server was set and chosen.</summary>
    string Companion_ServerSet { get; }
    /// <summary>The name of a provider reached with the person's own key (BR2), as a brain in the list.</summary>
    string Companion_KeyedName { get; }
    /// <summary>The provider's address field (its OpenAI-compatible address, https).</summary>
    string Companion_KeyedAddress { get; }
    /// <summary>The provider's key field; what is typed is hidden.</summary>
    string Companion_KeyedKey { get; }
    /// <summary>Shown when a key is kept: a blank key field keeps it.</summary>
    string Companion_KeySaved { get; }
    /// <summary>The button that sets (or, with a blank address, removes) the provider and its key.</summary>
    string Companion_UseKeyed { get; }
    /// <summary>The provider was set and chosen.</summary>
    string Companion_KeyedSet { get; }
    /// <summary>The provider and its key were removed.</summary>
    string Companion_KeyedRemoved { get; }
    /// <summary>The provider's address was refused before anything was sent (a key goes only over https).</summary>
    string Companion_KeyedRefused { get; }
    /// <summary>A provider needs an address, a model and a key.</summary>
    string Companion_KeyedIncomplete { get; }
    /// <summary>This device's secret store refused the key: nothing was set.</summary>
    string Companion_KeyNotKept { get; }
    /// <summary>The declaration's line for a brain whose answers may be slow (BR2: a free tier queues requests).</summary>
    string Companion_MaySlow { get; }
    string Companion_SpeakAlerts { get; }
    /// <summary>BR6's name, as the brain list and its answers show it.</summary>
    string Companion_LocalName { get; }
    /// <summary>{0} the brain's name: its answer named something the tools did not show (D55).</summary>
    string Companion_FailUnchecked { get; }
    string Companion_FailTimedOutServer { get; }
    /// <summary>{0} the model's name, {1} its size in GB, {2} its licence, {3} where it comes from.</summary>
    string Companion_LocalAbout { get; }
    /// <summary>BR6's promise, said before the download.</summary>
    string Companion_LocalStays { get; }
    /// <summary>The download button; {0} its size in GB.</summary>
    string Companion_LocalDownload { get; }
    /// <summary>{0} the share done, in percent.</summary>
    string Companion_LocalDownloading { get; }
    /// <summary>Stops the download.</summary>
    string Companion_LocalCancel { get; }
    /// <summary>Deletes the model from this device.</summary>
    string Companion_LocalRemove { get; }
    /// <summary>Said once the model is downloaded and checked.</summary>
    string Companion_LocalReady { get; }
    /// <summary>BR6 cannot run: less memory than D60's floor.</summary>
    string Companion_LocalNoMemory { get; }
    /// <summary>BR6 cannot run: this build carries no engine.</summary>
    string Companion_LocalNoEngine { get; }
    /// <summary>The file that arrived was not the pinned one.</summary>
    string Companion_LocalHashMismatch { get; }
    /// <summary>The download broke off.</summary>
    string Companion_LocalFailed { get; }
    /// <summary>{0} the room needed, in GB.</summary>
    string Companion_LocalNoRoom { get; }
    /// <summary>The person cancelled the download.</summary>
    string Companion_LocalCancelled { get; }
    /// <summary>Said after Remove.</summary>
    string Companion_LocalRemoved { get; }
}
