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
}
