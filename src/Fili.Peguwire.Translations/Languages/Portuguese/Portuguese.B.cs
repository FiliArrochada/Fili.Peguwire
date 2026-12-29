namespace Fili.Peguwire.Translations.Languages;

public partial class Portuguese
{
    public string Bridge_Usage => "Utilização: Fili.Peguwire.Desktop bridge <computador>. Leva a ligação do Herdr Core a um computador emparelhado aqui, para hc machine add --via.";
    public string Bridge_NoComputer => "Nenhum computador chamado {0} está emparelhado aqui. Emparelhados: {1}.";
    public string Bridge_NoneJoined => "nenhum";
    public string Bridge_OnlyConnect => "Pelo Peguwire, {0} só executa a ligação do Herdr Core: o hc pode ler, enviar e executar lá, mas não copiar o hc nem executar outros comandos (hc machine update, por exemplo).";
    public string Bridge_NotLinked => "Os terminais deste computador não podem chegar a {0}: autorize-o primeiro no Peguwire, debaixo desse computador em Emparelhar.";
    public string Bridge_NoStore => "Este computador não tem onde guardar em segurança as chaves de emparelhamento, por isso não há computadores emparelhados aqui.";
    public string Board_Open => "Quadro";
    public string Board_Title => "Quadro: {0}";
    public string Board_Agents => "Agentes";
    public string Board_AgentsNote => "Cada linha tem as palavras do próprio agente.";
    public string Board_NoTask => "Sem linha de tarefa";
    public string Board_ShowAgent => "Mostrar {0}";
    public string Board_Lanes => "Faixas";
    public string Board_NoLanes => "Sem faixas";
    public string Board_NoOne => "Ninguém";
    public string Board_RoleHeldBy => "{0}, com {1}";
    public string Board_RoleUnheld => "{0}, sem ninguém";
    public string Board_HolderEnded => "{0}, terminado";
    public string Board_Queued => "Em fila";
    public string Board_QueuedFor => "Em fila para {0}";
    public string Board_GivenTo => "Entregue a {0}";
    public string Board_Checks => "Próximas verificações";
    public string Board_NoChecks => "Sem verificações";
    public string Board_DueNow => "Agora";
    public string Board_DueAt => "Prevista para {0}";
    public string Board_Waits => "À sua espera";
    public string Board_NoWaits => "Nada à sua espera";
    public string Board_Grants => "Autorizações, como o líder as escreveu";
    public string Board_GrantsNote => "Escrito por um agente. Não prova que o disse: confirme nesse terminal.";
    public string Board_NoGrants => "Sem autorizações";
    public string Board_GrantUntil => "Até {0}";
    public string Board_GrantEnded => "Terminou {0}";
    public string Board_Written => "Faixas e verificações escritas {0} por {1}";
    public string Board_Leases => "Reservas";
    public string Board_LeasesNote => "Os agentes revezam-se nestes recursos por si; o Peguwire não para nada por uma reserva.";
    public string Board_NoLeases => "Sem reservas";
    public string Board_LeaseFree => "Livre";
    public string Board_LeaseHeld => "{0}, até {1}";
    public string Board_LeaseHeldEnded => "{0} terminou, reservado até {1}: o que lançou pode ainda estar a correr";
    public string Board_LeaseWaiting => "À espera: {0}";
}
