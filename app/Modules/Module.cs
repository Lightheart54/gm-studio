namespace CampaignLoom.Modules;

/// <summary>Where on a screen a module can add something of its own.</summary>
public enum Place
{
    /// <summary>What a campaign opens with. Without a module there, it is a page with its name.</summary>
    Opening,
    /// <summary>In the bar at the top of every campaign page, the ways to look at it.</summary>
    Views,
    /// <summary>In that bar, its buttons.</summary>
    TopBar,
    /// <summary>In that bar, what the GM is busy with.</summary>
    Now,
    /// <summary>In that bar, how much is saved. Without a module there, it is about this PC only.</summary>
    Saving,
    /// <summary>The top of the left column. It cascades the TopicsColumn.</summary>
    FirstTopics,
    /// <summary>The left column, below that and above the pages. It cascades the TopicsColumn.</summary>
    Topics,
    /// <summary>The column of what is connected to a page.</summary>
    Connected,
    /// <summary>The menu of a journal entry. It cascades the Entry.</summary>
    EntryMenu,
    /// <summary>The menu of a journal entry with a picture. It cascades the Entry and the JournalPanel.</summary>
    PictureMenu,
    /// <summary>The top of an entry that is opened, or that is at hand while playing. The page is the entry.</summary>
    EntryTop,
    /// <summary>Below a chat beside a page, once something was said. It cascades the ChatLog.</summary>
    Chat,
    /// <summary>The top of the save history. Without a module there, it has what is needed to save on this PC.</summary>
    History,
    /// <summary>The page that deletes a campaign from this PC. It cascades the LocalCopy it shows.</summary>
    Deleting,
    /// <summary>The first page, among the rows for the parts of the app. Use a SettingRow.</summary>
    Start,
    /// <summary>The buttons on the first page.</summary>
    StartButtons,
    /// <summary>In the form for a new campaign. It cascades its NewCampaignForm.</summary>
    NewCampaign,
    /// <summary>Below that form.</summary>
    NewCampaignBelow,
}

/// <summary>What a module can know about the running app when it registers its services. Settings is the folder with the app's own settings.</summary>
public sealed record Installed(string Settings, bool Throwaway, IConfiguration Config);

/// <summary>
/// A part of the app that the GM can turn on and off. All its code is in one folder under Modules, and everything in that folder's
/// namespace belongs to it, including its pages. The rest of the app doesn't know it: see "Modules" in DESIGN.md.
/// </summary>
public abstract partial class Module
{
    /// <summary>What features.json and the settings call it. It can't change once a version with it is out.</summary>
    public abstract string Id { get; }
    public abstract string Name { get; }
    /// <summary>One or two sentences for the GM.</summary>
    public abstract string About { get; }
    /// <summary>Still being tried out, so it is off until the GM turns it on.</summary>
    public virtual bool Trial => false;
    /// <summary>Whether it is on until the GM chooses. Settings is the folder with the app's own settings.</summary>
    public virtual bool Usual(string settings) => !Trial;
    /// <summary>The address of the page with its settings, if it has one.</summary>
    public virtual string? Settings => null;
    /// <summary>The components it adds to the app's own screens. Each gets the campaign, and the page that is open, if the place has them.</summary>
    public virtual IReadOnlyDictionary<Place, Type> Adds => new Dictionary<Place, Type>();

    /// <summary>Services of its own. They are there whether it is on or off, so that it can be turned on while the app runs.</summary>
    public virtual void Register(IServiceCollection services, Installed app) { }

    /// <summary>Puts a throwaway copy of a campaign where there is something to try, such as "debrief". False if it doesn't know that point.</summary>
    public virtual bool StartAt(Campaigns.CampaignStore store, string slug, string point) => false;

    public bool Owns(Type type) => type.Namespace is { } n && (n == GetType().Namespace || n.StartsWith(GetType().Namespace + "."));
}
