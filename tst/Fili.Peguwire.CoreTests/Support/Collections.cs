namespace Fili.Peguwire.UnitTests;

// Collections that tests in both test projects join.

/// <summary>Switches the app-wide language: runs alone, so no other test sees Portuguese.</summary>
[CollectionDefinition(nameof(LanguageSwitch), DisableParallelization = true)]
public sealed class LanguageSwitch;

/// <summary>Tests that set the Pasture's looks (a static) run one at a time.</summary>
[CollectionDefinition(nameof(PastureLooksCollection), DisableParallelization = true)]
public sealed class PastureLooksCollection;
