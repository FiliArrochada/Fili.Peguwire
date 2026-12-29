namespace Fili.Peguwire.Translations.Languages;

public partial class Spanish
{
    public string Bridge_Usage => "Uso: Fili.Peguwire.Desktop bridge <equipo>. Lleva la conexión de Herdr Core a un equipo vinculado aquí, para hc machine add --via.";
    public string Bridge_NoComputer => "Ningún equipo llamado {0} está vinculado aquí. Vinculados: {1}.";
    public string Bridge_NoneJoined => "ninguno";
    public string Bridge_OnlyConnect => "A través de Peguwire, {0} solo ejecuta la conexión de Herdr Core: hc puede leer, enviar y ejecutar allí, pero no copiar hc ni ejecutar otros comandos (hc machine update, por ejemplo).";
    public string Bridge_NotLinked => "Los terminales de este equipo no pueden llegar a {0}: autorícelo primero en Peguwire, bajo ese equipo en Vincular.";
    public string Bridge_NoStore => "Este ordenador no tiene dónde guardar con seguridad las claves de vinculación, así que no hay equipos vinculados aquí.";
    public string Board_Open => "Tablero";
    public string Board_Title => "Tablero: {0}";
    public string Board_Agents => "Agentes";
    public string Board_AgentsNote => "Cada línea tiene las palabras del propio agente.";
    public string Board_NoTask => "Sin línea de tarea";
    public string Board_ShowAgent => "Mostrar {0}";
    public string Board_Lanes => "Carriles";
    public string Board_NoLanes => "Sin carriles";
    public string Board_NoOne => "Nadie";
    public string Board_RoleHeldBy => "{0}, en manos de {1}";
    public string Board_RoleUnheld => "{0}, sin nadie";
    public string Board_HolderEnded => "{0}, terminado";
    public string Board_Queued => "En cola";
    public string Board_QueuedFor => "En cola para {0}";
    public string Board_GivenTo => "Entregado a {0}";
    public string Board_Checks => "Próximas revisiones";
    public string Board_NoChecks => "Sin revisiones";
    public string Board_DueNow => "Ahora";
    public string Board_DueAt => "Prevista para {0}";
    public string Board_Waits => "Le esperan";
    public string Board_NoWaits => "Nada le espera";
    public string Board_Grants => "Permisos, como los escribió el líder";
    public string Board_GrantsNote => "Escrito por un agente. No prueba que usted lo dijera: compruébelo en ese terminal.";
    public string Board_NoGrants => "Sin permisos";
    public string Board_GrantUntil => "Hasta {0}";
    public string Board_GrantEnded => "Terminó {0}";
    public string Board_Written => "Carriles y revisiones escritos {0} por {1}";
    public string Board_Leases => "Reservas";
    public string Board_LeasesNote => "Los agentes se turnan en estos recursos por sí mismos; Peguwire no detiene nada por una reserva.";
    public string Board_NoLeases => "Sin reservas";
    public string Board_LeaseFree => "Libre";
    public string Board_LeaseHeld => "{0}, hasta {1}";
    public string Board_LeaseHeldEnded => "{0} terminó, reservado hasta {1}: lo que inició puede seguir en marcha";
    public string Board_LeaseWaiting => "En espera: {0}";
}
