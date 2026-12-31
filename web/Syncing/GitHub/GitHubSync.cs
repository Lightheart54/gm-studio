using CampaignLoom.Modules.GitHub;
using CampaignLoom.Syncing;

namespace CampaignLoom.Web;

/// <summary>Campaigns in the GM's own repositories on GitHub.</summary>
public sealed class GitHubSync(Download download, GitHubAccount account, Shelf shelf) : ISyncService
{
    public const string Name = "github";
    public string Id => Name;
    public bool Automatic => false;
    public string There => "on GitHub";
    public string Describe(SyncLink link) => $"on GitHub as {link.Where}";
    public Type Card => typeof(GitHubCard);

    public Task<ISyncPlace?> Open(string slug, SyncLink link, bool asking) => Task.FromResult<ISyncPlace?>(new GitHubPlace(download, account, link.Where, link.Moment));

    public async Task<bool> HasNews(SyncLink link) =>
        account.Login is not null && (await account.Token()).Token is { } token && await download.Newest(link.Where, "HEAD", token) is { } newest && newest != link.Moment;

    /// <summary>Makes a new private repository, or finds the empty one of an attempt that stopped halfway.</summary>
    public async Task<SyncLink> Create(string name)
    {
        var made = await account.Create(name);
        if (made.Url is null) throw new SyncException(made.Problem ?? "GitHub didn't say where the new repository is. Nothing was sent. Try again.");
        var repo = new Uri(made.Url).AbsolutePath.Trim('/') is var path && path.EndsWith(".git") ? path[..^4] : path;
        if (await download.Newest(repo, "HEAD", await Token()) is not null) throw new SyncException("The repository on GitHub isn't empty, so nothing was sent to it. Choose another name.");
        return new(Id, repo, null, []);
    }

    /// <summary>Puts one of the GM's campaigns from GitHub on this device.</summary>
    public async Task Get(string repo, Action<int, int> progress)
    {
        var token = await Token();
        var (commit, files) = await download.Whole(repo, await download.Branch(repo, token), token, progress);
        await shelf.Add(await shelf.Free(repo[(repo.IndexOf('/') + 1)..]), files,
            k => k.With(Id, new(Id, repo, commit, [.. files.Select(f => new SyncFile(f.Key, SyncFile.IdOf(f.Value)))])));
    }

    private async Task<string> Token() => await account.Token() is { Token: { } token } ? token : throw new SyncException("GitHub no longer accepts the sign-in. Disconnect GitHub and connect it again.");
}
