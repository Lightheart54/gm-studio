using CampaignLoom.Campaigns;
using CampaignLoom.Syncing;
using Microsoft.JSInterop;

namespace CampaignLoom.Web;

/// <summary>Campaigns in a folder on the PC that the GM chose. Only Chrome and Edge on a computer let a page use one.</summary>
public sealed class FolderSync(IJSRuntime js, Shelf shelf) : ISyncService
{
    public const string Name = "folder";
    public string Id => Name;
    public bool Automatic => true;
    public string There => "in the folder";
    public string Describe(SyncLink link) => $"in the folder {link.Where}";
    public Type Card => typeof(FolderCard);

    private readonly HashSet<string> gone = [];
    /// <summary>True if the browser no longer knows the folder, so allowing it again doesn't help.</summary>
    public bool Gone(string slug) => gone.Contains(slug);

    public ValueTask<bool> Possible() => js.InvokeAsync<bool>("folder.can");

    public async Task<ISyncPlace?> Open(string slug, SyncLink link, bool asking)
    {
        string state;
        try { state = await js.InvokeAsync<string>("folder.state", slug, asking); }
        catch (JSException) { throw new SyncException("The folder couldn't be used."); }
        if (state == "gone") gone.Add(slug); else gone.Remove(slug);
        return state == "granted" ? new FolderPlace(js, slug, link) : null;
    }

    public Task Forget(string slug) => js.InvokeVoidAsync("folder.forget", slug).AsTask();

    private sealed record Picked(string State, string? Name);

    /// <summary>Lets the GM choose a folder for a campaign. Null if they changed their mind.</summary>
    public async Task<SyncLink?> Choose(string slug)
    {
        if (await Pick(slug) is not { } name) return null;
        await js.InvokeVoidAsync("folder.use", slug);
        return new(Id, name, null, []);
    }

    /// <summary>Puts a campaign on this device that is already in a folder, such as one of the PC app. Null if the GM changed their mind.</summary>
    public async Task<string?> Get()
    {
        if (await Pick(null) is not { } name) return null;
        var slug = await shelf.Free(ThreadEditor.FileName(name, "campaign"));
        await js.InvokeVoidAsync("folder.use", slug);
        try
        {
            var place = new FolderPlace(js, slug, null);
            var (there, files) = (await place.Look(), new Dictionary<string, byte[]>());
            IReadOnlyList<SyncFile> all = [.. there.Files.Select(f => new SyncFile(f.Key, f.Value))];
            await place.Get(there, all, (f, bytes) => { files[f.Path] = bytes; return Task.CompletedTask; });
            await shelf.Add(slug, files, k => k.With(Id, new(Id, name, null, all, place.State)));
            return slug;
        }
        catch (SyncException) { await Forget(slug); throw; }
    }

    private async Task<string?> Pick(string? slug)
    {
        var p = await js.InvokeAsync<Picked>("folder.pick", slug);
        return p.State switch
        {
            "ok" => p.Name!,
            "refused" => throw new SyncException("The browser doesn't let the app use that folder. Choose another one, such as a new folder in Documents."),
            "campaign" => throw new SyncException($"There is already a campaign in {p.Name}. Choose an empty folder, or open that campaign from the first page."),
            "taken" => throw new SyncException($"{p.Name} already has files in it. Choose another folder."),
            "none" => throw new SyncException($"There is no campaign in {p.Name}. Choose the folder that has its campaign.md."),
            "used" => throw new SyncException($"That folder is already used for the campaign in {p.Name}."),
            _ => null,
        };
    }
}
