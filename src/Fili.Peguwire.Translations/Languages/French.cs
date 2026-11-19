namespace Fili.Peguwire.Translations.Languages;

/// <summary>French: a no-break space goes before : ; ? and !, as French typesetting has it.</summary>
/// <remarks>The members live in <c>French/</c>, one file per initial letter; this part declares the contract.</remarks>
public partial class French : ITranslations
{
    public string Iso6392 => "fra";

    public string DisplayName => "Français";

    public string CultureName => "fr-FR";

    public string FlagCountry => "fr";
}
