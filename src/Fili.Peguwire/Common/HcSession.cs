using HerdrNet;

namespace Fili.Peguwire.Common;

/// <summary>Which Herdr Core session a way in serves.</summary>
public static class HcSession
{
    /// <summary>
    /// The session in <paramref name="options"/>, else the one <c>HC_SESSION</c> names, else <c>default</c>. An
    /// empty value names none, as everywhere else that reads <c>HC_SESSION</c>.
    /// </summary>
    public static string Of(HerdrOptions options) => Of(options, Environment.GetEnvironmentVariable("HC_SESSION"));

    /// <summary><see cref="Of(HerdrOptions)"/> with <c>HC_SESSION</c> given.</summary>
    internal static string Of(HerdrOptions options, string? hcSession) =>
        options.Session is { Length: > 0 } set ? set
        : hcSession is { Length: > 0 } env ? env
        : "default";
}
