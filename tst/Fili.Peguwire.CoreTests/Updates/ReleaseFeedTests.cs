using Fili.Peguwire.Updates;

namespace Fili.Peguwire.UnitTests;

public sealed class ReleaseVersionTests
{
    [Theory]
    [InlineData("v0.5.1", "0.5.0", true)]
    [InlineData("0.6.0", "0.5.9", true)]
    [InlineData("1.0.0", "0.99.99", true)]
    [InlineData("0.10.0", "0.9.0", true)] // numbers, not text
    [InlineData("0.5.0", "0.5.0", false)]
    [InlineData("0.5.0", "0.5.1", false)]
    [InlineData("0.5.0", "0.5.0-beta.2", true)] // a release beats its pre-releases
    [InlineData("0.5.0-beta.2", "0.5.0", false)]
    [InlineData("0.5.0-beta.10", "0.5.0-beta.2", true)] // numeric identifiers as numbers
    [InlineData("0.5.0-rc.1", "0.5.0-beta.9", true)]
    [InlineData("0.5.0+abc", "0.5.0+def", false)] // build metadata ignored
    [InlineData("v0.5.1", "0.5.0+0123abcd", true)]
    [InlineData("nonsense", "0.5.0", false)]
    [InlineData("0.5.1", null, false)]
    [InlineData("0.5.0-", "0.4.0", false)]
    public void Versions_compare_as_releases_do(string? candidate, string? current, bool newer) =>
        Assert.Equal(newer, ReleaseVersion.IsNewer(candidate, current));

    [Fact]
    public void Clean_drops_the_v_and_build_metadata() =>
        Assert.Equal("0.5.0-beta.1", ReleaseVersion.Clean(" v0.5.0-beta.1+sha "));
}

public sealed class GitHubReleasesTests
{
    const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData("https://github.com/FiliArrochada/Fili.Peguwire", "https://api.github.com/repos/FiliArrochada/Fili.Peguwire/releases/latest")]
    [InlineData("https://github.com/FiliArrochada/Fili.Peguwire/", "https://api.github.com/repos/FiliArrochada/Fili.Peguwire/releases/latest")]
    [InlineData("https://github.com/FiliArrochada/Fili.Peguwire.git", "https://api.github.com/repos/FiliArrochada/Fili.Peguwire/releases/latest")]
    [InlineData("http://192.168.1.5:8099/latest.json", "http://192.168.1.5:8099/latest.json")] // a mirror in the same shape
    public void The_feed_names_where_the_newest_release_is_described(string feed, string expected) =>
        Assert.Equal(expected, GitHubReleases.LatestUri(feed)?.AbsoluteUri);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("C:/feeds/releases")]
    [InlineData("ftp://example.org/x")]
    [InlineData("https://github.com/FiliArrochada")]
    public void A_feed_that_is_no_web_address_or_repository_names_nothing(string? feed) =>
        Assert.Null(GitHubReleases.LatestUri(feed));

    [Fact]
    public void A_release_reads_its_version_and_files_with_their_digests()
    {
        var release = GitHubReleases.Parse($$"""
            {"tag_name":"v0.6.0","draft":false,"assets":[
              {"name":"Peguwire-android-arm64.apk","size":1234,"digest":"sha256:{{Sha.ToUpperInvariant()}}",
               "browser_download_url":"https://github.com/o/r/releases/download/v0.6.0/Peguwire-android-arm64.apk"},
              {"name":"Peguwire-win-Setup.exe","size":5,"browser_download_url":"https://github.com/o/r/x.exe"},
              {"name":"broken","browser_download_url":"javascript:alert(1)"},
              {"name":"weird digest","size":1,"digest":"md5:abc","browser_download_url":"https://github.com/o/r/w"}
            ]}
            """);

        Assert.NotNull(release);
        Assert.Equal("0.6.0", release.Version);
        Assert.Equal(3, release.Assets.Count); // a file with no web address is left out
        var apk = release.Asset("peguwire-android-arm64.apk");
        Assert.NotNull(apk);
        Assert.Equal((1234L, Sha), (apk.Size, apk.Sha256));
        Assert.Null(release.Asset("Peguwire-win-Setup.exe")!.Sha256);
        Assert.Null(release.Asset("weird digest")!.Sha256);
        Assert.Null(release.Asset("Peguwire-android-x64.apk"));
    }

    [Fact]
    public void A_release_page_gives_its_notes_without_the_download_table()
    {
        const string Body = "A summary.\r\n\r\n## What changed\r\n\r\n### Fixed\r\n\r\n- **A fix.** Its words.\r\n\r\n## Download\r\n\r\n| Platform | File |\r\n|---|---|\r\n";
        var release = GitHubReleases.Parse($$"""{"tag_name":"v0.9.0","body":{{System.Text.Json.JsonSerializer.Serialize(Body)}},"assets":[]}""");

        Assert.Equal("A summary.\n\n## What changed\n\n### Fixed\n\n- **A fix.** Its words.", release!.Notes);
        Assert.Equal("Words only.", GitHubReleases.NotesOf("Words only.\n## Download"));
        Assert.Equal("Before.\n\n## Downloading big files\n\nKept.", GitHubReleases.NotesOf("Before.\n\n## Downloading big files\n\nKept."));
        Assert.Null(GitHubReleases.NotesOf("## Download\n\n| a |"));
        Assert.Null(GitHubReleases.Parse("""{"tag_name":"v0.9.0"}""")!.Notes);
        Assert.Null(GitHubReleases.Parse("""{"tag_name":"v0.9.0","body":"  "}""")!.Notes);
    }

    [Theory]
    [InlineData("""{"message":"Not Found"}""")]
    [InlineData("""{"tag_name":"latest"}""")]
    [InlineData("""[]""")]
    public void A_document_naming_no_version_is_no_release(string json) =>
        Assert.Null(GitHubReleases.Parse(json));

    [Fact]
    public void A_build_without_a_feed_has_none() =>
        Assert.Null(GitHubReleases.FeedUrl); // development builds pass no PeguwireUpdateUrl
}

