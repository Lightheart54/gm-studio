using System.Text.Json.Serialization;
using CampaignLoom.Syncing;

namespace CampaignLoom.Web;

/// <summary>
/// A campaign that is kept on this device. Links are the other places that have it too.
/// </summary>
public sealed record Kept(string Slug, string Name)
{
    public IReadOnlyList<SyncLink>? Links { get; init; }
    /// <summary>The pictures on this device. Null in what older versions wrote, which only had those from GitHub.</summary>
    public IReadOnlyList<SyncFile>? Pictures { get; init; }
    /// <summary>What the next sync is called, such as after a debrief.</summary>
    public string? Note { get; init; }
    /// <summary>Goes up with every change, so that a tab notices what another one did.</summary>
    public int Rev { get; init; }

    // Until 2026-12-31, GitHub was the only other place. BrowserStorage makes a link of these.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Repo { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Commit { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<SyncFile>? Files { get; init; }

    [JsonIgnore] public IReadOnlyList<SyncFile> Shown => Pictures ?? [];
    [JsonIgnore] public IReadOnlyList<SyncLink> Places => Links ?? [];
    public SyncLink? To(string service) => Places.FirstOrDefault(l => l.Service == service);
    /// <summary>The same with one link changed. Null takes it away.</summary>
    public Kept With(string service, SyncLink? link) => this with { Links = [.. Places.Where(l => l.Service != service), .. link is null ? Array.Empty<SyncLink>() : [link]] };
}

/// <summary>One text to keep. Was is what this tab knows is there, and null stands for no file.</summary>
public sealed record Text(string Path, string? Was, string? Now);

/// <summary>What to write in an entry to show a picture, or why it wasn't saved.</summary>
public sealed record Shown(string? Text, string? Problem);

/// <summary>What came of keeping something. Clashes are the texts that weren't what this tab knew, and "*" is the campaign itself. If there are any, nothing was kept.</summary>
public sealed record Answer(int Rev, string[] Clashes);

/// <summary>The storage can't be used, or has no room.</summary>
public sealed class StorageException(string message) : Exception(message);

/// <summary>
/// Saving: where this device keeps its campaigns for good. The app itself only works with files in memory, and Shelf.cs hands over every change.
/// On a PC, the campaigns folder is that place, so the PC app needs none of this. Everything here may throw a <see cref="StorageException"/>.
/// </summary>
public interface ICampaignStorage
{
    Task<List<Kept>> List();
    /// <summary>Everything of a campaign except its pictures.</summary>
    Task<Dictionary<string, string>> Texts(string slug);
    Task<byte[]?> Picture(string slug, string path);
    /// <summary>
    /// Keeps all of it or nothing. A text that isn't what "was" says anymore stops it, and so does another rev if next is given. Without next,
    /// what is known about the campaign stays the same. Gone are pictures to delete.
    /// </summary>
    Task<Answer> Save(string slug, Kept? next, int rev, IReadOnlyList<Text> texts, IReadOnlyList<string> gone, IReadOnlyList<(string Path, byte[] Bytes)> pictures);
    Task Remove(string slug);
    /// <summary>Asks that nothing is cleared to make room.</summary>
    Task Persist();
    /// <summary>True while something isn't kept yet, so the GM is warned before they close the page.</summary>
    void Busy(bool on);
}
