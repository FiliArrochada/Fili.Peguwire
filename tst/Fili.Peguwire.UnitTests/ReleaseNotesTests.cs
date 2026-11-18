using System.Diagnostics;

namespace Fili.Peguwire.UnitTests;

/// <summary>
/// build/release-notes.cs and build/bump.cs, run as CI and a person run them (<c>dotnet run</c>), on a
/// small repository of their own in a temp folder; and the repository's own version pages.
/// </summary>
public sealed class ReleaseNotesTests : IDisposable
{
    const string Repository = "https://github.com/FiliArrochada/Fili.Peguwire";
    static readonly string Repo = FindRepo();
    readonly string _root = Path.Combine(Path.GetTempPath(), "peguwire-tests", Guid.NewGuid().ToString("N"));

    const string Index = """
        # Versions

        | Version | Before you update |
        |---|---|
        | *[Unreleased](unreleased.md)* | On its page |
        | **[0.2.0](0.2.0.md)** | Nothing to do |

        """;

    const string Changes = """
        # Unreleased

        <!-- Written as each change lands. -->

        A summary that wraps
        over two lines.

        ## What changed

        ### Added

        - **A thing.** It is described
          over two lines. See [the relay](../relay.md#settings).

        ### Improved

        ### Fixed

        - **A fix.**

        ## Before you update

        """;

