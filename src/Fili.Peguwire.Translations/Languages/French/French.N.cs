namespace Fili.Peguwire.Translations.Languages;

public partial class French
{
    public string NewTerminal_Program => "Programme";
    public string NewTerminal_Shell => "Shell";
    public string NewTerminal_Template => "Modèle";
    public string NewTerminal_TemplateNote => "Un modèle Herdr Core : un rôle d’agent enregistré sur cet ordinateur. Il lance la commande du modèle et envoie ses instructions, avec la tâche, comme premier message.";
    public string NewTerminal_NoTemplatesNote => "Aucun modèle sur cet ordinateur pour l’instant : créez-en un avec Nouveau modèle (+).";
    public string NewTerminal_Task => "Tâche";
    public string NewTerminal_TaskHint => "facultatif : envoyée avec les instructions du modèle";
    public string NewTerminal_Command => "Commande";
    public string NewTerminal_Computer => "Ordinateur";
    public string NewTerminal_CommandHint => "exécutée par le shell de la machine";
    public string NewTerminal_Folder => "Dossier";
    public string NewTerminal_FolderNote => "Un dossier sur cette machine. Vide, Herdr Core en choisit un là-bas.";
    public string NewTerminal_AsAdministrator => "Exécuter en tant qu'administrateur";
    public string NewTerminal_AsAdministratorNote => "Tape sudo dans le nouveau shell. Sous Windows, activez sudo dans Paramètres › Système › Espace développeurs, en mode Inline ; Windows le demande alors sur l'écran de cet ordinateur.";
    public string NewTerminal_AsAdministratorUnknown => "Le terminal a démarré, mais pas en tant qu'administrateur : son shell n'a pas pu être reconnu à temps.";
    public string NewTerminal_Name => "Nom";
    public string NewTerminal_NameHint => "facultatif\u00A0: a-z 0-9 - _ .";
    public string NewTerminal_Workspace => "Espace de travail";
    public string NewTerminal_Start => "Lancer";
    public string Notice_NothingToCopy => "Rien de sélectionné à copier.";
    public string Notice_ClipboardBusy => "Impossible d’utiliser le presse-papiers\u00A0: un autre programme l’a ouvert. Réessayez.";
    public string Notice_Recent => "Messages récents";
    public string Notice_Dismiss => "Fermer";
    public string Notice_NotStarted => "Herdr Core n’a pas lancé le terminal.";
    public string Notice_RemovedNotByUs => "{0} terminaux sur {1} ont été retirés, et pas par Peguwire : {2}. C’est Herdr Core ou un autre programme.";
    public string Notice_NotResumable => "{0} ne peut pas être relancé\u00A0: son agent n’a jamais dit dans quelle session il était, il en commencerait donc une nouvelle. Lancez l’agent vous-même si c’est ce que vous voulez.";
    public string Notice_UnsafeCommand => "Peguwire ne peut pas taper sans risque dans son shell la commande qui lance {0}\u00A0: un argument contient un caractère que ce shell lirait comme autre chose que du texte. Rien n’a été tapé ni lancé.";
    public string Notice_EndedNotRemoved => "{0} a été arrêté mais n’est pas encore fini, il reste donc dans la liste. Retirez-le une fois fini.";
    public string Notice_NothingNeedsYou => "Rien ne requiert d’action.";
    public string Notice_SharedTree => "Au travail en même temps dans le même arbre de travail : {0}. Leurs modifications peuvent s’écraser.";
    public string Notice_MayBeStuck => "{0} est peut-être bloqué\u00A0: le même appel d’outil échoue encore et encore.";
    public string Notice_NoNewWindow => "Impossible d’ouvrir une nouvelle fenêtre\u00A0: {0}";
    public string Notice_MaxPanes => "Un espace de travail affiche au plus {0} volets.";
    public string NewTerminal_NameError => "1 à 32 parmi a-z 0-9 - _ .";
}
