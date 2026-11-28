using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace Fili.Peguwire.HcConnect;

/// <summary>
/// Runs a program as this user without the administrator's rights (Windows, ADR-0022). Windows' SSH
/// server gives an administrator's login the full, elevated token (UAC filters only interactive
/// logons), and a Herdr Core started from it labels its pipe High integrity: the person's own desktop
/// cannot reach it until it stops. The token made here is the one UAC would have given: Administrators
/// deny-only, the fewest privileges, Medium integrity, owned by and open to the user, and reported as
/// not elevated, which is what Herdr Core asks.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class Unelevated
{
    /// <summary>Whether this process runs elevated, as Herdr Core itself tells (<c>TokenElevation</c>).</summary>
    public static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return GetTokenInformation(identity.Token, TokenElevation, out var elevated, sizeof(int), out _) && elevated != 0;
    }

    /// <summary>
    /// Starts <paramref name="program"/> with <paramref name="arguments"/> on an unelevated copy of this
    /// process's token, with no window and nothing of this process's input or output, and waits up to
    /// <paramref name="wait"/>. Its exit code; null when it is still running then. Throws
    /// <see cref="Win32Exception"/> when the token or the process cannot be made.
    /// </summary>
    public static int? Run(string program, IReadOnlyList<string> arguments, TimeSpan wait)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var token = Restricted(identity.Token);
        try
        {
            Lower(token, identity.User!);
            var startup = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
            var line = new StringBuilder(CommandLine(program, arguments));
            if (!CreateProcessAsUser(token, program, line, IntPtr.Zero, IntPtr.Zero, false, CreateNoWindow, IntPtr.Zero, null,
                    ref startup, out var process))
                throw new Win32Exception();
            CloseHandle(process.Thread);
            try
            {
                if (WaitForSingleObject(process.Process, (uint)Math.Clamp(wait.TotalMilliseconds, 0, uint.MaxValue - 1)) != 0)
                    return null;
                return GetExitCodeProcess(process.Process, out var code) ? (int)code : null;
            }
            finally
            {
                CloseHandle(process.Process);
            }
        }
        finally
        {
            CloseHandle(token);
        }
    }

    /// <summary>
    /// A restricted copy of <paramref name="own"/> made the way UAC makes its filtered token
    /// (<c>LUA_TOKEN</c>, the most privileges dropped, Administrators and "local account and member of
    /// Administrators" deny-only), which Windows then reports as not elevated. An SSH login's token has no
    /// filtered twin to borrow (its elevation type is the default, with no linked token), and a Safer
    /// "normal user" token still reports elevated: Herdr Core, seeing that, labels its pipe High, which a
    /// Medium token may not set (seen: ERROR_PRIVILEGE_NOT_HELD).
    /// </summary>
    static IntPtr Restricted(IntPtr own)
    {
        using var administrators = new NativeSid(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
        using var localAdministrator = new NativeSid(new SecurityIdentifier("S-1-5-114"));
        SidAndAttributes[] denyOnly = [new() { Sid = administrators.Pointer }, new() { Sid = localAdministrator.Pointer }];
        if (!CreateRestrictedToken(own, DisableMaxPrivilege | LuaToken, (uint)denyOnly.Length, denyOnly, 0, IntPtr.Zero, 0, IntPtr.Zero, out var token))
            throw new Win32Exception();
        return token;
    }

    /// <summary>
    /// Medium integrity, the user as owner and a default DACL open to the user and SYSTEM only: what
    /// the token would carry had UAC made it. Left as they were, Administrators (deny-only now) would
    /// own every object the program makes, and the program could not open its own children.
    /// </summary>
    static void Lower(IntPtr token, SecurityIdentifier user)
    {
        using var medium = new NativeSid(new SecurityIdentifier("S-1-16-8192"));
        var label = new TokenMandatoryLabel { Sid = medium.Pointer, Attributes = GroupIntegrity };
        if (!SetTokenInformation(token, TokenIntegrityLevel, ref label, Marshal.SizeOf<TokenMandatoryLabel>() + medium.Length))
            throw new Win32Exception();

        using var owner = new NativeSid(user);
        var ownerInfo = owner.Pointer;
        if (!SetTokenInformation(token, TokenOwner, ref ownerInfo, IntPtr.Size))
            throw new Win32Exception();

        var acl = new RawAcl(GenericAcl.AclRevision, 2);
        acl.InsertAce(0, new CommonAce(AceFlags.None, AceQualifier.AccessAllowed, GenericAll, user, false, null));
        acl.InsertAce(1, new CommonAce(AceFlags.None, AceQualifier.AccessAllowed, GenericAll, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), false, null));
        var bytes = new byte[acl.BinaryLength];
        acl.GetBinaryForm(bytes, 0);
        var aclPointer = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, aclPointer, bytes.Length);
            var dacl = aclPointer;
            if (!SetTokenInformation(token, TokenDefaultDacl, ref dacl, IntPtr.Size))
                throw new Win32Exception();
        }
        finally
        {
            Marshal.FreeHGlobal(aclPointer);
        }
    }

    /// <summary>A command line as the C runtime splits it again (CommandLineToArgvW's rules).</summary>
    internal static string CommandLine(string program, IEnumerable<string> arguments) =>
        string.Join(' ', new[] { program }.Concat(arguments).Select(Quote));

    static string Quote(string argument)
    {
        if (argument.Length > 0 && !argument.Any(c => c is ' ' or '\t' or '"'))
            return argument;
        var quoted = new StringBuilder("\"");
        var slashes = 0;
        foreach (var c in argument)
        {
            if (c == '\\')
            {
                slashes++;
                continue;
            }

            // Backslashes before a quote are doubled, and the quote escaped; elsewhere they stay as they are.
            quoted.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
            slashes = 0;
        }

        return quoted.Append('\\', slashes * 2).Append('"').ToString();
    }

    /// <summary>A SID copied into unmanaged memory, for the token calls that take one by pointer.</summary>
    sealed class NativeSid : IDisposable
    {
        public NativeSid(SecurityIdentifier sid)
        {
            var bytes = new byte[sid.BinaryLength];
            sid.GetBinaryForm(bytes, 0);
            Length = bytes.Length;
            Pointer = Marshal.AllocHGlobal(bytes.Length);
            Marshal.Copy(bytes, 0, Pointer, bytes.Length);
        }

        public IntPtr Pointer { get; }

        public int Length { get; }

        public void Dispose() => Marshal.FreeHGlobal(Pointer);
    }

    const uint DisableMaxPrivilege = 0x1;
    const uint LuaToken = 0x4;
    const int TokenOwner = 4;
    const int TokenDefaultDacl = 6;
    const int TokenElevation = 20;
    const int TokenIntegrityLevel = 25;
    const uint GroupIntegrity = 0x20;
    const int GenericAll = 0x10000000;
    const uint CreateNoWindow = 0x08000000;

    [StructLayout(LayoutKind.Sequential)]
    struct SidAndAttributes
    {
        public IntPtr Sid;
        public uint Attributes;
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool CreateRestrictedToken(IntPtr existing, uint flags, uint disableCount, SidAndAttributes[] disable,
        uint deleteCount, IntPtr delete, uint restrictCount, IntPtr restrict, out IntPtr token);

    [StructLayout(LayoutKind.Sequential)]
    struct TokenMandatoryLabel
    {
        public IntPtr Sid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo
    {
        public int Size;
        public string? Reserved, Desktop, Title;
        public int X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute, Flags;
        public short ShowWindow, Reserved2;
        public IntPtr Reserved3, StdInput, StdOutput, StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInformation
    {
        public IntPtr Process, Thread;
        public int ProcessId, ThreadId;
    }

    // DllImport, not LibraryImport: that one needs unsafe code in the whole project.
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool GetTokenInformation(IntPtr token, int infoClass, out int value, int length, out int returned);

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool SetTokenInformation(IntPtr token, int infoClass, ref TokenMandatoryLabel value, int length);

    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool SetTokenInformation(IntPtr token, int infoClass, ref IntPtr value, int length);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CreateProcessAsUser(IntPtr token, string application, StringBuilder commandLine, IntPtr processAttributes,
        IntPtr threadAttributes, bool inheritHandles, uint flags, IntPtr environment, string? directory, ref StartupInfo startup,
        out ProcessInformation information);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetExitCodeProcess(IntPtr process, out uint code);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr handle);
}
