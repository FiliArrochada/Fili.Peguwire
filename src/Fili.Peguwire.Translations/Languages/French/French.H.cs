namespace Fili.Peguwire.Translations.Languages;

public partial class French
{
    public string Handoff_Menu => "Repartir à neuf avec un relais…";
    public string Handoff_Title => "Repartir à neuf avec {0} et un relais ?";
    public string Handoff_Body => "Peguwire tape une demande dans {0} : écrire ce qu’une nouvelle session doit savoir dans {1}, dans son dossier. Une fois ce tour terminé et le fichier présent, un nouveau terminal relance le même agent à neuf dans ce dossier et lui demande de lire le fichier.\n\nUne fois le nouvel agent prêt et invité à lire le fichier, il prend la place de {0} dans son volet et {0} est terminé\u00A0; il reste dans la liste, terminé, jusqu’à ce que vous le retiriez. Si quelque chose échoue avant, {0} continue de tourner. Peguwire ne lit jamais le relais.";
    public string Handoff_Saving => "Chaque requête envoie maintenant {0} jetons\u00A0; à neuf, environ {1}.";
    public string Handoff_Confirm => "Repartir à neuf";
    public string Handoff_Asking => "{0} écrit son relais…";
    public string Handoff_Request => "Écris un relais pour une nouvelle session dans le fichier {0} de ce dossier : la tâche, ce qui est fait, les décisions prises et pourquoi, ce qui reste ouvert et les prochaines étapes, avec les fichiers concernés. N’écris que ce fichier et ne commence aucun autre travail.";
    public string Handoff_Read => "Lis le relais dans {0} et reprends là où il s’est arrêté.";
    public string Handoff_TypesFirst => "Tapé d’abord dans {0}\u00A0:";
    public string Handoff_TypesCommand => "Puis tapé dans le nouveau terminal\u00A0:";
    public string Handoff_RunsCommand => "Puis lancé dans le nouveau terminal\u00A0:";
    public string Handoff_TypesRead => "Puis tapé dans le nouvel agent une fois prêt\u00A0:";
    public string Handoff_StillWorking => "{0} travaille encore à son relais : rien n’a été lancé. Réessayez quand il aura fini.";
    public string Handoff_NotWritten => "{0} n’a pas écrit {1} : rien n’a été lancé. Sa réponse est dans son terminal.";
    public string Handoff_CannotCheck => "Peguwire n’a pas pu vérifier si {0} a été écrit : rien n’a été lancé.";
    public string Handoff_Started => "{0} est reparti à neuf avec le relais.";
    public string Handoff_ReadByHand => "{0} a démarré, mais son agent n’est pas prêt à temps : demandez-lui de lire {1}.";
    public string Handoff_NotKnown => "Peguwire ne sait pas ce qui tourne dans {0} : impossible de le relancer à neuf.";
    public string Handoff_Replaced => "{0} est reparti à neuf avec le relais à la place de {1}, et {1} a été terminé.";
    public string Handoff_NotEnded => "{0} est reparti à neuf avec le relais à la place de {1}, mais {1} n’a pas pu être terminé\u00A0: terminez-le vous-même.";
}
