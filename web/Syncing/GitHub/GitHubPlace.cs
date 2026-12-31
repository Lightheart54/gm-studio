using System.Net;
using System.Text.Json.Nodes;
using CampaignLoom.Modules.GitHub;
using CampaignLoom.Syncing;

namespace CampaignLoom.Web;

/// <summary>
/// A campaign's repository on GitHub, read and written without Git. A sync is one commit on top of the newest one there. GitHub only moves the
/// branch if nobody else has in the meantime, and it is never forced. Known is the commit this device saw last.
/// </summary>
public sealed class GitHubPlace(Download download, GitHubAccount account, string repo, string? known) : ISyncPlace
{
    public string Name => "GitHub";

    private string? token;
    private string branch = "";

    private async Task<string> Token()
    {
        (token, var problem) = await account.Token();
        return token ?? throw new SyncException(problem!);
    }

    public async Task<There> Look()
    {
        await Token();
        branch = await download.Branch(repo, token);
        if (await download.Newest(repo, branch, token) is not { } newest) return new(new Dictionary<string, string>());
        // GitHub can answer with something it kept from a moment ago. Taken for the newest, that would undo what this device just sent.
        if (known is not null && known != newest && await download.IsBehind(repo, known, newest, token))
            throw new SyncException("GitHub answered with an older version than this device already has. Nothing was changed. Try again in a minute.");
        return new((await download.Look(repo, newest, token)).Files.ToDictionary(f => f.Path, f => f.Sha), newest);
    }

    public Task Get(There there, IReadOnlyList<SyncFile> files, Func<SyncFile, byte[], Task> got) => download.Get(repo, there.Moment!, files, got, token);

    public async Task<string?> Old(string sha)
    {
        string? text = null;
        try { await download.Get(repo, "", [new("", sha)], (_, bytes) => { text = System.Text.Encoding.UTF8.GetString(bytes); return Task.CompletedTask; }, token); }
        catch (SyncException) { }
        return text;
    }

    public async Task<There?> Send(There there, IReadOnlyDictionary<string, byte[]?> files, string? note)
    {
        await Token();
        var parent = there.Moment;
        if (parent is null)
        {
            // GitHub can't take a commit for a repository with nothing in it, but it can take one file.
            var first = files.TryGetValue("campaign.md", out var about) && about is not null ? about : throw new SyncException("This campaign has no campaign.md, so it can't be put on GitHub.");
            var made = await download.Change(HttpMethod.Put, $"repos/{repo}/contents/campaign.md", new() { ["message"] = "Start the campaign", ["content"] = Convert.ToBase64String(first) }, token!);
            parent = (string)made["commit"]!["sha"]!;
            branch = await download.Branch(repo, token);
        }
        var tree = new JsonArray();
        using var turns = new SemaphoreSlim(4);
        var entries = await Task.WhenAll(files.Select(async f =>
        {
            var entry = new JsonObject { ["path"] = f.Key, ["mode"] = "100644", ["type"] = "blob", ["sha"] = null };
            if (f.Value is null) return entry;
            await turns.WaitAsync();
            try
            {
                var blob = await download.Change(HttpMethod.Post, $"repos/{repo}/git/blobs", new() { ["content"] = Convert.ToBase64String(f.Value), ["encoding"] = "base64" }, token!);
                if ((string?)blob["sha"] != SyncFile.IdOf(f.Value)) throw new SyncException($"{f.Key} didn't arrive at GitHub complete. Nothing was changed there. Try again.");
                entry["sha"] = (string)blob["sha"]!;
            }
            finally { turns.Release(); }
            return entry;
        }));
        foreach (var e in entries) tree.Add(e);
        var whole = await download.Change(HttpMethod.Post, $"repos/{repo}/git/trees", new() { ["base_tree"] = parent, ["tree"] = tree }, token!);
        var body = new JsonObject { ["message"] = string.IsNullOrWhiteSpace(note) ? "Changes from the web app" : note.Trim(), ["tree"] = (string)whole["sha"]!, ["parents"] = new JsonArray(parent) };
        // GitHub's private address, so the commit doesn't show the GM's own.
        if (account is { Login: { } login, Email: { } email }) body["author"] = new JsonObject { ["name"] = login, ["email"] = email };
        var commit = (string)(await download.Change(HttpMethod.Post, $"repos/{repo}/git/commits", body, token!))["sha"]!;
        try { await download.Change(HttpMethod.Patch, $"repos/{repo}/git/refs/heads/{string.Join('/', branch.Split('/').Select(Uri.EscapeDataString))}", new() { ["sha"] = commit, ["force"] = false }, token!); }
        catch (RefusedException e) when (e.Status is HttpStatusCode.UnprocessableEntity or HttpStatusCode.Conflict)
        {
            // Someone else sent something first, which is what a second look finds. A protected branch refuses too, and then nothing is newer.
            if (await download.Newest(repo, branch, token) == parent) throw;
            return null;
        }
        known = commit;
        return there with { Moment = commit };
    }
}
