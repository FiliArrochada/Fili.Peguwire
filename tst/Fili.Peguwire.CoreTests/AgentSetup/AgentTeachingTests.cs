using System.Text;
using Fili.Peguwire.AgentSetup;
using Fili.Peguwire.Workspaces;

namespace Fili.Peguwire.UnitTests.AgentSetup;

/// <summary>*Teach agents Peguwire* (design 21 §10): a skill file written whole, left alone once changed.</summary>
public sealed class AgentTeachingTests
{
    sealed class Reporter(string version) : IReporterBinaries
    {
        public byte[]? For(string rid) => "reporter"u8.ToArray();
        public Version? Version { get; } = Version.Parse(version);
    }

    readonly FakeComputer _computer = new();

    AgentSetupService Service(string version = "0.9.1") => new(_computer, new Reporter(version));

    async Task<ComputerPlaces> Places() => (await Service().PlacesAsync())!;

    const string Claude = "/home/dev/.claude/skills/peguwire/SKILL.md";

    [Fact]
    public async Task Teaching_writes_the_skill_and_the_program_and_remove_takes_both_marks_out()
    {
        var places = await Places();
        var service = Service();
        _computer.Dirs.Add("/home/dev/.claude");
        Assert.Equal(Claude, places.SkillFile(SetupAgent.Claude));
        Assert.Equal(TeachState.NotTaught, await service.TeachStateAsync(places, SetupAgent.Claude));

        var (change, _) = await service.PlanTeachAsync(places, SetupAgent.Claude);
        Assert.Null(change!.Before);
        await service.TeachAsync(places, change);
        Assert.Equal(AgentSkill.Text(new Version(0, 9, 1)), _computer.Text(Claude));
        Assert.NotNull(_computer.Text(places.Reporter));
        Assert.Equal(TeachState.Taught, await service.TeachStateAsync(places, SetupAgent.Claude));
        Assert.Equal(new Version(0, 9, 1), await service.TaughtVersionAsync(places, SetupAgent.Claude));

        Assert.Equal(SetupProblem.None, await service.UnteachAsync(places, SetupAgent.Claude));
        Assert.Null(_computer.Text(Claude));
        Assert.Null(_computer.Text(places.SkillRecord(SetupAgent.Claude)));
    }

    [Fact]
    public async Task A_skill_changed_since_is_neither_updated_nor_removed()
    {
        var places = await Places();
        var service = Service();
        await service.TeachAsync(places, (await service.PlanTeachAsync(places, SetupAgent.Claude)).Change!);
        _computer.Files[Claude] = Encoding.UTF8.GetBytes(_computer.Text(Claude) + "\nMy own line.\n");

        Assert.Equal(TeachState.Changed, await service.TeachStateAsync(places, SetupAgent.Claude));
        Assert.Equal(SetupProblem.Changed, (await service.PlanTeachAsync(places, SetupAgent.Claude)).Problem);
        Assert.Equal(SetupProblem.Changed, await service.UnteachAsync(places, SetupAgent.Claude));
        Assert.Contains("My own line.", _computer.Text(Claude));
    }

    [Fact]
    public async Task A_skill_peguwire_did_not_write_is_left_alone()
    {
        var places = await Places();
        _computer.Files[Claude] = "---\nname: peguwire\n---\nSomeone else's.\n"u8.ToArray();
        Assert.Equal(SetupProblem.NotOurs, (await Service().PlanTeachAsync(places, SetupAgent.Claude)).Problem);
        Assert.Equal(TeachState.Changed, await Service().TeachStateAsync(places, SetupAgent.Claude));
    }

    [Fact]
    public async Task An_older_builds_skill_is_offered_an_update_and_a_newer_ones_is_never_replaced()
    {
        var places = await Places();
        var older = Service("0.9.0");
        await older.TeachAsync(places, (await older.PlanTeachAsync(places, SetupAgent.Codex)).Change!);
        var path = places.SkillFile(SetupAgent.Codex)!;

        var newer = Service("0.10.0");
        Assert.Equal(TeachState.Outdated, await newer.TeachStateAsync(places, SetupAgent.Codex));
        var (update, _) = await newer.PlanTeachAsync(places, SetupAgent.Codex);
        Assert.NotNull(update!.Before);
        await newer.TeachAsync(places, update);
        Assert.Equal(new Version(0, 10, 0), AgentSkill.VersionOf(_computer.Text(path)!));

        // The 0.9.0 build again: the newer skill stays.
        Assert.Equal(TeachState.Taught, await older.TeachStateAsync(places, SetupAgent.Codex));
        Assert.Equal(SetupProblem.AlreadySetUp, (await older.PlanTeachAsync(places, SetupAgent.Codex)).Problem);
    }

    [Fact]
    public async Task Only_agents_that_read_skills_have_a_skill_file_each_in_its_own_folder()
    {
        var places = await Places();
        var paths = Enum.GetValues<SetupAgent>().Select(places.SkillFile).Where(p => p is not null).ToList();
        Assert.Equal(AgentSkill.Agents.Length, paths.Count);
        Assert.Equal(paths.Count, paths.Distinct().Count());
        Assert.All(paths, p => Assert.EndsWith("/peguwire/SKILL.md", p));
        Assert.All(AgentSkill.Agents, a => Assert.NotNull(places.SkillFile(Enum.Parse<SetupAgent>(a, ignoreCase: true))));
        // Reasonix keeps a skill as one file of its own format; Grok Build documents no folder.
        Assert.Null(places.SkillFile(SetupAgent.Reasonix));
        Assert.Null(places.SkillFile(SetupAgent.Grok));
        // Never the folder several agents share.
        Assert.DoesNotContain(paths, p => p!.Contains("/.agents/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_taught_computer_has_its_program_refreshed_like_a_set_up_one()
    {
        var places = await Places();
        await Service("0.9.0").TeachAsync(places, (await Service("0.9.0").PlanTeachAsync(places, SetupAgent.Claude)).Change!);
        _computer.Files[places.Reporter] = "old"u8.ToArray();
        _computer.Files[places.ReporterStamp] = "stale"u8.ToArray();
        Assert.True(await Service("0.9.1").RefreshReporterAsync());
    }
}
