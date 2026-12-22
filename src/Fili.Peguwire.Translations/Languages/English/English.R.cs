namespace Fili.Peguwire.Translations.Languages;

public partial class English
{
    public string Remove_Title => "Remove {0} \"{1}\" from the list?";
    public string Remove_Body => "Its record and last screen go, for every Herdr client. Its program has already ended.";
    public string Restart_Title => "Restart Herdr Core as you?";
    public string Restart_Body => "Windows asks for permission to stop the Herdr Core running as administrator, and it starts again as you. Its programs end; terminals kept with keep come back as fresh shells. Devices paired over SSH start it as you from now on.";
    public string Restart_Action => "Restart";
    public string Restart_Declined => "Windows’ permission was refused: Herdr Core keeps running as administrator.";
    public string Restart_Failed => "Herdr Core could not be restarted here. Stop it with hc server stop in an elevated terminal, then run hc server start in a normal one.";
    public string Rebooted_Notice => "{0} terminals ended when this computer restarted.";
    public string Rebooted_NoticeOn => "{0} terminals on {1} ended when it restarted.";
    public string Rebooted_Review => "Start them again…";
    public string Rebooted_Title => "Start {0} terminals again?";
    public string Rebooted_Body => "Each starts again in its own place, its agent back in the session that ended, and its ended record is removed once the new one runs.";
    public string Rebooted_Confirm => "Start again";
    public string Role_Menu => "Role…";
    public string Role_Title => "Give this terminal a role";
    public string Role_Hint => "A role names this terminal in messages, such as lead, and stays when it starts again. Leave it empty for none.";
    public string Role_Invalid => "“{0}” is not a role: a letter, then letters, digits or hyphens, at most {1}, and not an address such as t7.";
    public string Role_Taken => "{0} already has the role {1}. Take it from that terminal first.";
    public string Role_Row => "role {0}";
}
