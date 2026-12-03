namespace Fili.Peguwire.Translations.Languages;

public partial class Portuguese
{
    public string Terminal_NeedsYou => "requer ação";
    public string Terminal_NeedsYouKind => "requer ação · {0}";
    public string Terminal_Working => "a trabalhar";
    public string Terminal_WorkingProgress => "a trabalhar · {0} %";
    public string Terminal_Done => "concluído";
    public string Terminal_Idle => "inativo";
    public string Terminal_Unread => "por ler";
    public string Terminal_Kept => "mantido";
    public string Terminal_StartedBy => "iniciado por {0}";
    public string Terminal_SharesTree => "Partilha a pasta de trabalho com {0}: as edições de um podem sobrescrever as do outro.";
    public string Terminal_MayBeStuck => "Pode estar preso: a mesma chamada de ferramenta falhou {0} vezes neste turno.";
    public string Terminal_SharesTreeWorking => "A trabalhar ao mesmo tempo que {0}, na mesma pasta de trabalho: as edições de um podem sobrescrever as do outro.";
    public string Terminal_Started => "iniciou {0}";
    public string Theme_System => "Sistema";
    public string Theme_Light => "Claro";
    public string Theme_Dark => "Escuro";
    public string Theme_HighContrast => "Alto contraste";
    public string Template_New => "Novo modelo";
    public string Template_Edit => "Editar modelo";
    public string Template_Description => "Descrição";
    public string Template_DescriptionNote => "Uma linha, mostrada sob o nome em Novo terminal.";
    public string Template_Command => "Comando";
    public string Template_CommandNote => "O programa que o agente executa, com as suas opções e modelo, como claude --model opus.";
    public string Template_Instructions => "Instruções";
    public string Template_InstructionsNote => "Enviadas ao agente como primeira mensagem, com a tarefa.";
    public string Template_NameError => "1 a 32 de a-z 0-9 - _ ., a começar por uma letra ou um algarismo";
    public string Template_NameTaken => "Esse computador já tem um modelo chamado {0}: edite-o.";
    public string Template_SavedAs => "Guardado como {0} nesse computador.";
    public string Template_NoFolder => "Não foi possível saber onde esse computador guarda os modelos.";
    public string Template_NoFrontmatter => "Este ficheiro de modelo não tem frontmatter (tem de começar por ---), por isso não pode ser editado aqui.";
}
