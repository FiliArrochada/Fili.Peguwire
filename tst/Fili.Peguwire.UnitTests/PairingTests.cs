using Fili.Peguwire.Pairing;

namespace Fili.Peguwire.UnitTests;

public class PairingTests
{
    static PairingCode Code() => new("desk", "192.168.1.20", 22, "ana", "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIExample",
        "-----BEGIN OPENSSH PRIVATE KEY-----\nb3BlbnNzaC1rZXktdjEAAAAA\n-----END OPENSSH PRIVATE KEY-----\n", "p-4f2a");

    [Fact]
    public void A_pairing_link_carries_everything_and_reads_back()
    {
        var link = Code().ToLink();

        Assert.StartsWith("peguwire-pair:1:", link);
        Assert.DoesNotContain("=", link); // URL-safe: a QR scanner hands it over whole
        Assert.Equal(Code(), PairingCode.Parse(link));
    }

    [Fact]
    public void A_pasted_link_may_be_broken_over_lines()
    {
        var link = Code().ToLink();

        Assert.Equal(Code(), PairingCode.Parse($"  {link[..30]}\n{link[30..60]} \r\n{link[60..]}\n"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("peguwire-pair:2:e30")] // a newer format
    [InlineData("peguwire-pair:1:not base64!")]
    [InlineData("peguwire-pair:1:e30")] // {}: every part missing
    public void Anything_else_is_no_pairing(string? text) => Assert.Null(PairingCode.Parse(text));

    [Fact]
    public void A_link_without_a_real_key_or_host_key_is_refused()
    {
        Assert.Null(PairingCode.Parse((Code() with { Key = "secret" }).ToLink()));
        Assert.Null(PairingCode.Parse((Code() with { HostKey = "AAAA" }).ToLink()));
        Assert.Null(PairingCode.Parse((Code() with { Port = 0 }).ToLink()));
    }

    [Fact]
    public void The_phone_keeps_the_machine_without_its_key()
    {
        var machine = Code().ToMachine();

        Assert.Equal(new PairedMachine("desk", "192.168.1.20", 22, "ana", "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIExample", "p-4f2a"), machine);
        Assert.DoesNotContain("PRIVATE", System.Text.Json.JsonSerializer.Serialize(machine));
    }
}
