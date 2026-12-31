namespace CampaignLoom.Syncing;

/// <summary>
/// What is remembered about a campaign and one other place. Where is what the GM calls it, such as the repository. Moment and Common are what both sides
/// had after the last sync, and State is whatever the place itself wants to keep.
/// </summary>
public sealed record SyncLink(string Service, string Where, string? Moment, IReadOnlyList<SyncFile> Common, string? State = null);
