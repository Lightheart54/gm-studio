namespace CampaignLoom.Campaigns;

/// <summary>Where the app's own addresses start, and which of the two apps it is.</summary>
public static class Address
{
    /// <summary>Empty for the PC app, which has a site to itself. The web app is in a folder of campaignloom.net, and sets this once as it starts.</summary>
    public static string Root { get; set; } = "";

    /// <summary>True in the web app, for the few words that aren't true there.</summary>
    public static bool InBrowser { get; set; }
    /// <summary>What to call the thing that campaigns are kept on.</summary>
    public static string Device => InBrowser ? "this device" : "this PC";
}
