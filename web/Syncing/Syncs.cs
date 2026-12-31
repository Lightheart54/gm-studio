using CampaignLoom.Syncing;

namespace CampaignLoom.Web;

/// <summary>Syncs the campaigns on this device with the other places they are in. It is the same for every kind of place.</summary>
public sealed class Syncs
{
    private readonly Shelf shelf;
    private readonly Dictionary<string, SemaphoreSlim> turns = [];
    private readonly Dictionary<(string Slug, string Service), Exchanged> troubles = [];
    private readonly HashSet<(string Slug, string Service)> blocked = [];
    private readonly Dictionary<(string Slug, string Service), (DateTime When, bool News)> looked = [];

    public IReadOnlyList<ISyncService> Services { get; }
    public event Action? Changed;

    public Syncs(Shelf shelf, IEnumerable<ISyncService> services)
    {
        (this.shelf, Services) = (shelf, [.. services]);
        shelf.Settled += slug => _ = ByItself(slug);
    }

    private IEnumerable<(ISyncService Service, SyncLink Link)> Linked(string slug) =>
        Services.Select(s => (s, shelf.Of(slug)?.To(s.Id))).Where(x => x.Item2 is not null).Select(x => (x.s, x.Item2!));

    /// <summary>What went wrong the last time, or what changed both there and here.</summary>
    public Exchanged? Trouble(string slug, string service) => troubles.GetValueOrDefault((slug, service));
    /// <summary>True if the GM has to allow the place again.</summary>
    public bool Blocked(string slug, string service) => blocked.Contains((slug, service));
    /// <summary>True if a place that syncs by itself can't go on without the GM.</summary>
    public bool Stuck(string slug) => Linked(slug).Any(x => x.Service.Automatic && (Blocked(slug, x.Service.Id) || Trouble(slug, x.Service.Id) is not null));
    /// <summary>True if a place had something newer the last time this device looked.</summary>
    public bool Arriving(string slug) => Linked(slug).Any(x => looked.GetValueOrDefault((slug, x.Service.Id)).News);

    /// <summary>The files here that a place doesn't have yet, for all places where the GM decides when to sync.</summary>
    public IReadOnlyList<string> Waiting(string slug)
    {
        var mine = shelf.Files(slug);
        return [.. Linked(slug).Where(x => !x.Service.Automatic).SelectMany(x =>
        {
            var common = x.Link.Common.ToDictionary(f => f.Path, f => f.Sha);
            return mine.Keys.Union(common.Keys).Where(p => mine.GetValueOrDefault(p) != common.GetValueOrDefault(p));
        }).Distinct().Order(StringComparer.Ordinal)];
    }

    private async Task ByItself(string slug)
    {
        foreach (var (service, _) in Linked(slug).Where(x => x.Service.Automatic).ToList()) await Run(slug, service.Id);
        await Glance(slug);
    }

    /// <summary>Asks if there is something new, at most every ten minutes. Nothing is brought in before the GM syncs.</summary>
    public async Task Glance(string slug)
    {
        foreach (var (service, link) in Linked(slug).Where(x => !x.Service.Automatic).ToList())
        {
            var last = looked.GetValueOrDefault((slug, service.Id));
            if (DateTime.UtcNow - last.When < TimeSpan.FromMinutes(10)) continue;
            looked[(slug, service.Id)] = last with { When = DateTime.UtcNow };
            // Without internet, the GM finds out when they sync.
            try { if (await service.HasNews(link) is var news && shelf.Of(slug)?.To(service.Id)?.Moment == link.Moment) looked[(slug, service.Id)] = (DateTime.UtcNow, news); }
            catch (SyncException) { }
            Changed?.Invoke();
        }
    }

    /// <summary>Brings this device and a place to the same state.</summary>
    public async Task<Exchanged> Run(string slug, string id, string? note = null, IReadOnlyDictionary<string, Pick>? picks = null, bool asking = false)
    {
        var (key, service) = ((slug, id), Services.First(s => s.Id == id));
        if (!turns.TryGetValue(slug, out var turn)) turns[slug] = turn = new(1, 1);
        await turn.WaitAsync();
        Exchanged done;
        try
        {
            if (shelf.Of(slug) is not { } kept || kept.To(id) is not { } link) return new("This campaign isn't there anymore.", []);
            if (await service.Open(slug, link, asking) is not { } place) { blocked.Add(key); return new(null, []); }
            blocked.Remove(key);
            var here = shelf.For(slug, (k, files, there) => k.With(id, link with { Moment = there.Moment, Common = files, State = place.State }) with { Note = service.Automatic ? k.Note : null })!;
            var common = link.Common.ToDictionary(f => f.Path, f => f.Sha);
            // A place that syncs by itself mostly has the same already, and then nothing has to be written down.
            done = service.Automatic && Same(await here.Look(), common) && Same((await place.Look()).Files, common) ? new(null, [])
                : await Exchange.Run(here, place, common, string.IsNullOrWhiteSpace(note) ? kept.Note : note, picks);
        }
        catch (SyncException e) { done = new(e.Message, []); }
        finally { turn.Release(); }
        if (done is { Problem: null, Clashes.Count: 0 }) { troubles.Remove(key); looked[key] = (DateTime.UtcNow, false); } else troubles[key] = done;
        Changed?.Invoke();
        // What came from one place goes on to the others that sync by themselves.
        if (!service.Automatic && done.Received > 0) await ByItself(slug);
        return done;
    }

    /// <summary>Links a campaign to a place, and syncs it for the first time.</summary>
    public async Task<Exchanged> Start(string slug, SyncLink link, string? note = null)
    {
        try { if (!await shelf.Change(slug, k => k.With(link.Service, link))) return new("The campaign was changed in another tab at the same moment. Try again.", []); }
        catch (SyncException e) { return new(e.Message, []); }
        return await Run(slug, link.Service, note);
    }

    /// <summary>Stops using a place. What is there stays there. Returns a problem, or null.</summary>
    public async Task<string?> Stop(string slug, string id)
    {
        if (turns.TryGetValue(slug, out var turn)) await turn.WaitAsync();
        try
        {
            if (!await shelf.Change(slug, k => k.With(id, null))) return "The campaign was changed in another tab at the same moment. Try again.";
            await Services.First(s => s.Id == id).Forget(slug);
            Forget(slug, id);
            return null;
        }
        catch (SyncException e) { return e.Message; }
        finally { turn?.Release(); Changed?.Invoke(); }
    }

    /// <summary>Removes a campaign from this device. Other places keep it.</summary>
    public async Task Remove(string slug)
    {
        await shelf.Remove(slug);
        foreach (var s in Services) { await s.Forget(slug); Forget(slug, s.Id); }
    }

    private void Forget(string slug, string id) { troubles.Remove((slug, id)); blocked.Remove((slug, id)); looked.Remove((slug, id)); }

    private static bool Same(IReadOnlyDictionary<string, string> a, IReadOnlyDictionary<string, string> b) => a.Count == b.Count && a.All(f => b.GetValueOrDefault(f.Key) == f.Value);
}
