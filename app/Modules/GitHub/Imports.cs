using CampaignLoom.Campaigns;

namespace CampaignLoom.Modules.GitHub;

/// <summary>Brings in campaigns that are on GitHub already.</summary>
public sealed class Imports(CampaignStore store, NewCampaigns campaigns, Sync sync)
{
    /// <summary>The campaigns on this PC that are on GitHub too, by the owner and name of their repository.</summary>
    public Dictionary<string, Campaign> Here()
    {
        var here = new Dictionary<string, Campaign>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in store.List()) if (sync.Repository(c) is { } name) here.TryAdd(name, c);
        return here;
    }

    /// <summary>
    /// Brings in a campaign with its whole history. It keeps its own name, and syncs with the same repository from then on.
    /// </summary>
    public NewCampaign Import(OnlineCampaign from) => campaigns.Add(MakingCampaigns.FolderFor(from.Repository.Split('/')[^1]), c =>
        Here().GetValueOrDefault(from.Repository) is { } there ? $"{there.Name} is already on this PC."
        : sync.Download(c, from.Url, from.Branch) is { } stopped ? stopped
        : !File.Exists(Path.Combine(c.Folder, "campaign.md")) ? $"{from.Repository} has no campaign.md, so it isn't a campaign."
        : NewCampaigns.IsNewer(c) ? $"{from.Name} wasn't imported. {CampaignStore.Newer}" : null);
}
