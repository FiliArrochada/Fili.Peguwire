using System.Text;
using Fili.Peguwire.Pairing;
using HerdrNet;
using HerdrNet.Model;
using Xunit;

namespace Fili.Peguwire.UnitTests;

public sealed class ComputerLinksTests
{
    const string WindowsBridge = @"C:\Users\me\AppData\Local\PeguwireBridge\current\Fili.Peguwire.Desktop.exe";

    sealed class Linker : IMachineLinker
    {
        public List<string> Calls { get; } = [];

        public Task AddAsync(string name, string via, CancellationToken cancellationToken = default)
        {
            Calls.Add($"add {name} {via}");
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string name, CancellationToken cancellationToken = default)
        {
            Calls.Add($"rm {name}");
            return Task.CompletedTask;
        }

        public IReadOnlyList<MachineView>? Machines { get; set; } = [];

        public Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default) => Task.FromResult(Machines);
    }

    [Fact]
    public async Task The_joined_computers_this_app_linked_are_found_among_the_core_s_machines()
    {
        var linker = new Linker
        {
            Machines =
            [
                new MachineView { Name = "desk", Via = true, Target = $"\"{WindowsBridge}\" bridge \"desk\"" },
                new MachineView { Name = "laptop", Target = "me@laptop" }, // the person's own, by ssh
            ],
        };
        var links = new ComputerLinks(linker, WindowsBridge);

        Assert.Equal(["desk"], (await links.LinkedAsync(["desk", "laptop", "phone"]))!.Order().ToArray());

        linker.Machines = null; // not connected: unknown, not "none"
        Assert.Null(await links.LinkedAsync(["desk"]));
    }

    [Theory]
    [InlineData(WindowsBridge, "DESK", "\"" + WindowsBridge + "\" bridge \"DESK\"")]
    [InlineData("/opt/peguwire/Fili.Peguwire.Desktop", "my laptop", "\"/opt/peguwire/Fili.Peguwire.Desktop\" bridge \"my laptop\"")]
    public void The_bridge_and_the_computer_are_each_quoted(string bridge, string computer, string via) =>
        Assert.Equal(via, ComputerLinks.ViaFor(bridge, computer));

    [Theory]
    [InlineData("desk\"; rm -rf ~ #")]
    [InlineData("$(reboot)")]
    [InlineData("`reboot`")]
    [InlineData("desk\nreboot")]
    [InlineData(@"desk\")]
    [InlineData("  ")]
    public void A_name_either_reader_would_take_as_more_than_text_is_refused(string computer) =>
        Assert.Null(ComputerLinks.ViaFor(WindowsBridge, computer));

    [Theory]
    [InlineData(@"C:\Peguwire\")]       // the Windows splitter would read \" as a quote in the name
    [InlineData(@"\\server\share\Fili.Peguwire.Desktop.exe")] // sh would halve the doubled backslash
    [InlineData("")]
    public void A_bridge_path_either_reader_would_change_is_refused(string bridge) =>
        Assert.Null(ComputerLinks.ViaFor(bridge, "desk"));

    [Fact]
    public async Task Linking_adds_the_computer_by_its_bridge_and_unlinking_forgets_it()
    {
        var linker = new Linker();
        var links = new ComputerLinks(linker, WindowsBridge);

        await links.LinkAsync("desk");
        await links.UnlinkAsync("desk");

        Assert.Equal([$"add desk \"{WindowsBridge}\" bridge \"desk\"", "rm desk"], linker.Calls);
    }

    [Theory] // hc 0.1.21 takes 1-32 of a-z 0-9 - _ . and refuses a name shaped like a terminal id (seen live)
    [InlineData("DESKTOP-IKBU3CE", "desktop-ikbu3ce")]
    [InlineData("my laptop", "my-laptop")]
    [InlineData("Mac mini (Fili)", "mac-mini-fili")]
    [InlineData("_box.lan", "box.lan")]
    [InlineData("T7", "t7-pc")]
    [InlineData("t07x", "t07x")]
    [InlineData("a-very-long-computer-name-indeed-yes", "a-very-long-computer-name-indeed")]
    [InlineData("¿?", null)]
    public void A_link_is_named_as_hc_accepts_a_machine(string computer, string? name) =>
        Assert.Equal(name, ComputerLinks.MachineNameFor(computer));

    [Fact]
    public async Task A_computer_is_linked_and_known_under_its_machine_name()
    {
        var linker = new Linker();
        var links = new ComputerLinks(linker, WindowsBridge);

        await links.LinkAsync("DESKTOP-AB12");
        await links.UnlinkAsync("DESKTOP-AB12");

        // The bridge still asks for the computer by its own name; only hc's name changes.
        Assert.Equal([$"add desktop-ab12 \"{WindowsBridge}\" bridge \"DESKTOP-AB12\"", "rm desktop-ab12"], linker.Calls);
        Assert.True(ComputerLinks.IsLinkOf(
            new MachineView { Name = "desktop-ab12", Via = true, Target = $"\"{WindowsBridge}\" bridge \"DESKTOP-AB12\"" }, "DESKTOP-AB12"));
    }

    [Fact]
    public void A_link_is_known_as_hc_lists_it_with_its_quotes_gone()
    {
        // machine.list as hc 0.1.21 gave it for a link made with the quoted line (seen live).
        var listed = new MachineView
        {
            Name = "peguwire-win", Via = true,
            Target = @"C:\Users\dev\pgw-dev\Fili.Peguwire.Desktop.exe bridge --settings C:\Users\dev\pgw-b\settings.json peguwire-win",
        };

        Assert.True(ComputerLinks.IsLinkOf(listed, "peguwire-win"));
        Assert.False(ComputerLinks.IsLinkOf(listed, "win"));
    }

    [Fact]
    public async Task A_name_the_person_already_gave_a_machine_stays_theirs()
    {
        var linker = new Linker { Machines = [new MachineView { Name = "desk", Target = "me@desk" }] };
        var links = new ComputerLinks(linker, WindowsBridge);

        await links.LinkAsync("desk");
        var linked = new MachineView { Name = "desk-2", Via = true, Target = $"\"{WindowsBridge}\" bridge \"desk\"" };
        linker.Machines = [linker.Machines[0], linked];
        await links.LinkAsync("desk"); // already linked: nothing added twice
        var known = await links.LinkedAsync(["desk"]);
        await links.UnlinkAsync("desk");

        Assert.Equal([$"add desk-2 \"{WindowsBridge}\" bridge \"desk\"", "rm desk-2"], linker.Calls);
        Assert.Equal(["desk"], known!.ToArray());
    }

    [Fact]
    public async Task A_run_from_another_settings_file_links_through_that_file()
    {
        // Seen live: a --settings run linked a bridge that read the default file, which has no such computer.
        const string settings = @"C:\Users\dev\scratch\settings.json";
        var linker = new Linker();
        var links = new ComputerLinks(linker, WindowsBridge, settings);

        await links.LinkAsync("desk");

        Assert.Equal([$"add desk \"{WindowsBridge}\" bridge --settings \"{settings}\" \"desk\""], linker.Calls);
        Assert.True(ComputerLinks.IsLinkOf(new MachineView { Name = "desk", Via = true, Target = linker.Calls[0]["add desk ".Length..] }, "desk"));
        Assert.Null(ComputerLinks.ViaFor(WindowsBridge, "desk", "C:\\a\"b\\settings.json"));
    }

    [Fact]
    public async Task A_name_that_cannot_be_carried_adds_nothing()
    {
        var linker = new Linker();
        var links = new ComputerLinks(linker, WindowsBridge);

        var refused = await Assert.ThrowsAsync<LinkRefusedException>(() => links.LinkAsync("$(reboot)"));

        Assert.Equal(HerdrErrorKinds.InvalidParams, refused.Kind);
        Assert.Empty(linker.Calls);
    }

    [Fact]
    public void A_link_is_known_by_its_bridge_line_whatever_copy_made_it()
    {
        var made = new MachineView { Name = "desk", Via = true, Target = "\"D:\\old copy\\Fili.Peguwire.Desktop.exe\" bridge \"desk\"" };

        Assert.True(ComputerLinks.IsLinkOf(made, "desk"));
        Assert.False(ComputerLinks.IsLinkOf(made, "laptop"));
        // Added by the person over ssh under the same name: not this app's link, so not offered to unlink.
        Assert.False(ComputerLinks.IsLinkOf(new MachineView { Name = "desk", Target = "me@desk" }, "desk"));
        Assert.False(ComputerLinks.IsLinkOf(new MachineView { Name = "desk", Via = true, Target = "ssh desk" }, "desk"));
    }

    [Fact]
    public void Hc_s_refusal_is_read_from_what_it_printed()
    {
        static ExecResult Ended(int? code, string stdout, bool timedOut = false) =>
            new() { Code = code, Stdout = Encoding.UTF8.GetBytes(stdout), TimedOut = timedOut };

        Assert.Null(HcCommandLinker.Refusal(Ended(0, """{"name":"desk"}""")));

        var taken = HcCommandLinker.Refusal(Ended(1, """{"error":{"kind":"already_added","message":"desk is already added"}}"""))!;
        Assert.Equal(("already_added", "desk is already added"), (taken.Kind, taken.Message));

        // As hc 0.1.21 does without a terminal: the refusal on stderr, nothing on stdout (seen live).
        var unknown = HcCommandLinker.Refusal(new ExecResult
        {
            Code = 4, Stderr = Encoding.UTF8.GetBytes("""{"error":{"kind":"machine_unknown","message":"unknown machine \"desk\""}}"""),
        })!;
        Assert.Equal("machine_unknown", unknown.Kind);

        Assert.Equal(HerdrErrorKinds.Internal, HcCommandLinker.Refusal(Ended(2, "not json"))!.Kind);
        Assert.NotNull(HcCommandLinker.Refusal(Ended(0, "", timedOut: true)));
    }
}
