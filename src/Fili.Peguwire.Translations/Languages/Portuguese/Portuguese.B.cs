namespace Fili.Peguwire.Translations.Languages;

public partial class Portuguese
{
    public string Bridge_Usage => "Utilização: Fili.Peguwire.Desktop bridge <computador>. Leva a ligação do Herdr Core a um computador emparelhado aqui, para hc machine add --via.";
    public string Bridge_NoComputer => "Nenhum computador chamado {0} está emparelhado aqui. Emparelhados: {1}.";
    public string Bridge_NoneJoined => "nenhum";
    public string Bridge_OnlyConnect => "Pelo Peguwire, {0} só executa a ligação do Herdr Core: o hc pode ler, enviar e executar lá, mas não copiar o hc nem executar outros comandos (hc machine update, por exemplo).";
    public string Bridge_NotLinked => "Os terminais deste computador não podem chegar a {0}: autorize-o primeiro no Peguwire, debaixo desse computador em Emparelhar.";
    public string Bridge_NoStore => "Este computador não tem onde guardar em segurança as chaves de emparelhamento, por isso não há computadores emparelhados aqui.";
}
