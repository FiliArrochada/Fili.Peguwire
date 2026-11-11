namespace Fili.Peguwire.Translations.Languages;

public partial class French
{
    public string Settings_Language => "Langue";
    public string Settings_LanguageSystem => "Comme le système";
    public string Settings_Theme => "Thème";
    public string Settings_TerminalFont => "Police du terminal";
    public string Settings_FontSize => "Taille de police";
    public string Settings_ResetShortcut => "Rétablir le raccourci par défaut de {0}";
    public string Settings_FontNote => "Les volets affichés se rattachent avec la nouvelle police, à leur nouvelle taille en cellules. Les programmes continuent.";
    public string Settings_Hc => "Exécutable hc";
    public string Settings_HcHint => "trouvé dans le PATH";
    public string Settings_Connections => "Connexions";
    public string Settings_ConnectionsNote => "Un core sur une autre machine, atteint par une commande qui parle le protocole de hc\u00A0: ssh box hc connect --session work. Elle doit se connecter sans rien demander (une clé SSH ou un agent). Chacun apparaît dans la barre latérale à côté de cet ordinateur, connecté au démarrage\u00A0; son badge (jusqu’à trois lettres) et sa couleur marquent ses terminaux. Se connecter peut démarrer Herdr Core là-bas\u00A0; si la liaison tombe, Peguwire attend que vous vous reconnectiez.";
    public string Settings_ConnectionName => "nom";
    public string Settings_ConnectionCommand => "commande";
    public string Settings_AddConnection => "Ajouter une connexion";
    public string Settings_Updates => "Mises à jour";
    public string Settings_CheckUpdates => "Chercher un nouveau Peguwire après le démarrage";
    public string Settings_UpdatesNote => "Met à jour Peguwire seulement. Herdr Core se met à jour lui-même (hc update).";
    public string Settings_Shortcuts => "Raccourcis";
    public string Settings_ShortcutsNote => "Cliquez dans une case et appuyez sur les touches. Chacun demande Ctrl ou Alt (ou Cmd sur un Mac)\u00A0; ces touches n’atteignent jamais le terminal. Retour arrière en désactive un.";
    public string Summary_TerminalsOne => "{0} terminal";
    public string Summary_TerminalsMany => "{0} terminaux";
    public string Summary_Working => "{0} en cours";
    public string Summary_NeedYouOne => "{0} a besoin de vous";
    public string Summary_NeedYouMany => "{0} ont besoin de vous";
    public string Settings_ThisMachine => "Cette machine";
    public string Settings_UsedBy => "Déjà utilisé par {0}.";
    public string Settings_GiveName => "Donnez-lui un nom.";
    public string Settings_NameTooLong => "32 caractères au plus.";
    public string Settings_NameTaken => "Ce nom est déjà pris.";
    public string Settings_GiveCommand => "Indiquez la commande, par exemple ssh box hc connect.";
    public string Settings_QuoteOpen => "Un guillemet n’est pas fermé.";
    public string Settings_FontRange => "La taille de police va de {0} à {1}.";
    public string Settings_NeedsLook => "Certains champs sont à revoir.";
    public string Settings_Sidebar => "Barre latérale";
    public string Settings_SidebarByComputer => "Par ordinateur";
    public string Settings_SidebarOneList => "Une seule liste";
    public string Settings_SidebarNote => "Avec plusieurs ordinateurs\u00A0: chaque ordinateur avec ses espaces de travail en dessous, ou tous les espaces dans une seule liste avec le badge de leur ordinateur.";
    public string Settings_Badge => "badge";
    public string Settings_BadgeColour => "Couleur du badge";
    public string Settings_BadgeShape => "Un badge compte jusqu’à trois lettres ou chiffres.";
    public string Settings_ColourAuto => "Automatique";
    public string Settings_ColourN => "Couleur {0}";
    public string Settings_PairedReach => "associé\u00A0: {0}@{1}";
}
