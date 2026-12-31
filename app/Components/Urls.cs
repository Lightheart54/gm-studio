using CampaignLoom.Campaigns;
using Microsoft.AspNetCore.Components;

namespace CampaignLoom.Components;

public static class Urls
{
    public static string Url(this IPage page, Campaign c) => page switch
    {
        CampaignThread t => $"{Address.Root}/t/{Uri.EscapeDataString(c.Slug)}/{Uri.EscapeDataString(t.Name)}",
        Session s => $"{c.Url()}/{Uri.EscapeDataString(s.Id)}",
        Brainstorm b => $"{Address.Root}/b/{Uri.EscapeDataString(c.Slug)}/{Uri.EscapeDataString(b.Name)}",
        Entry e => EntryUrl(c, e),
        _ => c.Url(),
    };

    /// <summary>The first page, with all campaigns.</summary>
    public static string Home => Address.Root + "/";

    public static string Url(this Campaign c) => $"{Address.Root}/c/{Uri.EscapeDataString(c.Slug)}";
    /// <summary>The app's own pages, with a way back to the page the GM is on.</summary>
    public static string ColorsUrl(NavigationManager nav) => $"{Address.Root}/colors?back={Here(nav)}";
    /// <summary>
    /// The address of one of the app's own scripts or styles. It is another one in every version, so a browser that kept the file of an
    /// older version gets the new one. Every page that loads such a file has to use this.
    /// </summary>
    public static string Asset(string file) => $"{file}?v={Build}";
    private static readonly string Build = typeof(Urls).Assembly.ManifestModule.ModuleVersionId.ToString("N")[..12];

    public static string With(string page, NavigationManager nav) => $"{page}?back={Here(nav)}";
    public static string GuideUrl(NavigationManager nav) => $"{Address.Root}/guide?back={Here(nav)}";
    public static string FeedbackUrl(NavigationManager nav) => $"{Address.Root}/feedback?back={Here(nav)}";
    private static string Here(NavigationManager nav) => Uri.EscapeDataString("/" + nav.ToBaseRelativePath(nav.Uri));

    /// <summary>The page to go back to. Only a place in this app, because anyone can write a link.</summary>
    public static string Back(string? url) => url is { Length: > 1 } b && b[0] == '/' && b[1] is not ('/' or '\\') ? Address.Root + b : Home;

    public static string HistoryUrl(Campaign c) => $"{c.Url()}/history";
    public static string DeleteUrl(Campaign c) => $"{Address.Root}/delete/{Uri.EscapeDataString(c.Slug)}";
    public static string KindUrl(Campaign c, string type) => $"{Address.Root}/r/{Uri.EscapeDataString(c.Slug)}/{type}";

    /// <summary>Where a [[link]] goes. One that leads nowhere, or to several pages, opens a page that asks.</summary>
    public static string LinkUrl(Campaign c, string target, IReadOnlyList<IPage> found, IPage? from) =>
        found.Count == 1 ? found[0].Url(c)
            : $"{Address.Root}/link/{Uri.EscapeDataString(c.Slug)}?name={Uri.EscapeDataString(target)}{(from is null ? "" : $"&from={Uri.EscapeDataString(from.Key)}")}";

    /// <summary>Its home, or another page that shows it, with the entry opened in the journal.</summary>
    public static string EntryUrl(Campaign c, Entry e, IPage? on = null) =>
        (on is not null and not Unplaced && EntryPages.Shows(on, e) ? on.Url(c) : EntryPages.Home(c, e) switch
        {
            // It is only in the list of its kind.
            Unplaced => KindUrl(c, e.Kind ?? EntryKind.StatBlock), { } home => home.Url(c), _ => "",
        }) + "?entry=" + Uri.EscapeDataString(e.Name);

    public static string Kind(this IPage page) => Links.Label(page);
}
