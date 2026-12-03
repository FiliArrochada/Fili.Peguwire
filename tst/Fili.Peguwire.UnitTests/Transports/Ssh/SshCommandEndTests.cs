using Fili.Peguwire.Connection;
using Fili.Peguwire.Localization;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
using Fili.Peguwire.Transport.Ssh;
using HerdrNet;
using HerdrNet.Transport;
using Microsoft.Extensions.Options;
using Xunit;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// hc connect (or the helper an administrator's key runs) ending on a paired computer: its stderr and
/// exit status reach the banner, in words, where before only "closed before answering hello" did.
/// </summary>
[Collection(nameof(LanguageSwitch))]
public sealed class SshCommandEndTests
{
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    static Stream Ending(int? status, string stderr, byte[]? output = null) =>
        new SshCarrier.ChannelStream(null, null, new MemoryStream(output ?? []), new MemoryStream(), null, () => (status, stderr));

    [Fact]
    public async Task A_failed_command_says_its_last_words_and_exit_status_when_its_output_ends()
    {
        await using var stream = Ending(127, "warning: something first\r\nsh: 1: hc: not found\n");

        var failure = await Assert.ThrowsAsync<HerdrCommandException>(() => stream.ReadAsync(new byte[16], TestContext.Current.CancellationToken).AsTask());

        Assert.Equal(127, failure.ExitCode);
        Assert.Equal(["warning: something first", "sh: 1: hc: not found"], failure.Output.Split(Environment.NewLine));
        // The message reaches logs: no words from the computer in it.
        Assert.Equal("hc connect ended with exit code 127.", failure.Message);
    }

    [Fact]
    public async Task Output_is_read_as_ever_and_a_clean_exit_is_only_an_end()
    {
        await using var data = Ending(1, "never asked", "{}"u8.ToArray());
        Assert.Equal(2, await data.ReadAsync(new byte[16], TestContext.Current.CancellationToken));

        await using var clean = Ending(0, "");
        Assert.Equal(0, await clean.ReadAsync(new byte[16], TestContext.Current.CancellationToken));
        await using var unknown = Ending(null, "");
        Assert.Equal(0, await unknown.ReadAsync(new byte[16], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_failure_comes_out_of_the_handshake_as_itself()
    {
        var failure = await Assert.ThrowsAsync<HerdrCommandException>(() =>
            HerdrConnection.ConnectAsync(new StreamTransport(Ending(127, "sh: 1: hc: not found")), cancellationToken: TestContext.Current.CancellationToken)
                .WaitAsync(Timeout, TestContext.Current.CancellationToken));

        Assert.Equal(127, failure.ExitCode);
    }

    [Fact]
    public void A_paired_computers_banner_says_it_in_the_apps_language_with_its_own_hint()
    {
        var paired = new ConnectionProfile("desk", "") { Paired = new PairedMachine("desk", "192.0.2.23", 22, "zoe", "ssh-ed25519 AAAA", "a1", SshCode.Kind) };
        var options = new HerdrOptions();
        var dir = Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("n"));
        var vm = new ConnectionViewModel(new ConnectionSupervisor(options), Options.Create(options), new SettingsStore(Path.Combine(dir, "settings.json")),
            new InlineDispatcher(), new ActiveConnection(paired));
        // Lost after connecting: HerdrNet wraps it.
        var lost = new HerdrConnectionException("Lost the connection to ssh 192.0.2.23:22: hc connect ended with exit code 127.",
            new HerdrCommandException("hc connect ended with exit code 127.", "sh: 1: hc: not found", 127));

        try
        {
            Localizer.Instance.SetLanguage("por");
            vm.Show(new HerdrConnectionStateChange(HerdrConnectionState.Disconnected, lost, 1, null));

            Assert.Equal("O comando chegou a desk, mas o hc não foi encontrado lá. O Herdr Core ainda está instalado lá, onde estava quando este "
                + "dispositivo foi emparelhado? Se mudou de sítio, emparelhe este dispositivo de novo a partir desse computador. "
                + "O comando disse: “sh: 1: hc: not found”", vm.Banner);
        }
        finally
        {
            Localizer.Instance.SetLanguage("eng");
        }
    }
}
