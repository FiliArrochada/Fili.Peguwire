using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Ssh;

namespace Fili.Peguwire.UnitTests;

public class PairingTests
{
    static SshCode Code() => new("desk", "192.0.2.20", 22, "ana", "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIExample",
        "-----BEGIN OPENSSH PRIVATE KEY-----\nb3BlbnNzaC1rZXktdjEAAAAA\n-----END OPENSSH PRIVATE KEY-----\n", "p-4f2a");

    [Theory]
    [InlineData("mine", "theirs", "mine")]
    [InlineData(null, "theirs", "theirs")]
    [InlineData(null, "", "default")] // an empty HC_SESSION names none
    [InlineData("", null, "default")]
    [InlineData(null, null, "default")]
    public void A_way_in_serves_the_session_set_else_the_one_hc_session_names_else_default(string? set, string? hcSession, string served) =>
        Assert.Equal(served, Common.HcSession.Of(new HerdrNet.HerdrOptions { Session = set }, hcSession));

    [Fact]
    public void A_pairing_link_carries_everything_and_reads_back()
    {
        var link = Code().ToLink();

        Assert.StartsWith("peguwire-pair:1:ssh:", link);
        Assert.DoesNotContain("=", link); // URL-safe: a QR scanner hands it over whole
        Assert.Equal(Code(), SshCode.Parse(link));
    }

    [Fact]
    public void A_pasted_link_may_be_broken_over_lines()
    {
        var link = Code().ToLink();

        Assert.Equal(Code(), SshCode.Parse($"  {link[..30]}\n{link[30..60]} \r\n{link[60..]}\n"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("peguwire-pair:2:e30")] // a newer format
    [InlineData("peguwire-pair:1:ssh:not base64!")]
    [InlineData("peguwire-pair:1:ssh:e30")] // {}: every part missing
    [InlineData("peguwire-pair:1:e30")]     // no kind
    [InlineData("peguwire-pair:1:relay:e30")] // a kind this build cannot read
    public void Anything_else_is_no_pairing(string? text) => Assert.Null(SshCode.Parse(text));

    [Fact]
    public void A_link_without_a_real_key_or_host_key_is_refused()
    {
        Assert.Null(SshCode.Parse((Code() with { Key = "secret" }).ToLink()));
        Assert.Null(SshCode.Parse((Code() with { HostKey = "AAAA" }).ToLink()));
        Assert.Null(SshCode.Parse((Code() with { Port = 0 }).ToLink()));
    }

    [Fact]
    public void The_phone_keeps_the_machine_without_its_key()
    {
        var machine = Code().ToMachine();

        Assert.Equal(new PairedMachine("desk", "192.0.2.20", 22, "ana", "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIExample", "p-4f2a", SshCode.Kind), machine);
        Assert.DoesNotContain("PRIVATE", System.Text.Json.JsonSerializer.Serialize(machine));
    }

    [Fact]
    public void A_link_and_a_saved_computer_say_their_kind()
    {
        Assert.StartsWith("peguwire-pair:1:ssh:", Code().ToLink());
        Assert.Equal("ssh", PairingLink.KindOf(Code().ToLink()));

        var dir = Directory.CreateTempSubdirectory("peguwire-kinds-").FullName;
        try
        {
            var file = Path.Combine(dir, "settings.json");
            var store = new Settings.SettingsStore(file);
            store.Update(s => s with { Computers = [Code().ToMachine()] });

            Assert.Contains("\"kind\": \"ssh\"", File.ReadAllText(file));
            Assert.Equal(SshCode.Kind, Assert.Single(new Settings.SettingsStore(file).Current.Computers!).Kind);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
