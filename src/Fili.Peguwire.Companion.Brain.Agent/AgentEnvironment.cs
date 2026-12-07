using System.Collections;
using System.Security.Cryptography;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>
/// The agent's environment (05 § The BR1 child): an allow-list of what the agent needs to run and to find
/// its own sign-in and configuration (the system's path, home, locale and temporary folder), plus the run
/// marker the app adds. Nothing else of the app's: no pipe key (that reaches only the helper, through the
/// MCP configuration), no <c>HC_*</c>, no <c>SSH_ASKPASS</c>, no key Peguwire holds. The person's own
/// <c>ANTHROPIC_API_KEY</c> passes only for an API-key launch profile; Peguwire never stores it.
/// </summary>
public static class AgentEnvironment
{
    /// <summary>The run marker: a random id per agent process, not a secret, read only by the sweep (<see cref="RunRecords"/>).</summary>
    public const string RunMarker = "PEGUWIRE_COMPANION_RUN";

    /// <summary>The variables that may pass, compared without case (Windows' names are not case-sensitive).</summary>
    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        // Both systems
        "PATH", "HOME", "LANG", "LANGUAGE", "LC_ALL", "LC_CTYPE", "TZ", "TMPDIR", "TEMP", "TMP", "CLAUDE_CONFIG_DIR",
        // Windows
        "PATHEXT", "SystemRoot", "SystemDrive", "windir", "ComSpec", "USERPROFILE", "HOMEDRIVE", "HOMEPATH",
        "APPDATA", "LOCALAPPDATA", "ProgramData", "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432",
        "CommonProgramFiles", "PROCESSOR_ARCHITECTURE", "NUMBER_OF_PROCESSORS", "OS", "USERNAME", "USERDOMAIN",
        // Linux
        "USER", "LOGNAME", "SHELL", "XDG_RUNTIME_DIR", "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME",
    };

    /// <summary>The variable that only an API-key launch profile passes on.</summary>
    public const string ApiKey = "ANTHROPIC_API_KEY";

    /// <summary>A new run marker.</summary>
    public static string NewMarker() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    /// <summary>The agent's environment from <paramref name="from"/> (the app's own, or a test's).</summary>
    public static Dictionary<string, string> For(IDictionary from, string marker, bool apiKeyProfile)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (DictionaryEntry entry in from)
        {
            if (entry.Key is not string name || entry.Value is not string value)
                continue;
            if (Allowed.Contains(name) || (apiKeyProfile && string.Equals(name, ApiKey, StringComparison.OrdinalIgnoreCase)))
                result[name] = value;
        }
        result[RunMarker] = marker;
        return result;
    }
}
