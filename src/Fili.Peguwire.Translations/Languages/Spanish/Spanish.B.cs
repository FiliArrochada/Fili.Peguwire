namespace Fili.Peguwire.Translations.Languages;

public partial class Spanish
{
    public string Bridge_Usage => "Uso: Fili.Peguwire.Desktop bridge <equipo>. Lleva la conexión de Herdr Core a un equipo vinculado aquí, para hc machine add --via.";
    public string Bridge_NoComputer => "Ningún equipo llamado {0} está vinculado aquí. Vinculados: {1}.";
    public string Bridge_NoneJoined => "ninguno";
    public string Bridge_OnlyConnect => "A través de Peguwire, {0} solo ejecuta la conexión de Herdr Core: hc puede leer, enviar y ejecutar allí, pero no copiar hc ni ejecutar otros comandos (hc machine update, por ejemplo).";
    public string Bridge_NotLinked => "Los terminales de este equipo no pueden llegar a {0}: autorícelo primero en Peguwire, bajo ese equipo en Vincular.";
    public string Bridge_NoStore => "Este ordenador no tiene dónde guardar con seguridad las claves de vinculación, así que no hay equipos vinculados aquí.";
}
