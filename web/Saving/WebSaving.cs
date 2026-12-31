using CampaignLoom.Campaigns;
using CampaignLoom.Syncing;

namespace CampaignLoom.Web;

/// <summary>What the shared screens ask about saving.</summary>
public sealed class WebSaving : ISaving
{
    private readonly Shelf shelf;
    private readonly Syncs syncs;
    public event Action? Changed;

    public WebSaving(Shelf shelf, Syncs syncs)
    {
        (this.shelf, this.syncs) = (shelf, syncs);
        shelf.Changed += () => Changed?.Invoke();
        syncs.Changed += () => Changed?.Invoke();
    }

    public void Watch(Campaign c) => _ = syncs.Glance(c.Slug);

    /// <summary>Everything is on the device already. The words go with the next sync.</summary>
    public string? Snapshot(Campaign c, string? note)
    {
        if (!string.IsNullOrWhiteSpace(note)) _ = Remember(c.Slug, note.Trim());
        return null;
    }

    public string Said => "It is saved on this device.";

    private async Task Remember(string slug, string note)
    {
        try { await shelf.Change(slug, k => k with { Note = note }); }
        catch (SyncException) { /* Only the words for the next sync are lost. */ }
    }
}
