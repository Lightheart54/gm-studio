using CampaignLoom.Syncing;

namespace CampaignLoom.Web;

/// <summary>
/// A kind of place that campaigns can be synced with. To add one, write this, an <see cref="ISyncPlace"/> and a card, and register it in Program.cs.
/// The rest of the app doesn't know which ones there are.
/// </summary>
public interface ISyncService
{
    /// <summary>A name that never changes, because it is kept with the campaigns.</summary>
    string Id { get; }
    /// <summary>True if it syncs after every change. Otherwise the GM decides when.</summary>
    bool Automatic { get; }
    /// <summary>Such as "on GitHub".</summary>
    string There { get; }
    /// <summary>Such as "on GitHub as me/my-campaign", for the list of campaigns.</summary>
    string Describe(SyncLink link);
    /// <summary>Its part of the page "Where it is saved": a <see cref="SyncCard"/>.</summary>
    Type Card { get; }
    /// <summary>The place that a campaign is linked to. Null if the GM has to allow it first. Asking is true when they just pressed something, so the browser may ask them.</summary>
    Task<ISyncPlace?> Open(string slug, SyncLink link, bool asking);
    /// <summary>True if there is something new. It only looks.</summary>
    Task<bool> HasNews(SyncLink link) => Task.FromResult(false);
    /// <summary>The campaign isn't linked to it anymore.</summary>
    Task Forget(string slug) => Task.CompletedTask;
}
