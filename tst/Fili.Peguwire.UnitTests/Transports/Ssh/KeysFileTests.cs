using Fili.Peguwire.Transport.Ssh.Host;

namespace Fili.Peguwire.UnitTests.Transports.Ssh;

/// <summary>Unpairing takes out only the device's own lines, and never leaves the keys file cut short.</summary>
public sealed class KeysFileTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("peguwire-keys-").FullName;

    [Fact]
    public void Unpairing_takes_out_the_devices_lines_and_leaves_every_other_byte()
    {
        var text = "ssh-ed25519 AAAA mine@laptop\r\n\r\n"
            + "restrict,command=\"hc connect\" ssh-ed25519 BBBB peguwire-device:a1:Phone\r\n"
            + "# a note\r\n"
            + "restrict,command=\"hc connect\" ssh-ed25519 CCCC peguwire-device:b2:Tablet\r\n"
            + "ssh-rsa DDDD old-key";

        var kept = SshPairingMethod.WithoutDevice(text, "a1");

        Assert.Equal("ssh-ed25519 AAAA mine@laptop\r\n\r\n# a note\r\n"
            + "restrict,command=\"hc connect\" ssh-ed25519 CCCC peguwire-device:b2:Tablet\r\n"
            + "ssh-rsa DDDD old-key", kept);
        // An id that only starts the same is another device.
        Assert.Equal(text, SshPairingMethod.WithoutDevice(text, "a"));
    }

    [Fact]
    public void A_keys_file_that_cannot_be_written_stays_as_it_was()
    {
        var path = Path.Combine(_dir, "authorized_keys");
        const string before = "ssh-ed25519 AAAA mine@laptop\nrestrict ssh-ed25519 BBBB peguwire-device:a1:Phone\n";
        File.WriteAllText(path, before);
        // The new file cannot be made where it goes (a folder holds its name): as a full disk would fail it.
        Directory.CreateDirectory(path + ".peguwire-new");

        // As Unpair's caller catches it: IOException, or UnauthorizedAccessException on Windows.
        var failed = Record.Exception(() => SshPairingMethod.ReplaceKeysFile(path, "ssh-ed25519 AAAA mine@laptop\n"));
        Assert.True(failed is IOException or UnauthorizedAccessException, failed?.GetType().Name ?? "nothing thrown");

        Assert.Equal(before, File.ReadAllText(path));
    }

    [Fact]
    public void A_replaced_keys_file_keeps_its_mode()
    {
        var path = Path.Combine(_dir, "authorized_keys");
        File.WriteAllText(path, "ssh-ed25519 AAAA mine@laptop\nrestrict ssh-ed25519 BBBB peguwire-device:a1:Phone\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        SshPairingMethod.ReplaceKeysFile(path, "ssh-ed25519 AAAA mine@laptop\n");

        Assert.Equal("ssh-ed25519 AAAA mine@laptop\n", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".peguwire-new"));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
    }

    [Fact]
    public void A_byte_order_mark_stays_and_none_is_added()
    {
        var withMark = Path.Combine(_dir, "with");
        var without = Path.Combine(_dir, "without");
        var text = "ssh-ed25519 AAAA mine@laptop\nrestrict ssh-ed25519 BBBB peguwire-device:a1:Phone\n";
        File.WriteAllText(withMark, text, new System.Text.UTF8Encoding(true));
        File.WriteAllText(without, text, new System.Text.UTF8Encoding(false));

        foreach (var path in new[] { withMark, without })
            SshPairingMethod.ReplaceKeysFile(path, SshPairingMethod.WithoutDevice(File.ReadAllText(path), "a1"));

        var kept = "ssh-ed25519 AAAA mine@laptop\n"u8.ToArray();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(kept).ToArray(), File.ReadAllBytes(withMark));
        Assert.Equal(kept, File.ReadAllBytes(without));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
