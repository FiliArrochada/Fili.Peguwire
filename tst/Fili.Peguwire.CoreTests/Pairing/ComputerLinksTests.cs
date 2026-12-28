using Fili.Peguwire.Connection;
using Fili.Peguwire.Pairing;
using Fili.Peguwire.Settings;
using Fili.Peguwire.Transport;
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
            // Listed from then on, as the core lists it: hc keeps the line without its quotes (seen live).
            Machines = (Machines ?? []).Append(new MachineView { Name = name, Via = true, Target = via.Replace("\"", "", StringComparison.Ordinal) }).ToList();
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string name, CancellationToken cancellationToken = default)
        {
            Calls.Add($"rm {name}");
            Machines = Machines?.Where(m => m.Name != name).ToList();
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
    [InlineData("zed9", "zed9")]                                   // the last letter and digit are kept
    [InlineData("T", "t")]                                         // one letter is no terminal id
    [InlineData("t1234567890123456789012345678901", "t1234567890123456789012345678-pc")] // still at most 32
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

        Assert.True(ComputerLinks.IsLinkOf(listed, "peguwire-win", @"C:\Users\dev\pgw-b\settings.json"));
        Assert.False(ComputerLinks.IsLinkOf(listed, "win", @"C:\Users\dev\pgw-b\settings.json"));
    }

    [Theory] // hc splits the line into words and joins them with one space: a name's own spacing goes
    [InlineData("my  laptop")]
    [InlineData(" desk")]
    [InlineData("desk ")]
    public void A_name_with_spaces_hc_folds_is_still_known_as_linked(string computer)
    {
        var words = string.Join(' ', computer.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var listed = new MachineView { Name = ComputerLinks.MachineNameFor(computer)!, Via = true, Target = $"/opt/peguwire/Fili.Peguwire.Desktop bridge {words}" };

        Assert.True(ComputerLinks.IsLinkOf(listed, computer));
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
    public async Task Unlinking_a_link_already_gone_leaves_the_person_s_own_machine_of_that_name()
    {
        // The link (desk-2) was removed elsewhere while the dialog still offered Unlink; "desk" is the person's.
        var linker = new Linker { Machines = [new MachineView { Name = "desk", Target = "me@desk" }] };
        var links = new ComputerLinks(linker, WindowsBridge);

        await links.UnlinkAsync("desk");

        Assert.Empty(linker.Calls);
        Assert.Equal(["desk"], linker.Machines!.Select(m => m.Name));
    }

    [Fact]
    public async Task A_forgotten_computers_link_goes_and_a_core_out_of_reach_throws_nothing()
    {
        var linker = new Linker();
        var links = new ComputerLinks(linker, WindowsBridge);
        await links.LinkAsync("desk");

        Assert.True(await links.ForgetLinkAsync("desk"));
        Assert.Empty(linker.Machines!);

        linker.Machines = null; // not connected: nothing to ask, and the forget it goes with still happens
        Assert.False(await links.ForgetLinkAsync("desk"));
    }

    [Fact]
    public async Task Only_a_link_the_person_confirmed_here_counts_and_unlinking_takes_the_confirmation_back()
    {
        using var temp = new TempFolder("peguwire-links-");
        var dir = temp.Path;
        var settings = new SettingsStore(Path.Combine(dir, "settings.json"));
        var desk = new ConnectionProfile("desk", "") { Paired = new PairedMachine("desk", "host", 0, "me", "fingerprint", "d1", "test") };
        settings.Update(s => s with { Connections = [desk, new ConnectionProfile("typed", "ssh desk hc connect")] });
        // Left on the core by a computer of this name forgotten while the core was out of reach.
        var linker = new Linker { Machines = [new MachineView { Name = "desk", Via = true, Target = $"{WindowsBridge} bridge desk" }] };
        var links = new ComputerLinks(linker, WindowsBridge, marks: settings);
        bool? Mark() => settings.Current.Connections.Single(c => c.Name == "desk").Linked;

        Assert.Empty((await links.LinkedAsync(["desk"]))!);

        await links.LinkAsync("desk"); // the person confirms: kept, nothing added twice
        Assert.Equal((true, 0), (Mark(), linker.Calls.Count));
        Assert.Equal(["desk"], (await links.LinkedAsync(["desk"]))!.ToArray());
        Assert.Null(settings.Current.Connections.Single(c => c.Name == "typed").Linked);

        linker.Machines = null; // the core out of reach: the confirmation still goes
        Assert.False(await links.ForgetLinkAsync("desk"));
        Assert.Null(Mark());
    }

    /// <summary>hc dialing through the bridge while it adds, as hc machine add does: the bridge reads the confirmation then.</summary>
    sealed class DialingLinker(Func<bool> bridgeLetsIn) : IMachineLinker
    {
        public List<MachineView> Machines { get; } = [];

        public Task AddAsync(string name, string via, CancellationToken cancellationToken = default)
        {
            if (!bridgeLetsIn())
                throw new LinkRefusedException("unreachable", "cannot reach: This computer's terminals may not reach desk");
            Machines.Add(new MachineView { Name = name, Via = true, Target = via.Replace("\"", "", StringComparison.Ordinal) });
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string name, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<MachineView>?> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MachineView>?>(Machines);
    }

    [Fact]
    public async Task The_confirmation_is_kept_before_hc_dials_through_the_bridge_and_taken_back_if_hc_refuses()
    {
        using var temp = new TempFolder("peguwire-links-");
        var settings = new SettingsStore(Path.Combine(temp.Path, "settings.json"));
        var desk = new ConnectionProfile("desk", "") { Paired = new PairedMachine("desk", "host", 0, "me", "fingerprint", "d1", "test") };
        settings.Update(s => s with { Connections = [desk] });
        bool? Mark() => settings.Current.Connections.Single(c => c.Name == "desk").Linked;
        var reachable = true;
        // What the bridge checks (ComputerBridge): the computer reachable, and the link confirmed.
        var linker = new DialingLinker(() => reachable && Mark() == true);
        var links = new ComputerLinks(linker, WindowsBridge, marks: settings);

        // hc refuses (the computer out of reach): nothing linked, and no confirmation left behind.
        reachable = false;
        await Assert.ThrowsAsync<LinkRefusedException>(() => links.LinkAsync("desk"));
        Assert.Null(Mark());

        reachable = true;
        await links.LinkAsync("desk"); // seen live: marked only after the add, the bridge refused every link
        Assert.True(Mark());
        Assert.Equal(["desk"], (await links.LinkedAsync(["desk"]))!.ToArray());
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
        Assert.True(ComputerLinks.IsLinkOf(new MachineView { Name = "desk", Via = true, Target = linker.Calls[0]["add desk ".Length..] }, "desk", settings));
        Assert.Null(ComputerLinks.ViaFor(WindowsBridge, "desk", "C:\\a\"b\\settings.json"));
    }

    [Fact]
    public async Task Two_runs_from_different_settings_files_on_one_core_each_keep_their_own_link()
    {
        // A default run and a --settings run on one core: each bridge reads its own file, so neither run's link is the other's.
        const string settings = @"C:\Users\dev\scratch\settings.json";
        var linker = new Linker();
        var plain = new ComputerLinks(linker, WindowsBridge);
        var scratch = new ComputerLinks(linker, WindowsBridge, settings);

        await plain.LinkAsync("desk");
        Assert.Empty((await scratch.LinkedAsync(["desk"]))!); // the other file's link is not offered as this run's
        await scratch.LinkAsync("desk");

        Assert.Equal(["desk", "desk-2"], linker.Machines!.Select(m => m.Name));
        Assert.EndsWith($"bridge --settings \"{settings}\" \"desk\"", linker.Calls[1]);
        await scratch.UnlinkAsync("desk");
        Assert.Equal("rm desk-2", linker.Calls[^1]); // only its own
        Assert.Equal(["desk"], (await plain.LinkedAsync(["desk"]))!.ToArray());
    }

    [Fact]
    public void A_link_through_one_settings_file_is_not_a_link_through_another()
    {
        var through = new MachineView { Name = "desk", Via = true, Target = @"C:\p\Fili.Peguwire.Desktop.exe bridge --settings C:\Users\dev\a b\settings.json desk" };

        Assert.True(ComputerLinks.IsLinkOf(through, "desk", @"C:\Users\dev\a b\settings.json"));
        Assert.False(ComputerLinks.IsLinkOf(through, "desk"));
        Assert.False(ComputerLinks.IsLinkOf(through, "desk", @"C:\Users\dev\other\settings.json"));
        Assert.False(ComputerLinks.IsLinkOf(new MachineView { Name = "desk", Via = true, Target = @"C:\p\Fili.Peguwire.Desktop.exe bridge desk" }, "desk", @"C:\Users\dev\a b\settings.json"));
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
    public async Task A_refused_name_is_said_and_a_core_that_lists_nothing_yet_still_takes_the_link()
    {
        var linker = new Linker { Machines = null };
        var links = new ComputerLinks(linker, WindowsBridge);

        Assert.Contains("\"$(reboot)\" cannot be named in a command line.", (await Assert.ThrowsAsync<LinkRefusedException>(() => links.LinkAsync("$(reboot)"))).Message);
        Assert.Contains("\"¿?\" cannot be a machine's name.", (await Assert.ThrowsAsync<LinkRefusedException>(() => links.UnlinkAsync("¿?"))).Message);
        Assert.Equal("Not connected.", (await Assert.ThrowsAsync<HerdrConnectionException>(() => links.UnlinkAsync("desk"))).Message);

        await links.LinkAsync("desk"); // nothing listed is no machine to clash with
        Assert.Equal([$"add desk \"{WindowsBridge}\" bridge \"desk\""], linker.Calls);
    }

    [Fact]
    public async Task The_next_free_name_is_one_no_machine_has_and_a_long_name_is_cut_to_take_its_number()
    {
        var linker = new Linker { Machines = [new MachineView { Name = "desk", Target = "me@desk" }, new MachineView { Name = "laptop", Target = "me@laptop" }] };
        await new ComputerLinks(linker, WindowsBridge).LinkAsync("desk");
        Assert.StartsWith("add desk-2 ", linker.Calls[^1]);

        const string Long = "a-very-long-computer-name-indeed-yes"; // its machine name is 32 long already
        linker.Machines = [new MachineView { Name = ComputerLinks.MachineNameFor(Long)!, Target = "me@long" }];
        await new ComputerLinks(linker, WindowsBridge).LinkAsync(Long);
        Assert.StartsWith("add a-very-long-computer-name-inde-2 ", linker.Calls[^1]);
        Assert.True(ComputerLinks.IsLinkOf(linker.Machines![^1], Long));
    }

    [Fact]
    public void Only_its_own_numbered_names_are_a_link_of_a_computer()
    {
        var line = $"\"{WindowsBridge}\" bridge \"desk\"";
        Assert.True(ComputerLinks.IsLinkOf(new MachineView { Name = "desk-9", Via = true, Target = line }, "desk"));
        Assert.False(ComputerLinks.IsLinkOf(new MachineView { Name = "laptop", Via = true, Target = line }, "desk"));
        Assert.False(ComputerLinks.IsLinkOf(new MachineView { Name = "desk-10", Via = true, Target = line }, "desk"));
    }

    [Fact]
    public async Task A_link_touches_only_its_own_computers_confirmation()
    {
        using var temp = new TempFolder("peguwire-links-");
        var settings = new SettingsStore(Path.Combine(temp.Path, "settings.json"));
        PairedMachine Paired(string name) => new(name, "host", 0, "me", "fingerprint", "d-" + name, "test");
        // A typed connection and another joined computer, each with a mark of its own, before desk.
        settings.Update(s => s with
        {
            Connections =
            [
                new ConnectionProfile("typed", "ssh desk hc connect") { Linked = false },
                new ConnectionProfile("laptop", "") { Paired = Paired("laptop"), Linked = true },
                new ConnectionProfile("desk", "") { Paired = Paired("desk") },
                new ConnectionProfile("phone", "") { Paired = Paired("phone") },
            ],
        });
        bool? Mark(string name) => settings.Current.Connections.Single(c => c.Name == name).Linked;
        var reachable = false;
        var linker = new DialingLinker(() => reachable);
        var links = new ComputerLinks(linker, WindowsBridge, marks: settings);

        await Assert.ThrowsAsync<LinkRefusedException>(() => links.LinkAsync("desk"));
        Assert.Equal(((bool?)false, (bool?)true, (bool?)null), (Mark("typed"), Mark("laptop"), Mark("desk"))); // desk's own went back

        // Laptop's confirmation is not desk's: desk on the core but unconfirmed is not offered as linked.
        linker.Machines.Add(new MachineView { Name = "desk", Via = true, Target = $"{WindowsBridge} bridge desk" });
        Assert.Empty((await links.LinkedAsync(["desk"]))!);

        reachable = true;
        await links.LinkAsync("phone");
        Assert.Equal(((bool?)false, (bool?)true, (bool?)null, (bool?)true), (Mark("typed"), Mark("laptop"), Mark("desk"), Mark("phone")));

        // A computer with no profile at all links with nothing to mark.
        await links.LinkAsync("unknown");
        Assert.Contains(linker.Machines, m => m.Name == "unknown");
    }

    [Fact]
    public async Task The_core_adds_and_forgets_a_machine_and_its_refusal_comes_back_in_its_words()
    {
        await using var scripted = new ScriptedCore();
        await using var connection = await scripted.ConnectAsync();
        var cancel = TestContext.Current.CancellationToken;
        var linker = new CoreLinker(() => connection);
        scripted.Answers["machine.add"] = _ => new("""{"name":"desk","target":"x","id":"c1","host":"h","version":"0.1.22","state":"connected"}""");
        scripted.Answers["machine.rm"] = _ => new("""{"removed":"desk"}""");

        await linker.AddAsync("desk", "\"b\" bridge \"desk\"", cancel);
        await linker.RemoveAsync("desk", cancel);
        Assert.Contains(scripted.Requests, r => r.Method == "machine.add" && r.Params.Contains("\"name\":\"desk\"") && r.Params.Contains("bridge"));
        Assert.Contains(scripted.Requests, r => r.Method == "machine.rm" && r.Params.Contains("desk"));

        scripted.Answers["machine.add"] = _ => ScriptedCore.Scripted.Fails("unreachable");
        scripted.Answers["machine.rm"] = _ => ScriptedCore.Scripted.Fails("not_found");
        Assert.Equal("unreachable", (await Assert.ThrowsAsync<LinkRefusedException>(() => linker.AddAsync("desk", "v", cancel))).Kind);
        Assert.Equal("not_found", (await Assert.ThrowsAsync<LinkRefusedException>(() => linker.RemoveAsync("desk", cancel))).Kind);

        var away = new CoreLinker(() => null);
        Assert.Equal("Not connected.", (await Assert.ThrowsAsync<HerdrConnectionException>(() => away.AddAsync("desk", "v", cancel))).Message);
        Assert.Equal("Not connected.", (await Assert.ThrowsAsync<HerdrConnectionException>(() => away.RemoveAsync("desk", cancel))).Message);
        Assert.Null(await away.ListAsync(cancel));
    }

    [Fact]
    public void The_core_s_refusal_is_given_in_its_own_kind_and_words()
    {
        var taken = CoreLinker.Refused(new HerdrRpcException("machine.add", -32000, "\"desk\" is already a machine here", "already_added", "see `hc machine ls`"));
        Assert.Equal(("already_added", "\"desk\" is already a machine here"), (taken.Kind, taken.Message));

        Assert.Equal(HerdrErrorKinds.Internal, CoreLinker.Refused(new HerdrRpcException("machine.rm", -32603, "broke", null, null)).Kind);
    }
}
