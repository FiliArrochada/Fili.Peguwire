using System.Text;
using Fili.Peguwire.Transport;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using Android.Security.Keystore;

namespace Fili.Peguwire.Android;

/// <summary>
/// Secrets encrypted with an AES key that lives in the Android Keystore and never leaves it: only
/// the ciphertext (with its IV) is written, in the app's private files. Uninstalling the app or
/// clearing its data removes both.
/// </summary>
/// <param name="folder">Where the sealed files go.</param>
/// <param name="alias">The Keystore key's name (frozen once published: another name cannot open what it sealed).</param>
/// <param name="unlockedOnly">
/// The key opens only while the phone is unlocked (Android 9 and later; older phones lack the setting). Fixed when
/// the key is made: changing it for an alias already made has no effect.
/// </param>
sealed class KeystoreSecretStore(string folder, string alias = "peguwire-secrets", bool unlockedOnly = false) : ISecretStore
{
    const string Store = "AndroidKeyStore", Transformation = "AES/GCM/NoPadding";

    public void Save(string id, string secret)
    {
        var cipher = Cipher.GetInstance(Transformation)!;
        cipher.Init(CipherMode.EncryptMode, Key());
        var sealedBytes = cipher.DoFinal(Encoding.UTF8.GetBytes(secret))!;
        var iv = cipher.GetIV()!;
        Directory.CreateDirectory(folder);
        // Written beside it, then moved over it: a write that fails (a full disk) leaves the key that was there.
        var path = PathOf(id);
        File.WriteAllBytes(path + ".new", new[] { (byte)iv.Length }.Concat(iv).Concat(sealedBytes).ToArray());
        File.Move(path + ".new", path, overwrite: true);
    }

    public string? Load(string id)
    {
        if (!File.Exists(PathOf(id)))
            return null;
        try
        {
            var bytes = File.ReadAllBytes(PathOf(id));
            var ivLength = bytes[0];
            var cipher = Cipher.GetInstance(Transformation)!;
            cipher.Init(CipherMode.DecryptMode, Key(), new GCMParameterSpec(128, bytes[1..(1 + ivLength)]));
            return Encoding.UTF8.GetString(cipher.DoFinal(bytes[(1 + ivLength)..])!);
        }
        catch (Exception e) when (e is GeneralSecurityException or IOException or IndexOutOfRangeException)
        {
            return null; // the Keystore key is gone (a restore onto another device): pair again
        }
    }

    public void Delete(string id) => File.Delete(PathOf(id));

    string PathOf(string id) => Path.Combine(folder, new string(id.Where(char.IsLetterOrDigit).ToArray()) + ".bin");

    IKey Key()
    {
        var keyStore = KeyStore.GetInstance(Store)!;
        keyStore.Load(null);
        if (keyStore.GetKey(alias, null) is IKey existing)
            return existing;
        var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, Store)!;
        var spec = new KeyGenParameterSpec.Builder(alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)!
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!
            .SetKeySize(256)!;
        if (unlockedOnly && OperatingSystem.IsAndroidVersionAtLeast(28))
            spec.SetUnlockedDeviceRequired(true);
        generator.Init(spec.Build());
        return generator.GenerateKey()!;
    }
}
