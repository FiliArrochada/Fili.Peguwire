using Fili.Peguwire.Companion;
using Fili.Peguwire.Companion.Brains;
using Fili.Peguwire.Settings;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests.Companion;

/// <summary>BR3's server and BR2's provider on their own, without the panel: what they keep and what they tell it.</summary>
public sealed class ModelServerViewModelTests : IDisposable
{
    readonly TempFolder _dir = new();
    readonly SettingsStore _settings;

    public ModelServerViewModelTests() => _settings = new SettingsStore(Path.Combine(_dir.Path, "settings.json"));

    public void Dispose() => _dir.Dispose();

    static FakeBrain Idle(string kind) => new(kind, true, (_, _, _, _) => Task.FromResult(new BrainAnswer(BrainFailure.None, "hi")));

    [Fact]
    public void A_server_waits_for_a_turn_to_end_and_the_panel_hears_each_set_and_removal_but_no_refusal()
    {
        var (busy, messages, heard) = (true, new List<string>(), new List<IBrain?>());
        var server = new ModelServerViewModel((address, _) => address.StartsWith("https://", StringComparison.Ordinal) ? Idle(BrainKinds.Server) : null,
            _settings, () => busy, messages.Add, heard.Add) { Address = "https://models.example/v1", Model = "m" };

        server.Use();
        Assert.Equal(Tr.Companion_Busy, messages[^1]);
        Assert.Null(server.Brain);
        Assert.Null(_settings.Current.CompanionServer);
        Assert.Empty(heard);

        busy = false;
        server.Use();
        Assert.NotNull(server.Brain);
        Assert.Same(server.Brain, Assert.Single(heard));
        Assert.Equal(new CompanionServer("https://models.example/v1", "m"), _settings.Current.CompanionServer);

        server.Address = "ftp://models.example/v1";
        server.Use();
        Assert.Equal(Tr.Companion_ServerRefused, messages[^1]);
        Assert.Single(heard); // a refusal changes nothing the panel shows

        server.Address = "";
        server.Use();
        Assert.Null(server.Brain);
        Assert.Equal(2, heard.Count);
        Assert.Null(heard[^1]);
        Assert.Equal(Tr.Companion_ServerRemoved, messages[^1]);
    }

    [Fact]
    public void A_key_is_kept_only_once_its_provider_is_made_and_the_panel_hears_only_that()
    {
        var (secrets, messages, heard) = (new MemorySecrets(), new List<string>(), new List<IBrain?>());
        var keyed = new KeyedProviderViewModel((address, model, key) => Fili.Peguwire.Companion.Brain.OpenAi.ModelBrain.Make(BrainKinds.Keyed, address, model, key),
            secrets, _settings, () => false, messages.Add, heard.Add) { Address = "http://models.example/v1", Model = "small", Key = "canary" };

        keyed.Use();
        Assert.Equal(Tr.Companion_KeyedRefused, messages[^1]); // a key only over HTTPS (FR-29)
        Assert.Empty(secrets.Kept);
        Assert.Empty(heard);
        Assert.Equal("canary", keyed.Key); // kept in the field to correct the address

        keyed.Address = "https://models.example/v1";
        keyed.Use();
        Assert.Equal("canary", secrets.Kept[KeyedProviderViewModel.KeyId]);
        Assert.Same(keyed.Brain, Assert.Single(heard));
        Assert.NotNull(keyed.Brain);
        Assert.Equal("", keyed.Key);
        Assert.True(keyed.KeySaved);
        Assert.Equal(Tr.Companion_KeyedSet, messages[^1]);
    }
}
