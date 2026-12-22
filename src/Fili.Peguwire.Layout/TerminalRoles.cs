namespace Fili.Peguwire.Workspaces;

/// <summary>
/// A role the person gives a terminal ("lead"), so a message can be addressed to it whatever its address
/// (design 35 §4.2, D86). It rides on label <see cref="Label"/>, frozen once published, and is unique among
/// a core's live terminals; an ended terminal keeps it only so that *Start again* can carry it to the
/// terminal that replaces it. A role is resolved when it is used, never stored as an address.
/// </summary>
public static class TerminalRoles
{
    /// <summary>The label a role rides on. Frozen once published.</summary>
    public const string Label = "peguwire.role";

    /// <summary>The longest role, in characters.</summary>
    public const int MaxLength = 32;

    /// <summary>
    /// <paramref name="text"/> as a role: trimmed and lowercased, a letter then letters, digits and hyphens,
    /// at most <see cref="MaxLength"/>, and not shaped like an address (<c>t7</c>). Empty is "no role" (<c>""</c>,
    /// which removes the label); anything else is null, refused.
    /// </summary>
    public static string? Normalize(string? text)
    {
        var role = (text ?? "").Trim().ToLowerInvariant();
        if (role.Length == 0)
            return "";
        if (role.Length > MaxLength || role[0] is < 'a' or > 'z')
            return null;
        foreach (var c in role)
            if (c is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
                return null;
        // Shaped like an address (t7): a missing terminal would be taken for a role waiting for its holder.
        if (role.Length > 1 && role[0] == 't' && role.Skip(1).All(char.IsAsciiDigit))
            return null;
        return role;
    }

    /// <summary>The role <paramref name="labels"/> carry, or null.</summary>
    public static string? Of(IReadOnlyDictionary<string, string> labels) =>
        labels.GetValueOrDefault(Label) is { Length: > 0 } role ? role : null;

    /// <summary>
    /// The live terminal among <paramref name="terminals"/> that holds <paramref name="role"/>, or null. With
    /// two (set at once by two viewers), the one with the lowest address, so every viewer picks the same.
    /// </summary>
    public static T? Holder<T>(IEnumerable<T> terminals, string role, Func<T, IReadOnlyDictionary<string, string>> labels,
        Func<T, bool> live, Func<T, string> address) where T : class =>
        terminals.Where(t => live(t) && Of(labels(t)) == role)
            .OrderBy(t => address(t).Length).ThenBy(address, StringComparer.Ordinal)
            .FirstOrDefault();
}
