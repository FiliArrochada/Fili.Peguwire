namespace Fili.Peguwire.Translations.Languages;

public partial class Portuguese
{
    public string Handoff_Menu => "Recomeçar com passagem de testemunho…";
    public string Handoff_Title => "Recomeçar {0} com uma passagem de testemunho?";
    public string Handoff_Body => "O Peguwire escreve um pedido em {0}: que escreva o que uma nova sessão precisa de saber em {1}, na sua pasta. Quando essa vez terminar e o ficheiro lá estiver, um novo terminal inicia o mesmo agente de raiz nessa pasta e pede-lhe que leia o ficheiro.\n\n{0} continua a correr: termine-o quando já não precisar dele. O Peguwire nunca lê a passagem de testemunho.";
    public string Handoff_Saving => "Cada pedido envia agora {0} tokens; numa nova sessão, cerca de {1}.";
    public string Handoff_Confirm => "Recomeçar";
    public string Handoff_Asking => "A pedir a {0} a passagem de testemunho…";
    public string Handoff_Request => "Escreve uma passagem de testemunho para uma nova sessão no ficheiro {0} desta pasta: qual é a tarefa, o que está feito, as decisões tomadas e porquê, o que está em aberto e os próximos passos, com os ficheiros envolvidos. Escreve apenas esse ficheiro e não comeces outro trabalho.";
    public string Handoff_Read => "Lê a passagem de testemunho em {0} e continua a partir de onde parou.";
    public string Handoff_TypesFirst => "Escrito primeiro em {0}:\n{1}";
    public string Handoff_TypesCommand => "Depois, escrito no novo terminal:\n{0}";
    public string Handoff_RunsCommand => "Depois, executado no novo terminal:\n{0}";
    public string Handoff_TypesRead => "Depois, escrito no novo agente quando estiver pronto:\n{0}";
    public string Handoff_StillWorking => "{0} ainda está a escrever a passagem de testemunho, por isso nada foi iniciado. Tente de novo quando terminar.";
    public string Handoff_NotWritten => "{0} não escreveu {1}, por isso nada foi iniciado. A resposta está no seu terminal.";
    public string Handoff_CannotCheck => "O Peguwire não conseguiu verificar se {0} foi escrito, por isso nada foi iniciado.";
    public string Handoff_Started => "{0} recomeçou com a passagem de testemunho.";
    public string Handoff_ReadByHand => "{0} arrancou, mas o agente não ficou pronto a tempo: peça-lhe que leia {1}.";
    public string Handoff_NotKnown => "O Peguwire não sabe o que corre em {0}, por isso não o pode recomeçar.";
}
