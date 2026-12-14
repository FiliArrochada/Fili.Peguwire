namespace Fili.Peguwire.Translations.Languages;

public partial class English
{
    public string Bridge_Usage => "Usage: Fili.Peguwire.Desktop bridge <computer>. Carries Herdr Core's connection to a computer paired here, for hc machine add --via.";
    public string Bridge_NoComputer => "No computer called {0} is paired here. Paired: {1}.";
    public string Bridge_NoneJoined => "none";
    public string Bridge_OnlyConnect => "Through Peguwire, {0} runs only Herdr Core's connection: hc can read, send and run there, but not copy hc over or run other commands (hc machine update, for one).";
    public string Bridge_NotLinked => "This computer's terminals may not reach {0}: allow it in Peguwire first, under that computer in Pair.";
    public string Bridge_NoStore => "This computer has no safe place for pairing keys, so no computer is paired here.";
}
