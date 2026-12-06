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
