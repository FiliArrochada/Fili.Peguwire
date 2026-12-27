using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Fili.Peguwire.Companion.Brain.Agent;

/// <summary>Why a companion folder was refused: a typed reason, never a path or a name in words.</summary>
public enum FolderRefusal
{
    None,

    /// <summary>The folder itself is a link (the folders above it are the person's own, links or not).</summary>
    Link,

    /// <summary>The folder belongs to another user.</summary>
    NotOwned,

    /// <summary>Its access could not be made user-only.</summary>
    NotUserOnly,

    /// <summary>The agent's folder holds something (a settings or instruction file would load).</summary>
    NotEmpty,

    /// <summary>An instruction file sits in a folder above it (Claude Code may read those).</summary>
    InstructionsAbove,

    /// <summary>It could not be made or read: a full or read-only disk, or something else in its place.</summary>
    NotMade,
}

/// <summary>
/// Folders only this user can reach (05 § The BR1 child): made, or made again, user-only, and refused when
/// they are links or another user's.
/// <list type="bullet">
/// <item><b>Windows:</b> owned by the current user, with a protected access list allowing that user alone.</item>
/// <item><b>Linux:</b> mode 0700, set every time: only the owner (or root) may change a mode, so another
/// user's folder fails here.</item>
/// </list>
/// </summary>
public static class UserOnlyFolder
{
    // Stryker disable all : a static table, built once per test process, which mutant switching cannot reach
    /// <summary>The instruction files Claude Code reads from a project folder and its ancestors.</summary>
    public static readonly string[] InstructionFiles = ["CLAUDE.md", "CLAUDE.local.md", Path.Combine(".claude", "CLAUDE.md")];

    // Stryker disable all : a static table, built once per test process, which mutant switching cannot reach
    /// <summary>The instruction folder Claude Code reads beside them (every file in it is a rule).</summary>
    public static readonly string RulesFolder = Path.Combine(".claude", "rules");

    /// <summary>
    /// Whether a folder above <paramref name="path"/> holds an instruction file or a rules folder. In the home
    /// folder <c>.claude</c> is Claude Code's own user folder, not a project's, so only its top-level files count
    /// there (whether user memory loads under <c>--setting-sources project</c> is observed live, 14 § 1c).
    /// </summary>
    public static bool InstructionsAbove(string path)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        for (var dir = Directory.GetParent(Path.GetFullPath(path)); dir is not null; dir = dir.Parent)
        {
            var isHome = home.Length > 0 && string.Equals(Path.TrimEndingDirectorySeparator(dir.FullName), Path.TrimEndingDirectorySeparator(home),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
            if (!isHome && Directory.Exists(Path.Combine(dir.FullName, RulesFolder)))
                return true;
            foreach (var name in InstructionFiles)
                if ((!isHome || !name.StartsWith(".claude", StringComparison.Ordinal)) && File.Exists(Path.Combine(dir.FullName, name)))
                    return true;
        }
        return false;
    }

    /// <summary>
    /// Makes <paramref name="path"/> user-only; <see cref="FolderRefusal.None"/> when it is. A folder that cannot be
    /// made is a refusal, never an exception: the desktop asks for one at every start.
    /// </summary>
    public static FolderRefusal Ensure(string path)
    {
        try
        {
            var info = Directory.CreateDirectory(path);
            if (info.LinkTarget is not null || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return FolderRefusal.Link;
            return OperatingSystem.IsWindows() ? Windows(info) : Unix(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return FolderRefusal.NotMade;
        }
    }

    /// <summary>
    /// The agent's own folder: user-only, empty, and with no instruction file in any folder above it (R2
    /// observed none loading, without a positive control, so the check stays: 14 § 1a).
    /// </summary>
    public static FolderRefusal EnsureAgentFolder(string path)
    {
        if (Ensure(path) is not FolderRefusal.None and var refused)
            return refused;
        if (Directory.EnumerateFileSystemEntries(path).Any())
            return FolderRefusal.NotEmpty;
        return InstructionsAbove(path) ? FolderRefusal.InstructionsAbove : FolderRefusal.None;
    }

    [SupportedOSPlatform("windows")]
    static FolderRefusal Windows(DirectoryInfo info)
    {
        var me = WindowsIdentity.GetCurrent().User!;
        var current = info.GetAccessControl();
        if (current.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner || owner != me)
            return FolderRefusal.NotOwned;
        if (!IsUserOnly(current, me))
        {
            // Only the access list is written: the owner is already this user, and writing it again needs the
            // take-ownership right, which an owner holds only where a rule grants it (a folder that gives users
            // Modify, not full control, refuses it).
            var security = new DirectorySecurity();
            security.AddAccessRule(new FileSystemAccessRule(me, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            try
            {
                info.SetAccessControl(security);
            }
            catch (UnauthorizedAccessException)
            {
                return FolderRefusal.NotUserOnly;
            }
            if (!IsUserOnly(info.GetAccessControl(), me))
                return FolderRefusal.NotUserOnly;
        }
        return FolderRefusal.None;
    }

    /// <summary>Protected from inheritance, and every allowing rule is this user's.</summary>
    [SupportedOSPlatform("windows")]
    internal static bool IsUserOnly(DirectorySecurity security, SecurityIdentifier me) =>
        security.AreAccessRulesProtected
        && security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
            .All(r => r.AccessControlType == AccessControlType.Deny || r.IdentityReference == me);

    [UnsupportedOSPlatform("windows")]
    static FolderRefusal Unix(string path)
    {
        const UnixFileMode userOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        try
        {
            File.SetUnixFileMode(path, userOnly);
        }
        catch (UnauthorizedAccessException)
        {
            return FolderRefusal.NotOwned;
        }
        return File.GetUnixFileMode(path) == userOnly ? FolderRefusal.None : FolderRefusal.NotUserOnly;
    }
}
