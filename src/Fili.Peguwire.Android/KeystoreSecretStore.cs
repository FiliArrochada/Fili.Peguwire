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
sealed class KeystoreSecretStore(string folder) : ISecretStore
{
    const string Store = "AndroidKeyStore", Alias = "peguwire-secrets", Transformation = "AES/GCM/NoPadding";

    public void Save(string id, string secret)
    {
        var cipher = Cipher.GetInstance(Transformation)!;
        cipher.Init(CipherMode.EncryptMode, Key());
        var sealedBytes = cipher.DoFinal(Encoding.UTF8.GetBytes(secret))!;
        var iv = cipher.GetIV()!;
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(PathOf(id), [(byte)iv.Length, .. iv, .. sealedBytes]);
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

    static IKey Key()
    {
        var keyStore = KeyStore.GetInstance(Store)!;
        keyStore.Load(null);
        if (keyStore.GetKey(Alias, null) is IKey existing)
            return existing;
        var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, Store)!;
        generator.Init(new KeyGenParameterSpec.Builder(Alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)!
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!
            .SetKeySize(256)!
            .Build());
        return generator.GenerateKey()!;
    }
}
