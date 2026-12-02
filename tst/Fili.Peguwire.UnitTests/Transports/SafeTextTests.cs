using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Relay;
using Fili.Peguwire.Transport.Ssh;
using Fili.Peguwire.Transport.Web;
using Xunit;

namespace Fili.Peguwire.UnitTests.Transports;

/// <summary>A pairing code's names and address come from whoever made it: nothing in them may forge a log line or hide what it says.</summary>
public class SafeTextTests
{
    public static TheoryData<string> Hidden => ["a\nb", "a\r\nb", "a\u001b[31mb", "a‮b", "a⁦b", "a\u0000b", "a" + (char)0x2028 + "b"];

    [Theory]
    [MemberData(nameof(Hidden))]
    public void A_control_character_or_direction_mark_is_not_plain_and_is_shown_as_a_question_mark(string text)
    {
        Assert.False(SafeText.IsPlain(text, 100));
        var shown = SafeText.OneLine(text);
        Assert.True(SafeText.IsPlain(shown, 100));
        Assert.StartsWith("a?", shown);
        Assert.EndsWith("b", shown);
    }

    [Fact]
    public void Plain_text_stays_as_it_is_and_a_long_one_is_cut()
    {
        Assert.True(SafeText.IsPlain("Zoé's desk", 100));
        Assert.False(SafeText.IsPlain(new string('a', 101), 100));
        Assert.Equal("Zoé's desk", SafeText.OneLine("Zoé's desk"));
        Assert.Equal("abc…", SafeText.OneLine("abcdef", 3));
    }

    [Theory]
    [InlineData("192.0.2.23", true)]
    [InlineData("desk.local", true)]
    [InlineData("fe80::1", true)]
    [InlineData("desk local", false)]
    [InlineData("desk/../x", false)]
    [InlineData("desk\nINFO forged", false)]
    [InlineData("", false)]
    public void A_host_is_a_name_or_an_address_and_nothing_else(string host, bool ok) => Assert.Equal(ok, SafeText.IsHost(host));

    static SshCode Ssh() => new("desk", "192.0.2.23", 22, "zoe", "ssh-ed25519 AAAAC3Nza", "-----BEGIN OPENSSH PRIVATE KEY-----\nx\n-----END OPENSSH PRIVATE KEY-----", "a1b2");

    [Fact]
    public void An_ssh_code_with_a_line_break_in_any_shown_part_is_no_code()
    {
        Assert.NotNull(SshCode.Parse(Ssh().ToLink()));
        Assert.Null(SshCode.Parse((Ssh() with { Name = "desk\n12:00:00 WARN forged" }).ToLink()));
        Assert.Null(SshCode.Parse((Ssh() with { Host = "192.0.2.23\r\n" }).ToLink()));
        Assert.Null(SshCode.Parse((Ssh() with { User = "zoe‮" }).ToLink()));
        Assert.Null(SshCode.Parse((Ssh() with { Id = "a1\u001b" }).ToLink()));
        Assert.Null(SshCode.Parse((Ssh() with { HostKey = "ssh-ed25519 AAAA\nx" }).ToLink()));
    }

    [Fact]
    public void A_web_or_relay_code_with_a_hidden_character_in_its_name_is_no_code()
    {
        var fingerprint = new string('A', 64);
        var token = new string('t', DeviceTokens.MinLength);
        var web = new WebCode("desk", "192.0.2.23", 7443, fingerprint, token, "w1");
        Assert.NotNull(WebCode.Parse(web.ToLink()));
        Assert.Null(WebCode.Parse((web with { Name = "desk‮" }).ToLink()));
        Assert.Null(WebCode.Parse((web with { Host = "bad host" }).ToLink()));

        var relay = new RelayCode("desk", "wss://relay.example.org", "room-1234567890abcdef", fingerprint, token, "r1");
        Assert.NotNull(RelayCode.Parse(relay.ToLink()));
        Assert.Null(RelayCode.Parse((relay with { Name = "desk\r\nINFO" }).ToLink()));
    }
}
