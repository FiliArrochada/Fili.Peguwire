namespace Fili.Peguwire.Translations.Languages;

public partial class Spanish
{
    public string Remove_Title => "¿Quitar {0} «{1}» de la lista?";
    public string Remove_Body => "Su registro y su última pantalla desaparecen, para todos los clientes de Herdr. Su programa ya terminó.";
    public string Restart_Title => "¿Reiniciar Herdr Core a su nombre?";
    public string Restart_Body => "Windows pide permiso para detener el Herdr Core que se ejecuta como administrador, y vuelve a iniciarse a su nombre. Sus programas terminan; los terminales conservados con keep vuelven como shells nuevas. Los dispositivos vinculados por SSH lo inician a su nombre a partir de ahora.";
    public string Restart_Action => "Reiniciar";
    public string Restart_Declined => "Se rechazó el permiso de Windows: Herdr Core sigue como administrador.";
    public string Restart_Failed => "No se pudo reiniciar Herdr Core aquí. Deténgalo con hc server stop en un terminal elevado y luego ejecute hc server start en uno normal.";
}
