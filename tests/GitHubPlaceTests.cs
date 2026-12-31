using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using CampaignLoom.Modules.GitHub;
using CampaignLoom.Syncing;
using CampaignLoom.Web;
using Xunit;

namespace CampaignLoom.Tests;

/// <summary>How the web app writes to GitHub without Git.</summary>
public class GitHubPlaceTests
{
    private sealed class SignedIn : ISignInPlace
    {
        public string? Read() => """{"Token":"t","Expires":"2999-01-01T00:00:00Z","Refresh":"r","RefreshExpires":"2999-01-01T00:00:00Z","Login":"gm","Id":7}""";
        public void Write(string text) { }
        public void Clear() { }
    }

    /// <summary>The part of GitHub that is used here, with commits that only know their parent and their files.</summary>
    private sealed class GitHub : HttpMessageHandler
    {
        public Dictionary<string, (string? Parent, Dictionary<string, string> Files, JsonObject Body)> Commits { get; } = [];
        public string? Newest { get; set; }
        /// <summary>What a request is told that asks for the newest commit, instead of the truth.</summary>
        public string? Stale { get; set; }
        public Action? BeforeMove { get; set; }
        private readonly Dictionary<string, byte[]> blobs = [];
        private readonly Dictionary<string, Dictionary<string, string>> trees = [];

        public string Commit(string? parent, Dictionary<string, string> files, JsonObject? body = null)
        {
            var id = $"commit{Commits.Count}";
            Commits[id] = (parent, files, body ?? []);
            return id;
        }

        public string Blob(string text) { var b = Encoding.UTF8.GetBytes(text); blobs[SyncFile.IdOf(b)] = b; return SyncFile.IdOf(b); }
        public string? Text(string path) => Commits[Newest!].Files.TryGetValue(path, out var sha) ? Encoding.UTF8.GetString(blobs[sha]) : null;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Assert.Equal("t", request.Headers.Authorization?.Parameter);
            var path = request.RequestUri!.AbsolutePath["/repos/me/game".Length..];
            var body = request.Content is null ? null : JsonNode.Parse(await request.Content.ReadAsStringAsync(cancel))!.AsObject();
            lock (blobs)
            {
                if (path == "") return Json(new() { ["default_branch"] = "main" });
                if (path == "/commits/main") return Newest is null ? new(HttpStatusCode.Conflict) : new(HttpStatusCode.OK) { Content = new StringContent(Stale ?? Newest) };
                if (path.StartsWith("/compare/"))
                {
                    var two = path["/compare/".Length..].Split("...");
                    var older = false;
                    for (var c = Commits[two[0]].Parent; c is not null; c = Commits[c].Parent) older |= c == two[1];
                    return Json(new() { ["status"] = older ? "behind" : "ahead" });
                }
                if (path.StartsWith("/git/trees/")) return Json(new() { ["truncated"] = false, ["tree"] = new JsonArray([.. Commits[path["/git/trees/".Length..]].Files.Select(f => new JsonObject { ["type"] = "blob", ["path"] = f.Key, ["sha"] = f.Value })]) });
                if (path.StartsWith("/git/blobs/")) return new(HttpStatusCode.OK) { Content = new ByteArrayContent(blobs[path["/git/blobs/".Length..]]) };
                if (path == "/contents/campaign.md") return Json(new() { ["commit"] = new JsonObject { ["sha"] = Newest = Commit(null, new() { ["campaign.md"] = Blob(Encoding.UTF8.GetString(Convert.FromBase64String((string)body!["content"]!))) }) } });
                if (path == "/git/blobs") return Json(new() { ["sha"] = Blob(Encoding.UTF8.GetString(Convert.FromBase64String((string)body!["content"]!))) });
                if (path == "/git/trees")
                {
                    var files = Commits[(string)body!["base_tree"]!].Files.ToDictionary();
                    foreach (var e in body["tree"]!.AsArray()) if ((string?)e!["sha"] is { } sha) files[(string)e["path"]!] = sha; else files.Remove((string)e["path"]!);
                    trees[$"tree{trees.Count}"] = files;
                    return Json(new() { ["sha"] = $"tree{trees.Count - 1}" });
                }
                if (path == "/git/commits") return Json(new() { ["sha"] = Commit((string)body!["parents"]![0]!, trees[(string)body["tree"]!], body) });
                Assert.Equal((HttpMethod.Patch, "/git/refs/heads/main", false), (request.Method, path, (bool)body!["force"]!));
                (var before, BeforeMove) = (BeforeMove, null);
                before?.Invoke();
                if (Commits[(string)body["sha"]!].Parent != Newest) return new(HttpStatusCode.UnprocessableEntity);
                Newest = (string)body["sha"]!;
                return Json([]);
            }
        }

        private static HttpResponseMessage Json(JsonObject o) => new(HttpStatusCode.OK) { Content = new StringContent(o.ToJsonString()) };
    }

    private readonly GitHub github = new();
    private GitHubPlace Place(string? known = null) => new(new(new(github)), new(new HttpClient(github), new SignedIn(), "id"), "me/game", known);
    private static Dictionary<string, byte[]?> Files(params (string Path, string? Text)[] files) => files.ToDictionary(f => f.Path, f => f.Text is null ? null : Encoding.UTF8.GetBytes(f.Text));

    private void Begin() => github.Newest = github.Commit(null, new() { ["campaign.md"] = github.Blob("# Game\n"), ["README.md"] = github.Blob("Read me"), ["threads/a.md"] = github.Blob("a") });

    [Fact]
    public async Task A_sync_is_one_commit_that_leaves_the_rest_of_the_repository_alone()
    {
        Begin();
        var place = Place();
        var sent = await place.Send(await place.Look(), Files(("threads/a.md", null), ("npcs/b.md", "b")), " After the game ");
        Assert.Equal((2, github.Newest), (github.Commits.Count, sent!.Moment));
        Assert.Equal(("Read me", null, "b"), (github.Text("README.md"), github.Text("threads/a.md"), github.Text("npcs/b.md")));
        var commit = github.Commits[github.Newest!].Body;
        Assert.Equal(("After the game", "7+gm@users.noreply.github.com"), ((string)commit["message"]!, (string)commit["author"]!["email"]!));
    }

    [Fact]
    public async Task An_empty_repository_gets_the_whole_campaign()
    {
        var place = Place();
        var there = await place.Look();
        Assert.Empty(there.Files);
        Assert.NotNull(await place.Send(there, Files(("campaign.md", "# New\n"), ("threads/a.md", "a")), null));
        Assert.Equal(("# New\n", "a"), (github.Text("campaign.md"), github.Text("threads/a.md")));
    }

    [Fact]
    public async Task What_someone_else_sent_first_is_never_written_over()
    {
        Begin();
        var place = Place();
        var there = await place.Look();
        github.BeforeMove = () => github.Newest = github.Commit(github.Newest, new() { ["campaign.md"] = github.Blob("# Theirs\n") });
        Assert.Null(await place.Send(there, Files(("campaign.md", "# Mine\n")), null));
        Assert.Equal("# Theirs\n", github.Text("campaign.md"));
    }

    [Fact]
    public async Task An_old_answer_isnt_taken_for_the_newest()
    {
        Begin();
        var first = github.Newest!;
        github.Newest = github.Commit(first, new() { ["campaign.md"] = github.Blob("# Later\n") });
        github.Stale = first;
        Assert.Contains("older version", (await Assert.ThrowsAsync<SyncException>(() => Place(github.Newest).Look())).Message);
    }
}
