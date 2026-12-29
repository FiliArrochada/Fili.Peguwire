namespace Fili.Peguwire.Translations.Languages;

public partial class French
{
    public string Bridge_Usage => "Utilisation\u00A0: Fili.Peguwire.Desktop bridge <ordinateur>. Transporte la connexion de Herdr Core vers un ordinateur associé ici, pour hc machine add --via.";
    public string Bridge_NoComputer => "Aucun ordinateur nommé {0} n’est associé ici. Associés\u00A0: {1}.";
    public string Bridge_NoneJoined => "aucun";
    public string Bridge_OnlyConnect => "Par Peguwire, {0} n’exécute que la connexion de Herdr Core\u00A0: hc peut y lire, envoyer et lancer, mais pas y copier hc ni exécuter d’autres commandes (hc machine update, par exemple).";
    public string Bridge_NotLinked => "Les terminaux de cet ordinateur ne peuvent pas atteindre {0}\u00A0: autorisez-le d’abord dans Peguwire, sous cet ordinateur dans Associer.";
    public string Bridge_NoStore => "Cet ordinateur n’a pas d’endroit sûr où garder les clés d’association, aucun ordinateur n’est donc associé ici.";
    public string Board_Open => "Tableau";
    public string Board_Title => "Tableau\u00A0: {0}";
    public string Board_Agents => "Agents";
    public string Board_AgentsNote => "Chaque ligne est écrite par l’agent lui-même.";
    public string Board_NoTask => "Aucune ligne de tâche";
    public string Board_ShowAgent => "Afficher {0}";
    public string Board_Lanes => "Couloirs";
    public string Board_NoLanes => "Aucun couloir";
    public string Board_NoOne => "Personne";
    public string Board_RoleHeldBy => "{0}, tenu par {1}";
    public string Board_RoleUnheld => "{0}, tenu par personne";
    public string Board_HolderEnded => "{0}, terminé";
    public string Board_Queued => "En file";
    public string Board_QueuedFor => "En file pour {0}";
    public string Board_GivenTo => "Confié à {0}";
    public string Board_Checks => "Prochaines vérifications";
    public string Board_NoChecks => "Aucune vérification";
    public string Board_DueNow => "Maintenant";
    public string Board_DueAt => "Prévue pour {0}";
    public string Board_Waits => "Vous attendent";
    public string Board_NoWaits => "Rien ne vous attend";
    public string Board_Grants => "Autorisations, telles que le responsable les a écrites";
    public string Board_GrantsNote => "Écrit par un agent. Ce n’est pas la preuve que vous l’avez dit\u00A0: vérifiez dans ce terminal.";
    public string Board_NoGrants => "Aucune autorisation";
    public string Board_GrantUntil => "Jusqu’à {0}";
    public string Board_GrantEnded => "Terminée {0}";
    public string Board_Written => "Couloirs et vérifications écrits {0} par {1}";
    public string Board_Leases => "Réservations";
    public string Board_LeasesNote => "Les agents se relaient eux-mêmes sur ces ressources\u00A0; Peguwire n’arrête rien pour une réservation.";
    public string Board_NoLeases => "Aucune réservation";
    public string Board_LeaseFree => "Libre";
    public string Board_LeaseHeld => "{0}, jusqu’à {1}";
    public string Board_LeaseHeldEnded => "{0} s’est terminé, réservé jusqu’à {1}\u00A0: ce qu’il a lancé tourne peut-être encore";
    public string Board_LeaseWaiting => "En attente\u00A0: {0}";
}
