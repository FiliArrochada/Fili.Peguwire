namespace Fili.Peguwire.Translations.Languages;

public partial class French
{
    public string Remove_Title => "Retirer {0} «\u00A0{1}\u00A0» de la liste\u00A0?";
    public string Remove_Body => "Son enregistrement et son dernier écran disparaissent, pour tous les clients Herdr. Son programme est déjà terminé.";
    public string Restart_Title => "Redémarrer Herdr Core en votre nom\u00A0?";
    public string Restart_Body => "Windows demande l’autorisation d’arrêter le Herdr Core qui tourne en administrateur, puis il redémarre en votre nom. Ses programmes se terminent\u00A0; les terminaux conservés avec keep reviennent comme de nouveaux shells. Les appareils associés par SSH le démarrent désormais en votre nom.";
    public string Restart_Action => "Redémarrer";
    public string Restart_Declined => "L’autorisation de Windows a été refusée\u00A0: Herdr Core reste en administrateur.";
    public string Restart_Failed => "Herdr Core n’a pas pu être redémarré ici. Arrêtez-le avec hc server stop dans un terminal élevé, puis lancez hc server start dans un terminal normal.";
    public string Rebooted_Notice => "{0} terminaux se sont terminés au redémarrage de cet ordinateur.";
    public string Rebooted_NoticeOn => "{0} terminaux sur {1} se sont terminés à son redémarrage.";
    public string Rebooted_Review => "Les relancer…";
    public string Rebooted_Title => "Relancer {0} terminaux\u00A0?";
    public string Rebooted_Body => "Chacun repart à sa place, son agent dans la session qui s’est terminée, et son enregistrement terminé est retiré dès que le nouveau tourne.";
    public string Rebooted_Confirm => "Relancer";
    public string Role_Menu => "Rôle…";
    public string Role_Title => "Donner un rôle à ce terminal";
    public string Role_Hint => "Un rôle désigne ce terminal dans les messages, comme lead, et le suit quand il est relancé. Laissez vide pour aucun.";
    public string Role_Invalid => "«\u00A0{0}\u00A0» n’est pas un rôle\u00A0: une lettre, puis des lettres, chiffres ou tirets, {1} au plus, et pas une adresse comme t7.";
    public string Role_Taken => "{0} a déjà le rôle {1}. Retirez-le d’abord à ce terminal.";
    public string Role_Row => "rôle {0}";
}
