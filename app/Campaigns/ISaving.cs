namespace CampaignLoom.Campaigns;

/// <summary>What the screens need to know about saving. The PC app does it with Git: see <see cref="Saves"/>. The web app has its own way.</summary>
public interface ISaving
{
    event Action? Changed;
    /// <summary>A campaign is being looked at, so what isn't saved yet has to be known.</summary>
    void Watch(Campaign c);
    /// <summary>Marks a moment in the campaign's history. Returns a problem, or null once it is saved.</summary>
    string? Snapshot(Campaign c, string? note);
    /// <summary>What to tell the GM once that is done.</summary>
    string Said { get; }
}
