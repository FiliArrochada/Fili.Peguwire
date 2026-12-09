using System.Net;
using Fili.Peguwire.Pasture;

namespace Fili.Peguwire.UnitTests.Pasture;

public sealed class ValleyMilestoneTests
{
    const string Link = "https://github.com/example/garden/actions/runs/42";
    const string Sha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [Fact]
    public async Task Only_success_for_the_requested_tag_and_commit_can_be_placed()
    {
        var token = TestContext.Current.CancellationToken;
        foreach (var (branch, conclusion, tagSha, valid) in new[]
        {
            ("v1.2", "success", Sha, true),
            ("main", "success", Sha, false),
            ("v1.2", "failure", Sha, false),
            ("v1.2", "success", new string('b', 40), false),
        })
        {
            using var client = new HttpClient(new Replies(branch, conclusion, tagSha));
            var result = await ValleyMilestone.VerifyAsync(client, Link, "v1.2", token);
            Assert.Equal(valid ? new ValleyMemento("v1.2", new DateOnly(2026, 1, 14), Link) : null, result);
        }
    }

    sealed class Replies(string branch, string conclusion, string tagSha) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.RequestUri!.AbsoluteUri switch
            {
                "https://api.github.com/repos/example/garden/actions/runs/42" =>
                    $$"""{"head_branch":"{{branch}}","status":"completed","conclusion":"{{conclusion}}","event":"push","head_sha":"{{Sha}}","updated_at":"2026-01-14T12:00:00Z"}""",
                "https://api.github.com/repos/example/garden/commits/refs/tags/v1.2" => $$"""{"sha":"{{tagSha}}"}""",
                _ => throw new InvalidOperationException("Unexpected verification request."),
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}
