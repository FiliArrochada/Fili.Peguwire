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
    string Conn_ConnectingTo { get; }
    string Conn_CannotReachVia { get; }
    string Conn_DisconnectedFrom { get; }
    string Conn_Lost { get; }
    string Conn_Connecting { get; }
    string Conn_NoAnswer { get; }
    string Conn_CannotReach { get; }
    string Conn_Reconnecting { get; }
    string Conn_ReconnectingNote { get; }
    string Conn_NotFound { get; }
    string Conn_NotFoundNote { get; }
    string Conn_Incompatible { get; }
    string Conn_IncompatibleNote { get; }
    string Conn_Stopped { get; }
    string Conn_StoppedNote { get; }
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
}
