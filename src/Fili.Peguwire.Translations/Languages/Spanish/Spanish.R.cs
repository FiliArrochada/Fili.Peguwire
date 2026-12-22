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
    public string Rebooted_Notice => "{0} terminales terminaron al reiniciarse este equipo.";
    public string Rebooted_NoticeOn => "{0} terminales en {1} terminaron al reiniciarse.";
    public string Rebooted_Review => "Iniciarlos de nuevo…";
    public string Rebooted_Title => "¿Iniciar {0} terminales de nuevo?";
    public string Rebooted_Body => "Cada uno vuelve a su sitio, con su agente de nuevo en la sesión que terminó, y su registro terminado se quita en cuanto el nuevo está en marcha.";
    public string Rebooted_Confirm => "Iniciar de nuevo";
    public string Role_Menu => "Función…";
    public string Role_Title => "Dar una función a este terminal";
    public string Role_Hint => "Una función identifica este terminal en los mensajes, como lead, y se conserva al iniciarlo de nuevo. Déjalo vacío para ninguna.";
    public string Role_Invalid => "«{0}» no es una función: una letra, luego letras, dígitos o guiones, como máximo {1}, y no una dirección como t7.";
    public string Role_Taken => "{0} ya tiene la función {1}. Quítasela primero a ese terminal.";
    public string Role_Row => "función {0}";
}
