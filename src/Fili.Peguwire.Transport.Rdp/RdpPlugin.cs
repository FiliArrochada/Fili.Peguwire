using System.Runtime.Versioning;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace Fili.Peguwire.Transport.Rdp;

/// <summary>
/// Peguwire's plug-in for mstsc (<c>Fili.Peguwire.Transport.Rdp.Plugin</c>, a native DLL that
/// <c>build/pack.cs</c> puts in <c>rdp/</c> beside the app). mstsc loads it at start from this Windows
/// user's add-in key, which names the DLL's path; no administrator and no COM registration. It is
/// copied out of the app's folder first, to a folder named by its hash, as mstsc keeps it loaded
/// while open, and an update must be free to replace the app's own files.
/// </summary>
public static class RdpPlugin
{
    /// <summary>The plug-in's file name (the plug-in project's assembly name).</summary>
    public const string FileName = "PeguwireRdp.dll";

    /// <summary>mstsc's add-in key for it, under HKEY_CURRENT_USER.</summary>
    internal const string AddInKey = @"Software\Microsoft\Terminal Server Client\Default\AddIns\Peguwire";

    static readonly Lock Gate = new();
    static bool? _registered;

    /// <summary>The plug-in shipped beside the app.</summary>
    public static string Shipped => Path.Combine(AppContext.BaseDirectory, "rdp", FileName);

    /// <summary>
    /// Makes sure mstsc loads the plug-in (once a run): copies it out and points the add-in key at the
    /// copy. False where it cannot: not Windows, or a build without the plug-in (a developer's; pack.cs
    /// ships it). A Remote Desktop window already open loads it only when started again.
    /// </summary>
    public static bool EnsureRegistered()
    {
        lock (Gate)
        {
            if (_registered is { } known)
                return known;
            _registered = OperatingSystem.IsWindows() && Register(Shipped,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "PeguwireRdp"));
            return _registered.Value;
        }
    }

    /// <summary>Copies <paramref name="source"/> into <paramref name="root"/> and points the add-in key at it; false when there is none to copy.</summary>
    [SupportedOSPlatform("windows")]
    internal static bool Register(string source, string root, string key = AddInKey)
    {
        if (!File.Exists(source))
            return false;
        try
        {
            var bytes = File.ReadAllBytes(source);
            var folder = Path.Combine(root, Convert.ToHexStringLower(SHA256.HashData(bytes))[..16]);
            var target = Path.Combine(folder, FileName);
            if (!File.Exists(target))
            {
                Directory.CreateDirectory(folder);
                var part = target + ".part";
                File.WriteAllBytes(part, bytes);
                File.Move(part, target, overwrite: true);
            }

            using (var addIn = Registry.CurrentUser.CreateSubKey(key))
                addIn.SetValue("Name", target);
            RemoveOld(root, folder);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    /// <summary>
    /// Whether a Remote Desktop window (mstsc) is open in this session without the plug-in loaded: it
    /// started before the plug-in was set up, and only a new one loads it. False when none is open, or
    /// every one has it; also when a window's modules cannot be read (never a wrong hint).
    /// </summary>
    public static bool WindowWithoutPlugin()
    {
        if (!OperatingSystem.IsWindows())
            return false;
        int session;
        using (var self = System.Diagnostics.Process.GetCurrentProcess())
            session = self.SessionId;
        var windows = new List<IReadOnlyList<string>?>();
        foreach (var mstsc in System.Diagnostics.Process.GetProcessesByName("mstsc"))
        {
            using (mstsc)
            {
                try
                {
                    if (mstsc.SessionId != session)
                        continue;
                    windows.Add([.. mstsc.Modules.Cast<System.Diagnostics.ProcessModule>().Select(m => m.ModuleName)]);
                }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    // Gone meanwhile, or not ours to read.
                    windows.Add(null);
                }
            }
        }

        return AnyWithoutPlugin(windows);
    }

    /// <summary>
    /// Given each open window's loaded modules (null where they could not be read): true when one was
    /// read and has no <see cref="FileName"/>. Any copy counts, an older one included: it still works.
    /// </summary>
    internal static bool AnyWithoutPlugin(IEnumerable<IReadOnlyList<string>?> windows) =>
        windows.Any(modules => modules is not null && !modules.Contains(FileName, StringComparer.OrdinalIgnoreCase));

    /// <summary>Earlier copies, unless an open mstsc still holds one (it goes next time).</summary>
    static void RemoveOld(string root, string keep)
    {
        foreach (var folder in Directory.EnumerateDirectories(root))
        {
            if (string.Equals(Path.GetFullPath(folder), Path.GetFullPath(keep), StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
