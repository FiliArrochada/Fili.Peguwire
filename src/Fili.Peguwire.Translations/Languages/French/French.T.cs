namespace Fili.Peguwire.Translations.Languages;

public partial class French
{
    public string Terminal_NeedsYou => "requiert une action";
    public string Terminal_NeedsYouKind => "requiert une action · {0}";
    public string Terminal_Working => "en cours";
    public string Terminal_WorkingProgress => "en cours · {0} %";
    public string Terminal_Done => "terminé";
    public string Terminal_Idle => "inactif";
    public string Terminal_Unread => "non lu";
    public string Terminal_Kept => "conservé";
    public string Terminal_StartedBy => "lancé par {0}";
    public string Terminal_SharesTree => "Partage son arbre de travail avec {0} : leurs modifications peuvent s’écraser.";
    public string Terminal_MayBeStuck => "Peut-être bloqué\u00A0: le même appel d’outil a échoué {0} fois dans ce tour.";
    public string Terminal_SharesTreeWorking => "Travaille en même temps que {0}, dans le même arbre de travail : leurs modifications peuvent s’écraser.";
    public string Terminal_Started => "a lancé {0}";
    public string Theme_System => "Système";
    public string Theme_Light => "Clair";
    public string Theme_Dark => "Sombre";
    public string Theme_HighContrast => "Contraste élevé";
    public string Template_New => "Nouveau modèle";
    public string Template_Edit => "Modifier le modèle";
    public string Template_Description => "Description";
    public string Template_DescriptionNote => "Une ligne, affichée sous le nom dans Nouveau terminal.";
    public string Template_Command => "Commande";
    public string Template_CommandNote => "Le programme que lance l’agent, avec ses options et son modèle, comme claude --model opus.";
    public string Template_Instructions => "Instructions";
    public string Template_InstructionsNote => "Envoyées à l’agent comme premier message, avec la tâche.";
    public string Template_NameError => "1 à 32 parmi a-z 0-9 - _ ., commençant par une lettre ou un chiffre";
    public string Template_NameTaken => "Cet ordinateur a déjà un modèle nommé {0}\u00A0: modifiez-le plutôt.";
    public string Template_SavedAs => "Enregistré sous {0} sur cet ordinateur.";
    public string Template_NoFolder => "Impossible de savoir où cet ordinateur garde ses modèles.";
    public string Template_NoFrontmatter => "Ce fichier de modèle n’a pas de frontmatter (il doit commencer par ---), il ne peut donc pas être modifié ici.";
}
