namespace Fili.Peguwire.Translations.Languages;

public partial class Spanish
{
    public string Settings_Language => "Idioma";
    public string Settings_LanguageSystem => "Igual que el sistema";
    public string Settings_Theme => "Tema";
    public string Settings_TerminalFont => "Fuente del terminal";
    public string Settings_FontSize => "Tamaño de letra";
    public string Settings_ResetShortcut => "Restablecer el atajo de {0}";
    public string Settings_FontNote => "Los paneles visibles se vuelven a conectar con la nueva fuente, con su nuevo tamaño en celdas. Los programas siguen en marcha.";
    public string Settings_Hc => "Ejecutable hc";
    public string Settings_HcHint => "encontrado en el PATH";
    public string Settings_Connections => "Conexiones";
    public string Settings_ConnectionsNote => "Un core en otra máquina, al que se llega con un comando que habla el protocolo de hc: ssh box hc connect --session work. Debe iniciar sesión sin preguntar (una clave SSH o un agente). Cada uno aparece en la barra lateral junto a este ordenador, conectado al iniciar; su distintivo (hasta tres letras) y su color marcan sus terminales. Conectar puede iniciar Herdr Core allí; si la conexión se corta, Peguwire espera a que vuelva a conectar.";
    public string Settings_ConnectionName => "nombre";
    public string Settings_ConnectionCommand => "comando";
    public string Settings_AddConnection => "Añadir conexión";
    public string Settings_Updates => "Actualizaciones";
    public string Settings_CheckUpdates => "Buscar un Peguwire nuevo tras iniciarse";
    public string Settings_UpdatesNote => "Solo actualiza Peguwire. Herdr Core se actualiza solo (hc update).";
    public string Settings_Shortcuts => "Atajos";
    public string Settings_ShortcutsNote => "Haga clic en un cuadro y pulse las teclas. Cada atajo necesita Ctrl o Alt (o Cmd en un Mac); estas teclas nunca llegan al terminal. Retroceso desactiva uno.";
    public string Summary_TerminalsOne => "{0} terminal";
    public string Summary_TerminalsMany => "{0} terminales";
    public string Summary_Working => "{0} trabajando";
    public string Summary_NeedYouOne => "{0} te necesita";
    public string Summary_NeedYouMany => "{0} te necesitan";
    public string Settings_ThisMachine => "Esta máquina";
    public string Settings_UsedBy => "Ya lo usa {0}.";
    public string Settings_GiveName => "Póngale un nombre.";
    public string Settings_NameTooLong => "32 caracteres como máximo.";
    public string Settings_NameTaken => "Ese nombre ya existe.";
    public string Settings_GiveCommand => "Indique el comando, por ejemplo ssh box hc connect.";
    public string Settings_QuoteOpen => "Hay comillas sin cerrar.";
    public string Settings_FontRange => "El tamaño de fuente va de {0} a {1}.";
    public string Settings_NeedsLook => "Algunos campos necesitan revisión.";
    public string Settings_Sidebar => "Barra lateral";
    public string Settings_SidebarByComputer => "Por ordenador";
    public string Settings_SidebarOneList => "Una sola lista";
    public string Settings_SidebarNote => "Con varios ordenadores: cada ordenador con sus áreas de trabajo debajo, o todas las áreas en una sola lista con el distintivo de su ordenador.";
    public string Settings_Badge => "distintivo";
    public string Settings_BadgeColour => "Color del distintivo";
    public string Settings_BadgeShape => "Un distintivo tiene hasta tres letras o dígitos.";
    public string Settings_ColourAuto => "Automático";
    public string Settings_ColourN => "Color {0}";
    public string Settings_PairedReach => "vinculado: {0}@{1}";
}
