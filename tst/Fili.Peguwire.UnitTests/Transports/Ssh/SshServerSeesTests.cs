using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Ssh.Host;
using Xunit;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Windows Firewall's verdict on SSH from a network, and what sshd's log says of a device while its code
/// waits (docs/design/26): what tells "never reached the server" from "reached it and was turned away".
/// </summary>
public class SshServerSeesTests
{
    static readonly FirewallProfile On = new(On: true, BlockAllInbound: false, AllowByDefault: false);

    // As Windows' OpenSSH installs it: TCP 22, sshd only, Private only, from anyone.
    static readonly FirewallRule OpenSshPrivate = new(true, true, true, 6, "22", @"C:\Windows\System32\OpenSSH\sshd.exe", WindowsFirewall.PrivateProfile, "*");

    static FirewallJudgment Judge(int profile, params FirewallRule[] rules) => WindowsFirewall.Judge(On, rules, profile, 22);

    [Fact]
    public void OpenSshs_own_rule_lets_in_private_networks_only()
    {
        Assert.Equal(FirewallVerdict.Open, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate).Verdict);
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PublicProfile, OpenSshPrivate).Verdict);
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.DomainProfile, OpenSshPrivate).Verdict);
    }

    [Fact]
    public void A_rule_counts_only_when_it_is_on_inbound_and_about_sshd_on_its_port()
    {
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate with { Enabled = false }).Verdict);
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate with { Inbound = false }).Verdict);
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate with { Protocol = 17 }).Verdict);
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate with { LocalPorts = "2222" }).Verdict);
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate with { Application = @"C:\Tools\other.exe" }).Verdict);
        Assert.Equal(FirewallVerdict.Open, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate with { LocalPorts = "20-25,80", Protocol = 256, Application = null }).Verdict);
        Assert.Equal(FirewallVerdict.Open, Judge(WindowsFirewall.PublicProfile, OpenSshPrivate with { Profiles = 0x7FFFFFFF, LocalPorts = "*" }).Verdict);
    }

    [Theory]
    [InlineData("22-30", FirewallVerdict.Open)]
    [InlineData("10-22", FirewallVerdict.Open)]
    [InlineData("23-30", FirewallVerdict.Closed)]
    [InlineData("10-21", FirewallVerdict.Closed)]
    [InlineData("80, 22", FirewallVerdict.Open)]
    public void A_port_range_takes_in_both_its_ends(string ports, FirewallVerdict expected) =>
        Assert.Equal(expected, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate with { LocalPorts = ports }).Verdict);

    [Fact]
    public void A_block_for_everyone_wins_and_a_limited_allow_names_who()
    {
        var block = OpenSshPrivate with { Allow = false };
        var some = OpenSshPrivate with { RemoteAddresses = "LocalSubnet" };

        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate, block).Verdict);
        Assert.Equal(FirewallVerdict.Open, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate, block with { RemoteAddresses = "203.0.113.0/24" }).Verdict);
        Assert.Equal(new FirewallJudgment(FirewallVerdict.OpenFromSome, "LocalSubnet"), Judge(WindowsFirewall.PrivateProfile, some));
    }

    [Fact]
    public void A_packaged_apps_or_another_services_rule_says_nothing_about_sshd()
    {
        // As a stock Windows 11 read it: Win32WebViewHost's capability rule allows any protocol on any port from anyone, on every
        // profile, with no package id to read, only an owner; it let no SSH connection in.
        var webViewHost = new FirewallRule(true, true, true, 256, "", null, 0x7FFFFFFF, "*", Owner: "S-1-5-18");
        var addedByHand = webViewHost with { Owner = null };
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PublicProfile, webViewHost).Verdict);
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PublicProfile, addedByHand with { Package = "S-1-15-2-1310292540-1029022339" }).Verdict);
        Assert.Equal(FirewallVerdict.Closed, Judge(WindowsFirewall.PublicProfile, addedByHand with { Service = "Spooler" }).Verdict);
        Assert.Equal(FirewallVerdict.Open, Judge(WindowsFirewall.PublicProfile, addedByHand with { Service = "sshd" }).Verdict);
        Assert.Equal(FirewallVerdict.Open, Judge(WindowsFirewall.PublicProfile, addedByHand with { Package = "", Owner = "" }).Verdict);
        Assert.Equal(FirewallVerdict.Open, Judge(WindowsFirewall.PrivateProfile, OpenSshPrivate, webViewHost with { Allow = false }).Verdict);
    }

    [Fact]
    public void The_profiles_switches_come_before_any_rule()
    {
        Assert.Equal(FirewallVerdict.Off, WindowsFirewall.Judge(On with { On = false }, [], WindowsFirewall.PublicProfile, 22).Verdict);
        Assert.Equal(FirewallVerdict.Closed, WindowsFirewall.Judge(On with { BlockAllInbound = true }, [OpenSshPrivate], WindowsFirewall.PrivateProfile, 22).Verdict);
        Assert.Equal(FirewallVerdict.Open, WindowsFirewall.Judge(On with { AllowByDefault = true }, [], WindowsFirewall.PublicProfile, 22).Verdict);
    }

    [Fact]
    public void Windows_firewall_rules_can_be_read_without_elevation()
    {
        if (!OperatingSystem.IsWindows())
            return;

        Assert.NotNull(WindowsFirewall.Read(WindowsFirewall.PrivateProfile));
    }

    static readonly DateTimeOffset At = new(2026, 12, 2, 18, 0, 46, TimeSpan.Zero);

    [Theory]
    [InlineData("Accepted publickey for zoe from 192.0.2.98 port 51234 ssh2: ED25519 SHA256:abc", "192.0.2.98", SshdOutcome.LetIn)]
    [InlineData("Failed publickey for zoe from 192.0.2.98 port 51234 ssh2", "192.0.2.98", SshdOutcome.KeyRefused)]
    [InlineData("Connection closed by authenticating user zoe 192.0.2.98 port 51234 [preauth]", "192.0.2.98", SshdOutcome.KeyRefused)]
    [InlineData("Invalid user bob from 2001:db8::5 port 40022", "2001:db8::5", SshdOutcome.UnknownAccount)]
    [InlineData("Connection closed by 192.0.2.98 port 51234 [preauth]", "192.0.2.98", SshdOutcome.Reached)]
    [InlineData("Connection reset by 192.0.2.98 port 51234 [preauth]", "192.0.2.98", SshdOutcome.Reached)]
    public void An_sshd_line_says_where_an_attempt_came_from_and_how_it_went(string line, string from, SshdOutcome outcome) =>
        Assert.Equal(new SshdAttempt(At, from, outcome), SshdEvents.Parse(At, line));

    [Theory]
    [InlineData("Connection closed by authenticating user zoe 127.0.0.1 port 50000 [preauth]")]
    [InlineData("Accepted publickey for zoe from ::1 port 50000 ssh2")]
    [InlineData("Server listening on 0.0.0.0 port 22.")]
    [InlineData("Authentication refused: bad ownership or modes for file C:/Users/zoe/.ssh/authorized_keys")]
    public void This_computers_own_checks_and_lines_naming_no_machine_are_no_attempt(string line) =>
        Assert.Null(SshdEvents.Parse(At, line));

    [Fact]
    public void The_program_name_in_front_of_a_line_is_taken_off()
    {
        Assert.Equal("Accepted publickey for zoe", SshdEvents.Unprefixed("sshd: Accepted publickey for zoe\r\nmore"));
        Assert.Equal("Invalid user bob", SshdEvents.Unprefixed("sshd[412]: Invalid user bob"));
    }

    // As Windows' OpenSSH 9.8 and later writes them to its event log.
    [Theory]
    [InlineData("sshd-session: Accepted publickey for zoe from 192.0.2.98 port 51234 ssh2: ED25519 SHA256:abc", SshdOutcome.LetIn)]
    [InlineData("sshd-session: user: zoe: Read error from remote host 192.0.2.98 port 51234: Connection reset [postauth]", SshdOutcome.LetIn)]
    [InlineData("sshd-session: user: zoe: Disconnected from 192.0.2.98 port 51234 [postauth]", SshdOutcome.LetIn)]
    [InlineData("sshd-session: user: zoe: Connection closed by authenticating user zoe 192.0.2.98 port 51234 [preauth]", SshdOutcome.KeyRefused)]
    [InlineData("sshd-session: user: (null): Connection closed by 192.0.2.98 port 51234 [preauth]", SshdOutcome.Reached)]
    [InlineData("sshd-session: banner exchange: Connection from 192.0.2.98 port 51234: Connection aborted", SshdOutcome.Reached)]
    public void A_newer_servers_event_says_how_an_attempt_went(string text, SshdOutcome outcome) =>
        Assert.Equal(new SshdAttempt(At, "192.0.2.98", outcome), SshdEvents.Parse(At, SshdEvents.Unprefixed(text)));

    [Fact]
    public void The_latest_attempt_is_said_and_nothing_at_all_warns_only_after_a_while()
    {
        var refused = new SshdAttempt(At, "192.0.2.98", SshdOutcome.KeyRefused);
        var time = At.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.CurrentCulture);

        Assert.Null(SshPairingMethod.Note(null, TimeSpan.FromMinutes(5)));
        Assert.Null(SshPairingMethod.Note([], SshPairingMethod.NothingAfter - TimeSpan.FromSeconds(1)));
        Assert.Equal(new AddressNote(Tr.Pair_ServerSawNothing, true), SshPairingMethod.Note([], SshPairingMethod.NothingAfter));
        Assert.Equal(new AddressNote(Fmt(Tr.Pair_ServerSawRefused, "192.0.2.98", time), true),
            SshPairingMethod.Note([new SshdAttempt(At.AddSeconds(-5), "192.0.2.98", SshdOutcome.Reached), refused], TimeSpan.Zero));
        Assert.Equal(new AddressNote(Fmt(Tr.Pair_ServerSawLetIn, "192.0.2.98", time), false),
            SshPairingMethod.Note([refused with { Outcome = SshdOutcome.LetIn }], TimeSpan.Zero));
        Assert.Equal(new AddressNote(Fmt(Tr.Pair_ServerSawUnknown, "192.0.2.98", time), true),
            SshPairingMethod.Note([refused with { Outcome = SshdOutcome.UnknownAccount }], TimeSpan.Zero));
        Assert.Equal(new AddressNote(Fmt(Tr.Pair_ServerSawReached, "192.0.2.98", time), false),
            SshPairingMethod.Note([refused with { Outcome = SshdOutcome.Reached }], TimeSpan.Zero));
    }
}
