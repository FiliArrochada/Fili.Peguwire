using Fili.Peguwire.Pairing;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// The devices a way in lets in with a token: recorded by the token's hash only, found by it, forgotten on
/// unpair (ADR-0019; the web gateway's list here).
/// </summary>
public sealed class TokenDeviceRosterTests : IDisposable
{
    readonly TempFolder _dir = new("peguwire-roster-");
    string File => Path.Combine(_dir.Path, "settings.json");

    TokenDeviceRoster Roster(SettingsStore settings) =>
        new(settings, s => s.WebDevices, (s, list) => s with { WebDevices = list });

    [Theory]
    [InlineData("  phone  ", "phone")]
    [InlineData("tablet", "tablet")]
    [InlineData("   ", "device")]
    [InlineData("", "device")]
    public void A_new_device_is_named_as_asked_or_device(string asked, string name) =>
        Assert.Equal(name, TokenDeviceRoster.New(asked).Name);

    [Fact]
    public void A_new_device_gets_a_short_id_and_a_token_of_its_own()
    {
        var (_, id, token) = TokenDeviceRoster.New("phone");
        var (_, other, otherToken) = TokenDeviceRoster.New("phone");

        Assert.Equal(10, id.Length);
        Assert.Matches("^[0-9a-f]{10}$", id);
        Assert.NotEqual(id, other);
        Assert.NotEqual(token, otherToken);
        Assert.True(token.Length >= 40);
    }

    [Fact]
    public void A_device_is_kept_by_its_tokens_hash_only_and_lets_in_only_that_token()
    {
        var settings = new SettingsStore(File);
        var roster = Roster(settings);

        roster.Add("d1", "phone", "secret-1");
        roster.Add("d2", "tablet", "secret-2");

        var stored = new SettingsStore(File).Current.WebDevices!;
        Assert.Equal([new TokenDevice("d1", "phone", DeviceTokens.Hash("secret-1")), new TokenDevice("d2", "tablet", DeviceTokens.Hash("secret-2"))], stored);
        Assert.DoesNotContain("secret-1", System.IO.File.ReadAllText(File));
        Assert.Equal([new PairedDevice("d1", "phone"), new PairedDevice("d2", "tablet")], roster.Devices());
        Assert.Equal("d1", roster.Authorize("secret-1"));
        Assert.Equal("d2", roster.Authorize("secret-2"));
        Assert.Null(roster.Authorize("secret-3"));
    }

    [Fact]
    public void What_is_made_with_a_device_is_written_with_it()
    {
        var settings = new SettingsStore(File);
        var relay = new TokenDevice("r1", "laptop", "hash");

        Roster(settings).Add("d1", "phone", "secret-1", s => s with { RelayDevices = [relay] });

        var stored = new SettingsStore(File).Current;
        Assert.Equal([relay], stored.RelayDevices);
        Assert.Equal("d1", Assert.Single(stored.WebDevices!).Id);
    }

    [Fact]
    public void Forgetting_a_device_stops_its_token_and_keeps_the_others()
    {
        var settings = new SettingsStore(File);
        var roster = Roster(settings);
        roster.Add("d1", "phone", "secret-1");
        roster.Add("d2", "tablet", "secret-2");

        roster.Remove("d1");

        Assert.Null(roster.Authorize("secret-1"));
        Assert.Equal("d2", roster.Authorize("secret-2"));
        Assert.Equal([new PairedDevice("d2", "tablet")], Roster(new SettingsStore(File)).Devices());
    }

    [Fact]
    public void With_no_list_yet_there_is_no_device_and_no_token_lets_in()
    {
        var settings = new SettingsStore(File);
        var roster = Roster(settings);

        Assert.Empty(roster.Devices());
        Assert.Null(roster.Authorize("secret-1"));
        roster.Remove("d1");
        Assert.Empty(roster.Devices());
    }

    public void Dispose() => _dir.Dispose();
}
