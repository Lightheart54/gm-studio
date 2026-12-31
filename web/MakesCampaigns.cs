using System.Text;
using CampaignLoom.Campaigns;
using CampaignLoom.Syncing;

namespace CampaignLoom.Web;

/// <summary>Makes campaigns in the browser's storage.</summary>
public sealed class MakesCampaigns(Shelf shelf, Download download) : IMakesCampaigns
{
    /// <summary>The example's repository. A campaign made from it is the GM's own, and nothing is ever sent there.</summary>
    public const string Example = "Lightheart54/campaign-loom-example";

    public bool Available => true;

    // Two may have the same name here. Their files are apart.
    public string? Refuse(string name) => MakingCampaigns.Clean(name).Length == 0 ? "Give the campaign a name." : null;

    public async Task<NewCampaign> Make(string name, bool fromExample)
    {
        name = MakingCampaigns.Clean(name);
        var draft = Directory.CreateTempSubdirectory("new-").FullName;
        try
        {
            var files = fromExample ? (await download.Whole(Example, MakingCampaigns.For(typeof(MakesCampaigns).Assembly.GetName().Version!, await download.Tags(Example)) ?? "HEAD", null)).Files : MakingCampaigns.Empty.ToDictionary(f => f.File, f => Encoding.UTF8.GetBytes(f.Text));
            var about = Path.Combine(draft, "campaign.md");
            if (files.TryGetValue("campaign.md", out var text)) File.WriteAllBytes(about, text);
            MakingCampaigns.Rename(draft, name);
            files["campaign.md"] = File.ReadAllBytes(about);
            var slug = await shelf.Free(MakingCampaigns.FolderFor(name));
            await shelf.Add(slug, files);
            await shelf.Open(slug);
            return new(slug, null);
        }
        catch (SyncException e) { return new(null, e.Message); }
        finally { Directory.Delete(draft, true); }
    }
}
