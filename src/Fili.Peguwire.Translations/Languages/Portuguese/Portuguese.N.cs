namespace Fili.Peguwire.Translations.Languages;

public partial class Portuguese
{
    public string NewTerminal_Program => "Programa";
    public string NewTerminal_Shell => "Shell";
    public string NewTerminal_Template => "Modelo";
    public string NewTerminal_TemplateNote => "Um modelo do Herdr Core: um papel de agente guardado nesse computador. Inicia o comando do modelo e envia as suas instruções, com a tarefa, como primeira mensagem.";
    public string NewTerminal_NoTemplatesNote => "Ainda não há modelos nesse computador: crie um com Novo modelo (+).";
    public string NewTerminal_Task => "Tarefa";
    public string NewTerminal_TaskHint => "opcional: enviada com as instruções do modelo";
    public string NewTerminal_Command => "Comando";
    public string NewTerminal_Computer => "Computador";
    public string NewTerminal_CommandHint => "executado pela shell da máquina";
    public string NewTerminal_Folder => "Pasta";
    public string NewTerminal_FolderNote => "Uma pasta nessa máquina. Vazia, o Herdr Core escolhe uma lá.";
    public string NewTerminal_AsAdministrator => "Executar como administrador";
    public string NewTerminal_AsAdministratorNote => "Escreve sudo na nova shell. No Windows, ative o sudo em Definições › Sistema › Para programadores, no modo Inline; o Windows pede então a confirmação no ecrã desse computador.";
    public string NewTerminal_AsAdministratorUnknown => "O terminal arrancou, mas não como administrador: não foi possível saber a tempo qual é a sua shell.";
    public string NewTerminal_Name => "Nome";
    public string NewTerminal_NameHint => "opcional: a-z 0-9 - _ .";
    public string NewTerminal_Workspace => "Área de trabalho";
    public string NewTerminal_Start => "Iniciar";
    public string Notice_NothingToCopy => "Nada selecionado para copiar.";
    public string Notice_ClipboardBusy => "Não foi possível usar a área de transferência: outro programa tem-na aberta. Tente de novo.";
    public string Notice_Recent => "Mensagens recentes";
    public string Notice_Dismiss => "Fechar";
    public string Notice_NotStarted => "O Herdr Core não iniciou o terminal.";
    public string Notice_RemovedNotByUs => "{0} terminais em {1} foram removidos, e não pelo Peguwire: {2}. Foi o Herdr Core ou outro programa.";
    public string Notice_NotResumable => "Não é possível iniciar {0} de novo: o agente nunca disse em que sessão estava, por isso começaria uma nova. Inicie o agente você mesmo se é isso que quer.";
    public string Notice_UnsafeCommand => "O Peguwire não consegue escrever com segurança na shell o comando que inicia {0}: um argumento tem um carácter que essa shell leria como mais do que texto. Nada foi escrito nem iniciado.";
    public string Notice_EndedNotRemoved => "{0} foi terminado mas ainda não acabou, por isso continua na lista. Remova-o quando acabar.";
    public string Notice_NothingNeedsYou => "Nada requer ação.";
    public string Notice_SharedTree => "A trabalhar ao mesmo tempo na mesma pasta de trabalho: {0}. As edições de um podem sobrescrever as do outro.";
    public string Notice_MayBeStuck => "{0} pode estar preso: a mesma chamada de ferramenta continua a falhar.";
    public string Notice_NoNewWindow => "Não foi possível abrir uma janela nova: {0}";
    public string Notice_MaxPanes => "Uma área de trabalho mostra no máximo {0} painéis.";
    public string NewTerminal_NameError => "1 a 32 de a-z 0-9 - _ .";
}
