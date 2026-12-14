namespace Fili.Peguwire.Translations.Languages;

public partial class French
{
    public string Bridge_Usage => "Utilisation\u00A0: Fili.Peguwire.Desktop bridge <ordinateur>. Transporte la connexion de Herdr Core vers un ordinateur associé ici, pour hc machine add --via.";
    public string Bridge_NoComputer => "Aucun ordinateur nommé {0} n’est associé ici. Associés\u00A0: {1}.";
    public string Bridge_NoneJoined => "aucun";
    public string Bridge_OnlyConnect => "Par Peguwire, {0} n’exécute que la connexion de Herdr Core\u00A0: hc peut y lire, envoyer et lancer, mais pas y copier hc ni exécuter d’autres commandes (hc machine update, par exemple).";
    public string Bridge_NotLinked => "Les terminaux de cet ordinateur ne peuvent pas atteindre {0}\u00A0: autorisez-le d’abord dans Peguwire, sous cet ordinateur dans Associer.";
    public string Bridge_NoStore => "Cet ordinateur n’a pas d’endroit sûr où garder les clés d’association, aucun ordinateur n’est donc associé ici.";
}
