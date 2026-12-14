namespace Fili.Peguwire.Translations.Languages;

public partial class Spanish
{
    public string Handoff_Menu => "Empezar de nuevo con traspaso…";
    public string Handoff_Title => "¿Empezar {0} de nuevo con un traspaso?";
    public string Handoff_Body => "Peguwire escribe una petición en {0}: que escriba lo que una sesión nueva necesita saber en {1}, en su carpeta. Cuando ese turno termine y el archivo esté ahí, un terminal nuevo inicia el mismo agente desde cero en esa carpeta y le pide que lea el archivo.\n\nCuando el agente nuevo esté listo y se le haya pedido que lea el archivo, ocupa el lugar de {0} en su panel y {0} se termina; queda en la lista, terminado, hasta que lo quite. Si algo falla antes, {0} sigue en marcha. Peguwire nunca lee el traspaso.";
    public string Handoff_Saving => "Cada solicitud envía ahora {0} tokens; de cero, unos {1}.";
    public string Handoff_Confirm => "Empezar de nuevo";
    public string Handoff_Asking => "Pidiendo a {0} su traspaso…";
    public string Handoff_Request => "Escribe un traspaso para una sesión nueva en el archivo {0} de esta carpeta: cuál es la tarea, qué está hecho, las decisiones tomadas y por qué, qué queda pendiente y los próximos pasos, con los archivos implicados. Escribe solo ese archivo y no empieces ningún otro trabajo.";
    public string Handoff_Read => "Lee el traspaso en {0} y continúa desde donde se quedó.";
    public string Handoff_TypesFirst => "Primero se escribe en {0}:";
    public string Handoff_TypesCommand => "Después se escribe en el terminal nuevo:";
    public string Handoff_RunsCommand => "Después se ejecuta en el terminal nuevo:";
    public string Handoff_TypesRead => "Después se escribe en el agente nuevo cuando esté listo:";
    public string Handoff_StillWorking => "{0} sigue escribiendo su traspaso, así que no se inició nada. Vuelva a intentarlo cuando termine.";
    public string Handoff_NotWritten => "{0} no escribió {1}, así que no se inició nada. Su respuesta está en su terminal.";
    public string Handoff_CannotCheck => "Peguwire no pudo comprobar si se escribió {0}, así que no se inició nada.";
    public string Handoff_Started => "{0} empezó de nuevo con el traspaso.";
    public string Handoff_ReadByHand => "{0} se inició, pero su agente no estuvo listo a tiempo: pídale que lea {1}.";
    public string Handoff_NotKnown => "Peguwire no sabe qué se ejecuta en {0}, así que no puede empezarlo de nuevo.";
    public string Handoff_Replaced => "{0} empezó de nuevo con el traspaso en lugar de {1}, y {1} se terminó.";
    public string Handoff_NotEnded => "{0} empezó de nuevo con el traspaso en lugar de {1}, pero {1} no se pudo terminar: termínelo usted.";
}
