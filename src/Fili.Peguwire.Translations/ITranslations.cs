using Fili.Peguwire.Translations.Interfaces;

namespace Fili.Peguwire.Translations;

/// <summary>One language: every user-facing string, plus enough to name itself.</summary>
/// <remarks>
/// Strongly typed rather than resource files, so the compiler enforces completeness: adding a member
/// to <see cref="IMessages"/> breaks every language that has not translated it, which is exactly when
/// you want to find out. A missing resource entry is found by someone seeing a blank label.
/// </remarks>
public interface ITranslations : IMessages
{
    /// <summary>ISO 639-2 code: <c>eng</c>, <c>por</c>, <c>spa</c>, <c>fra</c>.</summary>
    string Iso6392 { get; }

    /// <summary>The language's name in that language, for the picker.</summary>
    string DisplayName { get; }

    /// <summary>The culture whose number and case rules apply, e.g. <c>pt-PT</c>.</summary>
    string CultureName { get; }
}
