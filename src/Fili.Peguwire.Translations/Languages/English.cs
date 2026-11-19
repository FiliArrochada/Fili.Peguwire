namespace Fili.Peguwire.Translations.Languages;

/// <summary>English: the source language, and the fallback for any other.</summary>
/// <remarks>The members live in <c>English/</c>, one file per initial letter; this part declares the contract.</remarks>
public partial class English : ITranslations
{
    public string Iso6392 => "eng";

    public string DisplayName => "English";

    public string CultureName => "en";

    public string FlagCountry => "gb";
}
