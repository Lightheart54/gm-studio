using CampaignLoom.Campaigns;

namespace CampaignLoom.Modules.Brainstorming;

public static class StormUrls
{
    public static string New(Campaign c, IPage? from = null) => $"{Address.Root}/b/{Uri.EscapeDataString(c.Slug)}/new{(from is null ? "" : $"?from={Uri.EscapeDataString(from.Key)}")}";
    public static string Organize(Campaign c, IPage from) => $"{Address.Root}/organize/{Uri.EscapeDataString(c.Slug)}?from={Uri.EscapeDataString(from.Key)}";
}
