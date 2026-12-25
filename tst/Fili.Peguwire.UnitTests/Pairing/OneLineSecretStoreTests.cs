using Fili.Peguwire.Pairing;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.UnitTests;

public sealed class OneLineSecretStoreTests
{
    const string Key = "-----BEGIN OPENSSH PRIVATE KEY-----\nb3BlbnNzaC1rZXktdjEAAAAA\nÀ quoi bon ?\n-----END OPENSSH PRIVATE KEY-----\n";

    sealed class Keyring : ISecretStore
    {
        public readonly Dictionary<string, string> Kept = new();
        public int Saves;
        public bool Locked;

        public void Save(string id, string secret)
        {
            if (Locked)
                throw new InvalidOperationException("secret-tool did not answer");
            Saves++;
            Kept[id] = secret;
        }

        public string? Load(string id) => Kept.TryGetValue(id, out var s) ? s : null;

        public void Delete(string id) => Kept.Remove(id);
    }

    [Fact]
    public void A_key_on_several_lines_is_kept_on_one_and_read_back_as_it_was()
    {
        var keyring = new Keyring();
        var store = new OneLineSecretStore(keyring);

        store.Save("ab12", Key);

        var kept = keyring.Kept["ab12"];
        Assert.StartsWith(OneLineSecretStore.Mark, kept);
        Assert.DoesNotContain('\n', kept);
        Assert.DoesNotContain('\r', kept);
        Assert.Equal(Key, store.Load("ab12"));
    }

    [Fact]
    public void An_old_key_on_several_lines_is_read_and_rewritten_on_one_line_once()
    {
        var keyring = new Keyring();
        keyring.Kept["ab12"] = Key;
        var store = new OneLineSecretStore(keyring);

        Assert.Equal(Key, store.Load("ab12"));
        Assert.Equal(OneLineSecretStore.Encode(Key), keyring.Kept["ab12"]);

        Assert.Equal(Key, store.Load("ab12"));
        Assert.Equal(1, keyring.Saves);
    }

    [Fact]
    public void An_old_key_is_still_given_when_the_rewrite_fails_and_rewritten_on_a_later_read()
    {
        var keyring = new Keyring { Locked = true };
        keyring.Kept["ab12"] = Key;
        var store = new OneLineSecretStore(keyring);

        Assert.Equal(Key, store.Load("ab12"));
        Assert.Equal(Key, keyring.Kept["ab12"]);

        keyring.Locked = false;
        Assert.Equal(Key, store.Load("ab12"));
        Assert.Equal(OneLineSecretStore.Encode(Key), keyring.Kept["ab12"]);
    }

    [Fact]
    public void Nothing_kept_reads_as_none_and_a_damaged_one_line_key_is_not_guessed_at()
    {
        var keyring = new Keyring();
        var store = new OneLineSecretStore(keyring);
        Assert.Null(store.Load("ab12"));

        keyring.Kept["ab12"] = OneLineSecretStore.Mark + "not base64!";
        Assert.Null(store.Load("ab12"));
        Assert.Equal(0, keyring.Saves);

        keyring.Kept["cd34"] = OneLineSecretStore.Encode(Key) + "\n"; // a lookup that ends the line
        Assert.Equal(Key, store.Load("cd34"));

        store.Delete("cd34");
        Assert.False(keyring.Kept.ContainsKey("cd34"));
    }
}
