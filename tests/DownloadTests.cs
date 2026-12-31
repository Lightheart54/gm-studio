using System.Net;
using System.Text;
using CampaignLoom.Syncing;
using CampaignLoom.Web;
using Xunit;

namespace CampaignLoom.Tests;

/// <summary>How the web app gets a campaign from GitHub without Git.</summary>
public class DownloadTests
{
    private sealed class GitHub(Dictionary<string, string> files) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];
        public List<string?> Tokens { get; } = [];
        public Dictionary<string, string> Instead { get; } = [];
        public HttpStatusCode? Refuses { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            var url = request.RequestUri!.AbsoluteUri;
            lock (Asked) { Asked.Add(url); Tokens.Add(request.Headers.Authorization?.Parameter); }
            if (Refuses is { } status) return Task.FromResult(new HttpResponseMessage(status));
            var text = url.EndsWith("/commits/HEAD") ? "c0ffee"
                : url.Contains("/git/trees/c0ffee") ? $$"""{"truncated":false,"tree":[{"type":"tree","path":"threads","sha":"x"},{{string.Join(",", files.Select(f => $$"""{"type":"blob","path":"{{f.Key}}","sha":"{{SyncFile.IdOf(Encoding.UTF8.GetBytes(f.Value))}}"}"""))}}]}"""
                : url.Contains("/git/blobs/") ? files.Values.Single(f => url.EndsWith(SyncFile.IdOf(Encoding.UTF8.GetBytes(f))))
                : files.Where(f => url == $"https://raw.githubusercontent.com/me/game/c0ffee/{f.Key.Replace(" ", "%20")}").Select(f => Instead.GetValueOrDefault(f.Key) ?? f.Value).Single();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text) });
        }
    }

    private static readonly Dictionary<string, string> Files = new() { ["campaign.md"] = "# Game\n", ["README.md"] = "no", ["threads/old mill.md"] = "The mill", ["images/a.png"] = "png", ["threads/deep/x.md"] = "never" };

    [Fact]
    public void A_file_has_the_name_Git_gives_it() => Assert.Equal("ce013625030ba8dba906f756967f9e9ca394464a", SyncFile.IdOf("hello\n"u8.ToArray()));

    [Fact]
    public async Task It_gets_only_what_belongs_to_the_campaign_all_from_one_commit()
    {
        var github = new GitHub(Files);
        var download = new Download(new(github));
        var now = await download.Look("me/game", "c0ffee");
        var got = new Dictionary<string, string>();
        await download.Get("me/game", now.Commit, now.Files, (f, bytes) => { lock (got) got[f.Path] = Encoding.UTF8.GetString(bytes); return Task.CompletedTask; });

        Assert.Equal(["campaign.md", "images/a.png", "threads/old mill.md"], got.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("The mill", got["threads/old mill.md"]);
        Assert.Equal(4, github.Asked.Count);
    }

    [Fact]
    public async Task A_private_campaign_is_asked_for_with_the_sign_in_and_only_at_GitHubs_own_address()
    {
        var github = new GitHub(Files);
        var download = new Download(new(github));
        var now = await download.Look("me/game", "c0ffee", "secret");
        var got = 0;
        await download.Get("me/game", now.Commit, now.Files, (_, _) => { Interlocked.Increment(ref got); return Task.CompletedTask; }, "secret");
        Assert.Equal(3, got);
        Assert.Equal(4, github.Asked.Count);
        Assert.All(github.Asked, url => Assert.StartsWith("https://api.github.com/", url));
        Assert.All(github.Tokens, t => Assert.Equal("secret", t));
    }

    [Fact]
    public async Task A_file_that_is_cut_off_is_not_handed_over()
    {
        var download = new Download(new(new GitHub(Files) { Instead = { ["threads/old mill.md"] = "The mi" } }));
        var now = await download.Look("me/game", "c0ffee");
        var got = new List<string>();
        var e = await Assert.ThrowsAnyAsync<SyncException>(() => download.Get("me/game", now.Commit, now.Files, (f, _) => { lock (got) got.Add(f.Path); return Task.CompletedTask; }));
        Assert.Contains("threads/old mill.md", e.Message);
        Assert.DoesNotContain("threads/old mill.md", got);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "may not use it")]
    [InlineData(HttpStatusCode.Forbidden, "in an hour")]
    [InlineData(HttpStatusCode.BadGateway, "502")]
    public async Task It_says_what_went_wrong(HttpStatusCode status, string says)
    {
        var e = await Assert.ThrowsAnyAsync<SyncException>(() => new Download(new(new GitHub(Files) { Refuses = status })).Look("me/game", "c0ffee"));
        Assert.Contains(says, e.Message);
    }

    [Fact]
    public async Task A_repository_without_a_campaign_is_refused() =>
        await Assert.ThrowsAnyAsync<SyncException>(() => new Download(new(new GitHub(new() { ["README.md"] = "no" }))).Look("me/game", "c0ffee"));
}