public sealed class PageReleaseTests
{
    static readonly Uri Page = new("https://computer.example:8822/");

    /// <summary>
    /// Serves the given files by path; any other path is 404, a null text is a server error, and the path
    /// <paramref name="stalls"/> times out as HttpClient's own timeout does.
    /// </summary>
    sealed class Files(Dictionary<string, string?> files, string? stalls = null, Action<string>? served = null) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath.TrimStart('/');
            Asked.Add(path);
            cancellationToken.ThrowIfCancellationRequested();
            served?.Invoke(path);
            if (path == stalls)
                throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.", new TimeoutException());
            return Task.FromResult(!files.TryGetValue(path, out var text)
                ? new HttpResponseMessage(System.Net.HttpStatusCode.NotFound)
                : text is null
                    ? new HttpResponseMessage(System.Net.HttpStatusCode.InternalServerError)
                    : new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(text) });
        }
    }

    static async Task<(string Version, string? Notes)?> Check(Files files, string? current = "0.8.0")
    {
        using var http = new HttpClient(files);
        return await PageRelease.CheckAsync(http, Page, current, CancellationToken.None);
    }

    [Fact]
    public async Task Another_served_version_comes_with_its_notes()
    {
        var files = new Files(new() { [PageRelease.VersionFile] = """{"version":"0.9.0"}""", [PageRelease.NotesFile] = "A summary.\r\n\r\n## What changed\r\n" });

        Assert.Equal(("0.9.0", (string?)"A summary.\n\n## What changed"), await Check(files));
        Assert.Equal([PageRelease.VersionFile, PageRelease.NotesFile], files.Asked);
    }

    [Fact]
    public async Task The_same_version_asks_no_notes_and_finds_no_update()
    {
        var files = new Files(new() { [PageRelease.VersionFile] = """{"version":"v0.8.0"}""", [PageRelease.NotesFile] = "x" });

        Assert.Null(await Check(files));
        Assert.Equal([PageRelease.VersionFile], files.Asked);
        Assert.Null(await Check(files, current: null));
    }

    [Fact]
    public async Task Notes_a_server_lacks_or_fails_on_leave_the_update_without_notes()
    {
        Assert.Equal(("0.9.0", (string?)null), await Check(new Files(new() { [PageRelease.VersionFile] = """{"version":"0.9.0"}""" })));
        Assert.Equal(("0.9.0", (string?)null), await Check(new Files(new() { [PageRelease.VersionFile] = """{"version":"0.9.0"}""", [PageRelease.NotesFile] = null })));
        Assert.Equal(("0.9.0", (string?)null), await Check(new Files(new() { [PageRelease.VersionFile] = """{"version":"0.9.0"}""", [PageRelease.NotesFile] = " \n" })));
    }

    [Fact]
    public async Task Notes_that_time_out_leave_the_update_without_notes() =>
        Assert.Equal(("0.9.0", (string?)null), await Check(new Files(new() { [PageRelease.VersionFile] = """{"version":"0.9.0"}""" }, stalls: PageRelease.NotesFile)));

    [Fact]
    public async Task A_check_called_off_stops_even_at_the_notes()
    {
        // Called off once the version is in, while the notes are asked: that is no missing notes.
        using var cancel = new CancellationTokenSource();
        using var http = new HttpClient(new Files(new() { [PageRelease.VersionFile] = """{"version":"0.9.0"}""", [PageRelease.NotesFile] = "x" },
            served: path => { if (path == PageRelease.VersionFile) cancel.Cancel(); }));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PageRelease.CheckAsync(http, Page, "0.8.0", cancel.Token));
    }

    [Fact]
    public async Task A_server_without_a_version_file_offers_nothing() =>
        Assert.Null(await Check(new Files(new() { [PageRelease.NotesFile] = "x" })));
}

public sealed class AppStoreLookupTests
{
    [Fact]
    public void The_listing_gives_its_version_and_store_page()
    {
        var listing = AppStoreLookup.Parse("""
            {"resultCount":1,"results":[{"bundleId":"com.filiarrochada.peguwire","version":"0.6.0",
              "trackViewUrl":"https://apps.apple.com/app/peguwire/id123?uo=4"}]}
            """);
        Assert.Equal(new StoreListing("0.6.0", new Uri("https://apps.apple.com/app/peguwire/id123?uo=4")), listing);
    }

    [Theory]
    [InlineData("""{"resultCount":0,"results":[]}""")] // not listed yet
    [InlineData("""{"resultCount":1,"results":[{"version":"0.6.0","trackViewUrl":"http://apps.apple.com/x"}]}""")]
    [InlineData("""{"resultCount":1,"results":[{"version":"soon","trackViewUrl":"https://apps.apple.com/x"}]}""")]
    public void An_app_not_listed_or_a_listing_that_does_not_read_is_nothing(string json) =>
        Assert.Null(AppStoreLookup.Parse(json));

    [Fact]
    public void The_lookup_asks_for_the_bundle_id() =>
        Assert.Equal("https://itunes.apple.com/lookup?bundleId=com.filiarrochada.peguwire",
            AppStoreLookup.LookupUri("com.filiarrochada.peguwire").AbsoluteUri);
}
