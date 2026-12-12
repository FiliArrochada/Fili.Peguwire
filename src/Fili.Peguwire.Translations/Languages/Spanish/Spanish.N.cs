namespace Fili.Peguwire.Translations.Languages;

public partial class Spanish
{
    public string NewTerminal_Program => "Programa";
    public string NewTerminal_Shell => "Shell";
    public string NewTerminal_Template => "Plantilla";
    public string NewTerminal_TemplateNote => "Una plantilla de Herdr Core: un rol de agente guardado en ese equipo. Inicia el comando de la plantilla y envía sus instrucciones, con la tarea, como primer mensaje.";
    public string NewTerminal_NoTemplatesNote => "Aún no hay plantillas en ese equipo: crea una con Nueva plantilla (+).";
    public string NewTerminal_Task => "Tarea";
    public string NewTerminal_TaskHint => "opcional: se envía con las instrucciones de la plantilla";
    public string NewTerminal_Command => "Comando";
    public string NewTerminal_Computer => "Ordenador";
    public string NewTerminal_CommandHint => "ejecutado por la shell de la máquina";
    public string NewTerminal_Folder => "Carpeta";
    public string NewTerminal_FolderNote => "Una carpeta de esa máquina. Si se deja vacía, Herdr Core elige una allí.";
    public string NewTerminal_AsAdministrator => "Ejecutar como administrador";
    public string NewTerminal_AsAdministratorNote => "Escribe sudo en el nuevo shell. En Windows, activa sudo en Configuración › Sistema › Para programadores, en modo Inline; Windows lo pide entonces en la pantalla de ese equipo.";
    public string NewTerminal_AsAdministratorUnknown => "El terminal se inició, pero no como administrador: no se pudo saber a tiempo cuál es su shell.";
    public string NewTerminal_Name => "Nombre";
    public string NewTerminal_NameHint => "opcional: a-z 0-9 - _ .";
    public string NewTerminal_Workspace => "Espacio de trabajo";
    public string NewTerminal_Start => "Iniciar";
    public string Notice_NothingToCopy => "No hay nada seleccionado para copiar.";
    public string Notice_ClipboardBusy => "No se pudo usar el portapapeles: otro programa lo tiene abierto. Inténtelo de nuevo.";
    public string Notice_Recent => "Mensajes recientes";
    public string Notice_Dismiss => "Cerrar";
    public string Notice_NotStarted => "Herdr Core no inició el terminal.";
    public string Notice_RemovedNotByUs => "Se quitaron {0} terminales en {1}, y no fue Peguwire: {2}. Los quitó Herdr Core u otro programa.";
    public string Notice_NotResumable => "No se puede iniciar {0} de nuevo: su agente nunca dijo en qué sesión estaba, así que empezaría una nueva. Inicie el agente usted mismo si es lo que quiere.";
    public string Notice_UnsafeCommand => "Peguwire no puede escribir con seguridad en su shell el comando que inicia {0}: un argumento tiene un carácter que esa shell leería como algo más que texto. No se ha escrito ni iniciado nada.";
    public string Notice_EndedNotRemoved => "{0} se finalizó pero aún no ha terminado, así que sigue en la lista. Quítalo cuando termine.";
    public string Notice_NothingNeedsYou => "Nada requiere acción.";
    public string Notice_SharedTree => "Trabajando a la vez en el mismo árbol de trabajo: {0}. Sus ediciones pueden sobrescribirse.";
    public string Notice_MayBeStuck => "{0} puede estar atascado: la misma llamada de herramienta sigue fallando.";
    public string Notice_NoNewWindow => "No se pudo abrir una ventana nueva: {0}";
    public string Notice_MaxPanes => "Un espacio de trabajo muestra como máximo {0} paneles.";
    public string NewTerminal_NameError => "1 a 32 de a-z 0-9 - _ .";
}
