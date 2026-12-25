using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// Where a desktop keeps the keys of computers it joined (docs/design/17): the operating system's own
/// store, never a plain file. Windows: DPAPI. Linux: the desktop keyring through <c>secret-tool</c>.
/// macOS: none yet, so a Mac does not join.
/// </summary>
public static class DesktopSecretStores
{
    /// <summary>This platform's store, or null when it has none (joining is then not offered).</summary>
    public static ISecretStore? For(string folder)
    {
        if (OperatingSystem.IsWindows())
            return new DpapiSecretStore(folder);
        if (OperatingSystem.IsLinux() && SecretToolStore.IsAvailable())
            return new OneLineSecretStore(new SecretToolStore());
        return null;
    }

    /// <summary>Pairing ids are short hex; anything else never names a file or reaches a command line.</summary>
    internal static string Checked(string id) =>
        id.Length is > 0 and <= 64 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            ? id
            : throw new InvalidOperationException("Not a pairing id.");
}

/// <summary>
/// Windows: each key encrypted with DPAPI for the current user (only this account on this machine can
/// read it back), one file per pairing beside the settings.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiSecretStore(string folder) : ISecretStore
{
    // Ties the ciphertext to this use: another program decrypting DPAPI blobs of this user still needs it.
    static readonly byte[] Purpose = "Peguwire pairing key"u8.ToArray();

    string PathOf(string id) => Path.Combine(folder, DesktopSecretStores.Checked(id) + ".key");

    public void Save(string id, string secret)
    {
        Directory.CreateDirectory(folder);
        var sealedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), Purpose, DataProtectionScope.CurrentUser);
        var path = PathOf(id);
        File.WriteAllBytes(path + ".new", sealedBytes);
        File.Move(path + ".new", path, overwrite: true);
    }

    public string? Load(string id)
    {
        var path = PathOf(id);
        if (!File.Exists(path))
            return null;
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), Purpose, DataProtectionScope.CurrentUser));
        }
        catch (CryptographicException)
        {
            return null; // another account's, or this account's DPAPI keys were reset: pair again
        }
    }

    public void Delete(string id)
    {
        var path = PathOf(id);
        if (File.Exists(path))
            File.Delete(path);
    }
}

/// <summary>
/// Linux: the desktop keyring (GNOME Keyring, KWallet's Secret Service…) through <c>secret-tool</c>
/// (libsecret). The key goes in on standard input, never on a command line, and always through
/// <see cref="OneLineSecretStore"/>: an unencrypted GNOME keyring loses itself to a secret on several lines.
/// </summary>
public sealed class SecretToolStore : ISecretStore
{
    const string Tool = "secret-tool";

    public static bool IsAvailable() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries)
            .Any(dir => File.Exists(Path.Combine(dir, Tool)));

    public void Save(string id, string secret)
    {
        var (code, _, error) = Run(secret, "store", "--label", $"Peguwire pairing {DesktopSecretStores.Checked(id)}", "app", "peguwire", "pairing", id);
        if (code != 0)
            throw new InvalidOperationException(error.Length > 0 ? error.Trim() : $"{Tool} exited with {code}");
    }

    public string? Load(string id)
    {
        var (code, output, _) = Run(null, "lookup", "app", "peguwire", "pairing", DesktopSecretStores.Checked(id));
        return code == 0 && output.Length > 0 ? output : null;
    }

    public void Delete(string id) => Run(null, "clear", "app", "peguwire", "pairing", DesktopSecretStores.Checked(id));

    static (int Code, string Output, string Error) Run(string? input, params string[] args)
    {
        var start = new ProcessStartInfo(Tool)
        {
            WorkingDirectory = Common.ChildFolder.Path,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{Tool} did not start");
        if (input is not null)
            process.StandardInput.Write(input);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromSeconds(30)))
        {
            // A keyring that waits for an unlock prompt nobody answers: give up rather than hang pairing.
            // This ends only secret-tool, which this code started (ADR-0009 is about programs in terminals).
            process.Kill();
            return (-1, "", $"{Tool} did not answer");
        }

        return (process.ExitCode, output.Result, error.Result);
    }
}
