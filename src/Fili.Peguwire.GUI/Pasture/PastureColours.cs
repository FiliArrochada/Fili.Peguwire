namespace Fili.Peguwire.Pasture;

/// <summary>
/// What the Pasture's looks (<see cref="PastureLooks"/>) look like where code draws them: the shirt's dye.
/// The seasons show as the field's own sprites (<see cref="PastureScene.Ground"/>).
/// </summary>
public static class PastureColours
{
    /// <summary>What the shepherd wears (a dye over the farmer's undyed shirt); null: undyed, or a word this build lacks.</summary>
    public static SpriteDye? Shirt => PastureDyes.ShirtOf(PastureLooks.Shirt);
}