    public ReleaseNotesTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "docs", "versions"));
        Write("Directory.Build.props", "<Project>\n  <PropertyGroup>\n    <Version>0.2.0</Version>\n  </PropertyGroup>\n</Project>\n");
        Write("docs/relay.md", "# Running a relay\n");
        Write("docs/versions/README.md", Index);
        Write("docs/versions/unreleased.md", Changes);
        Write("docs/versions/0.2.0.md", "# 0.2.0\n\n## What changed\n\n### Fixed\n\n- **Something.**\n");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void The_notes_drop_comments_and_empty_groups_join_lines_and_point_links_at_the_tag()
    {
        Bump("0.3.0").Succeeds();
        var (github, package) = Render("v0.3.0");

        Assert.Equal($"""
            A summary that wraps over two lines.

            ## What changed

            ### Added

            - **A thing.** It is described over two lines. See [the relay]({Repository}/blob/v0.3.0/docs/relay.md#settings).

            ### Fixed

            - **A fix.**

            """.ReplaceLineEndings("\n"), package);
        // One source: the GitHub release's notes are the package's, then which file to download.
        Assert.StartsWith(package + "\n## Download\n", github);
    }

    [Fact]
    public void A_release_without_its_page_or_with_nothing_listed_fails()
    {
        Write("Directory.Build.props", "<Project><PropertyGroup><Version>0.3.0</Version></PropertyGroup></Project>");
        Notes("--tag", "v0.3.0").Fails("docs/versions/0.3.0.md does not exist");

        Write("docs/versions/0.3.0.md", "# 0.3.0\n\nA summary.\n\n## What changed\n\n### Added\n\n### Fixed\n");
        Notes("--tag", "v0.3.0").Fails("nothing is listed under What changed");
    }

    [Fact]
    public void The_tag_the_version_and_the_page_must_agree()
    {
        Notes("--tag", "v0.2.1").Fails("does not match <Version>0.2.0</Version>");

        Write("docs/versions/0.2.0.md", "# 0.2.1\n\n## What changed\n\n### Fixed\n\n- **Something.**\n");
        Notes("--tag", "v0.2.0").Fails("does not open with '# 0.2.0'");
    }

    [Fact]
    public void A_page_fails_on_a_dead_link_raw_html_or_a_group_of_another_name()
    {
        Write("docs/versions/unreleased.md", Changes.Replace("../relay.md", "../gone.md"));
        Notes("--version", "unreleased").Fails("a link leads to ../gone.md");

        Write("docs/versions/unreleased.md", Changes.Replace("**A fix.**", "**A fix.** <script>alert(1)</script>"));
        Notes("--version", "unreleased").Fails("raw HTML (<script>)");

        Write("docs/versions/unreleased.md", Changes.Replace("### Improved", "### Changed"));
        Notes("--version", "unreleased").Fails("'### Changed' under What changed");
    }

    [Fact]
    public void The_bump_makes_the_page_its_row_the_version_and_a_fresh_page()
    {
        Bump("0.3.0").Succeeds();

        Assert.Equal("""
            # 0.3.0

            A summary that wraps
            over two lines.

            ## What changed

            ### Added

            - **A thing.** It is described
              over two lines. See [the relay](../relay.md#settings).

            ### Fixed

            - **A fix.**

            """.ReplaceLineEndings("\n"), Read("docs/versions/0.3.0.md"));
        Assert.Contains("<Version>0.3.0</Version>", Read("Directory.Build.props"));
        Assert.Contains("| *[Unreleased](unreleased.md)* | On its page |\n| **[0.3.0](0.3.0.md)** | Nothing to do |\n| [0.2.0](0.2.0.md) |",
            Read("docs/versions/README.md"));
        Assert.StartsWith("# Unreleased\n", Read("docs/versions/unreleased.md"));

        // The fresh page lists nothing, so the next bump waits for a change.
        Bump("0.4.0").Fails("nothing is listed under What changed");
    }

    [Fact]
    public void The_bump_refuses_a_bad_version_an_existing_page_or_nothing_to_release_and_changes_nothing()
    {
        var before = Snapshot();

        Bump("0.3").Fails("is not a version");
        Bump("0.2.0").Fails("is not above the current version");
        Bump("0.2.0-rc.1").Fails("is not above the current version");
        Write("docs/versions/0.3.0.md", "# 0.3.0\n");
        Bump("0.3.0").Fails("docs/versions/0.3.0.md already exists");
        File.Delete(Path.Combine(_root, "docs/versions/0.3.0.md"));
        Write("docs/versions/unreleased.md", "# Unreleased\n\n## What changed\n\n### Added\n");
        Bump("0.3.0").Fails("nothing is listed under What changed");
        Write("docs/versions/unreleased.md", Changes);

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void A_bump_that_fails_while_writing_puts_every_file_back()
    {
        var before = Snapshot();
        // The list of versions is written last: block it, after the page, unreleased.md and the version.
        Directory.CreateDirectory(Path.Combine(_root, "docs", "versions", "README.md.bump-tmp"));

        Bump("0.3.0").Fails("nothing changed");

        Directory.Delete(Path.Combine(_root, "docs", "versions", "README.md.bump-tmp"));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void A_change_to_what_ships_needs_a_note_or_says_it_needs_none()
    {
        Change(["src/Fili.Peguwire/MainView.axaml", "docs/design/08-roadmap.md"]).Fails("but not docs/versions/unreleased.md");
        Change(["src/Fili.Peguwire/MainView.axaml", "docs/versions/unreleased.md"]).Succeeds();
        Change(["src/Fili.Peguwire/MainView.axaml"], "Tidy the view\n\nno-release-note\n").Succeeds();
        Change(["src/Fili.Peguwire/MainView.axaml"], exempt: true).Succeeds();
        Change(["tst/Fili.Peguwire.UnitTests/SomeTests.cs", "build/pack.cs", "src/Fili.Peguwire.Desktop/Properties/launchSettings.json"]).Succeeds();

        // The note itself must be in order, even while it lists nothing yet.
        Write("docs/versions/unreleased.md", Changes.Replace("### Improved", "### Changed"));
        Change(["src/Fili.Peguwire/MainView.axaml", "docs/versions/unreleased.md"]).Fails("'### Changed'");
    }

    [Fact]
    public void Every_released_version_has_a_page_in_order()
    {
        foreach (var page in Directory.EnumerateFiles(Path.Combine(Repo, "docs", "versions"), "*.md"))
        {
            var name = Path.GetFileNameWithoutExtension(page);
            if (name is not ("README" or "unreleased"))
                Script("release-notes.cs", Repo, "--version", name).Succeeds();
        }
        var index = File.ReadAllText(Path.Combine(Repo, "docs", "versions", "README.md"));
        foreach (var page in Directory.EnumerateFiles(Path.Combine(Repo, "docs", "versions"), "*.md").Select(Path.GetFileName))
            Assert.True(page == "README.md" || index.Contains($"({page})"), $"docs/versions/README.md does not list {page}");
    }

    (string GitHub, string Package) Render(string tag)
    {
        var (github, package) = (Path.Combine(_root, "out", "github.md"), Path.Combine(_root, "out", "package.md"));
        Notes("--tag", tag, "--out", github, "--package-out", package).Succeeds();
        return (File.ReadAllText(github), File.ReadAllText(package));
    }

    Outcome Notes(params string[] arguments) => Script("release-notes.cs", _root, arguments);

    Outcome Bump(string version) => Script("bump.cs", _root, "--version", version);

    Outcome Change(string[] paths, string messages = "A change\n", bool exempt = false)
    {
        Write("changed.txt", string.Join("\n", paths));
        Write("messages.txt", messages);
        return Notes("--changed", Path.Combine(_root, "changed.txt"), "--messages", Path.Combine(_root, "messages.txt"),
            "--exempt", exempt ? "true" : "false");
    }

    static Outcome Script(string script, string root, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = Repo, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in (string[])["run", Path.Combine(Repo, "build", script), "--", "--root", root, .. arguments])
            start.ArgumentList.Add(a);
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        Assert.True(process.WaitForExit(TimeSpan.FromMinutes(3)), $"{script} did not finish");
        return new Outcome(process.ExitCode, output + error.Result);
    }

    sealed record Outcome(int Code, string Output)
    {
        public void Succeeds() => Assert.True(Code == 0, Output);

        public void Fails(string because)
        {
            Assert.True(Code != 0, $"expected a failure, got: {Output}");
            Assert.Contains(because, Output);
        }
    }

    void Write(string path, string text)
    {
        var full = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text.ReplaceLineEndings("\n"));
    }

    string Read(string path) => File.ReadAllText(Path.Combine(_root, path));

    string Snapshot() => string.Join("\n---\n", Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal).Select(f => Path.GetRelativePath(_root, f) + "\n" + File.ReadAllText(f)));

    static string FindRepo()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
                return dir.FullName;
        throw new InvalidOperationException("The repository was not found above the test assembly.");
    }
}
