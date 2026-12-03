namespace Fili.Peguwire.Translations.Languages;

public partial class Spanish
{
    public string Terminal_NeedsYou => "requiere acción";
    public string Terminal_NeedsYouKind => "requiere acción · {0}";
    public string Terminal_Working => "trabajando";
    public string Terminal_WorkingProgress => "trabajando · {0} %";
    public string Terminal_Done => "terminado";
    public string Terminal_Idle => "inactivo";
    public string Terminal_Unread => "sin leer";
    public string Terminal_Kept => "conservado";
    public string Terminal_StartedBy => "iniciado por {0}";
    public string Terminal_SharesTree => "Comparte su árbol de trabajo con {0}: sus ediciones pueden sobrescribirse.";
    public string Terminal_MayBeStuck => "Puede estar atascado: la misma llamada de herramienta falló {0} veces en este turno.";
    public string Terminal_SharesTreeWorking => "Trabaja a la vez que {0}, en el mismo árbol de trabajo: sus ediciones pueden sobrescribirse.";
    public string Terminal_Started => "inició {0}";
    public string Theme_System => "Sistema";
    public string Theme_Light => "Claro";
    public string Theme_Dark => "Oscuro";
    public string Theme_HighContrast => "Alto contraste";
    public string Template_New => "Nueva plantilla";
    public string Template_Edit => "Editar plantilla";
    public string Template_Description => "Descripción";
    public string Template_DescriptionNote => "Una línea, que se muestra bajo el nombre en Nuevo terminal.";
    public string Template_Command => "Comando";
    public string Template_CommandNote => "El programa que ejecuta el agente, con sus opciones y modelo, como claude --model opus.";
    public string Template_Instructions => "Instrucciones";
    public string Template_InstructionsNote => "Se envían al agente como primer mensaje, con la tarea.";
    public string Template_NameError => "1 a 32 de a-z 0-9 - _ ., empezando por una letra o un dígito";
    public string Template_NameTaken => "Ese equipo ya tiene una plantilla llamada {0}: edítala.";
    public string Template_SavedAs => "Guardada como {0} en ese equipo.";
    public string Template_NoFolder => "No se pudo saber dónde guarda ese equipo sus plantillas.";
    public string Template_NoFrontmatter => "Este archivo de plantilla no tiene frontmatter (debe empezar por ---), así que no se puede editar aquí.";
}
