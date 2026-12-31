using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CampaignLoom.Syncing;

namespace CampaignLoom.Web;

/// <summary>What a repository holds at one moment.</summary>
public sealed record RepoState(string Commit, IReadOnlyList<SyncFile> Files);

/// <summary>GitHub answered, but didn't do it.</summary>
public sealed class RefusedException(HttpStatusCode status, string message) : SyncException(message) { public HttpStatusCode Status => status; }

/// <summary>Talks to GitHub without Git. It reads a campaign by asking for its list of files and then for each file. A private one needs a token.</summary>
public sealed class Download(HttpClient http)
{
    private const int AtOnce = 8;

    /// <summary>The branch that GitHub shows first, which is the one a campaign is on.</summary>
    public async Task<string> Branch(string repo, string? token = null)
    {
        using var about = JsonDocument.Parse(await Ask($"https://api.github.com/repos/{repo}", Json, token));
        return about.RootElement.GetProperty("default_branch").GetString()!;
    }

    /// <summary>The newest commit of a branch, or null if the repository is still empty.</summary>
    public async Task<string?> Newest(string repo, string branch = "HEAD", string? token = null)
    {
        try { return (await Ask($"https://api.github.com/repos/{repo}/commits/{Uri.EscapeDataString(branch)}", "application/vnd.github.sha", token)).Trim(); }
        catch (RefusedException e) when (e.Status == HttpStatusCode.Conflict) { return null; }
    }

    /// <summary>True if one commit is older than the one this device knows, on the same line. A commit that is gone isn't on it.</summary>
    public async Task<bool> IsBehind(string repo, string known, string other, string? token)
    {
        try
        {
            using var answer = JsonDocument.Parse(await Ask($"https://api.github.com/repos/{repo}/compare/{known}...{other}?per_page=1", Json, token));
            return answer.RootElement.GetProperty("status").GetString() == "behind";
        }
        catch (RefusedException e) when (e.Status == HttpStatusCode.NotFound) { return false; }
    }

    /// <summary>The names of the repository's tags.</summary>
    public async Task<List<string>> Tags(string repo)
    {
        using var tags = JsonDocument.Parse(await Ask($"https://api.github.com/repos/{repo}/tags?per_page=100", Json, null));
        return [.. tags.RootElement.EnumerateArray().Select(t => t.GetProperty("name").GetString()!)];
    }

    /// <summary>Changes something on GitHub, and gives its answer.</summary>
    public async Task<JsonNode> Change(HttpMethod method, string path, JsonObject body, string token)
    {
        using var request = Question($"https://api.github.com/{path}", Json, token, method);
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using var answer = await Send(request);
        return JsonNode.Parse(await answer.Content.ReadAsStringAsync())!;
    }

    private const string Json = "application/vnd.github+json";

    /// <summary>The campaign files of one commit.</summary>
    public async Task<RepoState> Look(string repo, string commit, string? token = null)
    {
        using var tree = JsonDocument.Parse(await Ask($"https://api.github.com/repos/{repo}/git/trees/{commit}?recursive=1", Json, token));
        if (tree.RootElement.GetProperty("truncated").GetBoolean()) throw new SyncException("This campaign has too many files to download this way.");
        var files = tree.RootElement.GetProperty("tree").EnumerateArray().Where(f => f.GetProperty("type").GetString() == "blob")
            .Select(f => new SyncFile(f.GetProperty("path").GetString()!, f.GetProperty("sha").GetString()!)).Where(f => SyncFile.Belongs(f.Path)).ToList();
        if (files.All(f => f.Path != "campaign.md")) throw new SyncException("There is no campaign in that repository.");
        return new(commit, files);
    }

    /// <summary>Gets the files, and hands over each one as it arrives. A file that isn't complete stops it.</summary>
    public async Task Get(string repo, string commit, IReadOnlyList<SyncFile> files, Func<SyncFile, byte[], Task> got, string? token = null)
    {
        using var turns = new SemaphoreSlim(AtOnce);
        await Task.WhenAll(files.Select(async f =>
        {
            await turns.WaitAsync();
            try
            {
                // The place for public files doesn't count how many are asked for, but it doesn't take a token from a web page.
                using var answer = await Send(token is null
                    ? Question($"https://raw.githubusercontent.com/{repo}/{commit}/{string.Join('/', f.Path.Split('/').Select(Uri.EscapeDataString))}")
                    : Question($"https://api.github.com/repos/{repo}/git/blobs/{f.Sha}", "application/vnd.github.raw+json", token));
                var bytes = await answer.Content.ReadAsByteArrayAsync();
                if (SyncFile.IdOf(bytes) != f.Sha) throw new SyncException($"{f.Path} didn't arrive complete. Try again.");
                await got(f, bytes);
            }
            finally { turns.Release(); }
        }));
    }

    /// <summary>The newest version of a whole campaign.</summary>
    public async Task<(string Commit, Dictionary<string, byte[]> Files)> Whole(string repo, string branch, string? token, Action<int, int>? progress = null)
    {
        var commit = await Newest(repo, branch, token) ?? throw new SyncException("That repository is still empty.");
        var there = await Look(repo, commit, token);
        var files = new Dictionary<string, byte[]>();
        progress?.Invoke(0, there.Files.Count);
        await Get(repo, commit, there.Files, (f, bytes) => { files[f.Path] = bytes; progress?.Invoke(files.Count, there.Files.Count); return Task.CompletedTask; }, token);
        return (commit, files);
    }

    private static HttpRequestMessage Question(string url, string? accept = null, string? token = null, HttpMethod? method = null)
    {
        var request = new HttpRequestMessage(method ?? HttpMethod.Get, url);
        // The browser keeps an answer for a minute. An old one here would look as if somebody had taken back the last changes.
        request.Options.Set(new HttpRequestOptionsKey<IDictionary<string, object>>("WebAssemblyFetchOptions"), new Dictionary<string, object> { ["cache"] = "no-store" });
        if (accept is not null) request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        if (token is not null) request.Headers.Authorization = new("Bearer", token);
        return request;
    }

    private async Task<string> Ask(string url, string accept, string? token)
    {
        using var answer = await Send(Question(url, accept, token));
        return await answer.Content.ReadAsStringAsync();
    }

    private async Task<HttpResponseMessage> Send(HttpRequestMessage request)
    {
        HttpResponseMessage answer;
        try { answer = await http.SendAsync(request); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { throw new SyncException("GitHub couldn't be reached. This part needs the internet."); }
        if (answer.IsSuccessStatusCode) return answer;
        var status = answer.StatusCode;
        answer.Dispose();
        throw new RefusedException(status, status switch
        {
            HttpStatusCode.NotFound => "GitHub doesn't have that campaign, or Campaign Loom may not use it.",
            HttpStatusCode.Unauthorized => "GitHub no longer accepts the sign-in. Disconnect GitHub and connect it again.",
            HttpStatusCode.Conflict => "That repository is still empty.",
            HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests when request.Method != HttpMethod.Get => "GitHub doesn't let Campaign Loom write to that repository.",
            HttpStatusCode.UnprocessableEntity when request.Method == HttpMethod.Patch => "GitHub didn't take the changes. A rule on that repository may not allow it.",
            HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests => "GitHub is refusing more downloads for now. Try again in an hour.",
            _ => $"GitHub answered with an error ({(int)status}). Try again later.",
        });
    }
}
