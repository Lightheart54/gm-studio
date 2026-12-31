using System.Text;
using CampaignLoom.Campaigns;
using CampaignLoom.Syncing;
using Microsoft.JSInterop;

namespace CampaignLoom.Web;

/// <summary>
/// The campaigns on this device. Something else holds the files for good: see <see cref="ICampaignStorage"/>. To work on a campaign, they are put into the folder in
/// memory that the campaign store uses, so everything after that works as on a PC. Whatever the app writes there is kept at once.
/// Pictures stay in the storage, and the service worker shows them.
/// </summary>
public sealed class Shelf
{
    /// <summary>A campaign that is open in this tab. Known is what the database has, as far as this tab knows.</summary>
    private sealed class Opened(Kept kept, Dictionary<string, string> known)
    {
        public Kept Kept = kept;
        public readonly Dictionary<string, string> Known = known;
        public readonly HashSet<string> Written = [];
        public bool Soon;
        public readonly SemaphoreSlim Turn = new(1, 1);
        private readonly Dictionary<string, (string Text, string Sha)> shas = [];

        public Dictionary<string, string> Files()
        {
            var all = Kept.Shown.ToDictionary(p => p.Path, p => p.Sha);
            foreach (var (path, text) in Known.Where(k => SyncFile.Belongs(k.Key)))
            {
                if (!shas.TryGetValue(path, out var s) || !ReferenceEquals(s.Text, text)) shas[path] = s = (text, SyncFile.IdOf(Encoding.UTF8.GetBytes(text)));
                all[path] = s.Sha;
            }
            return all;
        }
    }

    private readonly Dictionary<string, Opened> open = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim opening = new(1, 1);
    private readonly ICampaignStorage storage;
    private readonly CampaignStore store;
    /// <summary>The folder in memory, with a slash at its end.</summary>
    private readonly string root;

    public Shelf(ICampaignStorage storage, CampaignStore store, string root)
    {
        (this.storage, this.store, this.root) = (storage, store, root.Replace('\\', '/').TrimEnd('/') + "/");
        CampaignStore.Wrote += Wrote;
    }

    /// <summary>Something about how campaigns are kept has changed.</summary>
    public event Action? Changed;

    /// <summary>A campaign has just been opened, kept or looked at again, so places that sync by themselves have something to do.</summary>
    public event Action<string>? Settled;

    /// <summary>The device couldn't keep the last change. It is only in memory then, so the GM has to know at once.</summary>
    public string? Problem { get; private set; }

    /// <summary>The campaigns on the device.</summary>
    public async Task<List<Kept>> List() => [.. (await storage.List()).OrderBy(k => k.Name, StringComparer.CurrentCultureIgnoreCase)];

    public Kept? Of(string slug) => open.GetValueOrDefault(slug)?.Kept;

    /// <summary>Puts a campaign where the store finds it. False if it isn't on this device.</summary>
    public async Task<bool> Open(string slug)
    {
        if (open.ContainsKey(slug)) return true;
        await opening.WaitAsync();
        try
        {
            if (open.ContainsKey(slug)) return true;
            if ((await List()).FirstOrDefault(k => k.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase)) is not { } kept) return false;
            var files = await storage.Texts(kept.Slug);
            var folder = root + kept.Slug;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            foreach (var (path, text) in files) Put(kept.Slug, path, text);
            var o = open[kept.Slug] = new(kept, files);
            // An older campaign is brought up to date the first time it is read.
            if (CampaignStore.Head(files.GetValueOrDefault("campaign.md") ?? "").Format < CampaignStore.Format && store.Load(kept.Slug) is { Closed: null })
                foreach (var path in InMemory(kept.Slug).Concat(files.Keys)) o.Written.Add(path);
            _ = Settle(o);
            return true;
        }
        finally { opening.Release(); }
    }

    private async Task Settle(Opened o)
    {
        await Flush(o);
        Settled?.Invoke(o.Kept.Slug);
    }

    private IEnumerable<string> InMemory(string slug) => Directory.EnumerateFiles(root + slug, "*", SearchOption.AllDirectories)
        .Select(f => Path.GetRelativePath(root + slug, f).Replace('\\', '/')).Where(Keeps);

    // A backup is a copy beside the files, for a GM who can open their folder. Here nobody can.
    private static bool Keeps(string path) => !path.StartsWith(".studio/backups/") && !path.EndsWith(".tmp");

    private void Put(string slug, string path, string? text)
    {
        var file = Path.Combine(root + slug, path);
        if (text is null) { File.Delete(file); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, Encoding.UTF8.GetBytes(text));
    }

    private string? Now(string slug, string path) => Path.Combine(root + slug, path) is var file && File.Exists(file) ? Encoding.UTF8.GetString(File.ReadAllBytes(file)) : null;

    // ---- What the app writes

    private void Wrote(string file)
    {
        file = file.Replace('\\', '/');
        if (!file.StartsWith(root)) return;
        var parts = file[root.Length..].Split('/', 2);
        if (parts.Length < 2 || !Keeps(parts[1]) || !open.TryGetValue(parts[0], out var o)) return;
        o.Written.Add(parts[1]);
        if (o.Soon) return;
        o.Soon = true;
        storage.Busy(true);
        _ = Later();

        async Task Later()
        {
            // One save can write several files. They are kept together, once all of them are written.
            await Task.Yield();
            o.Soon = false;
            // On a PC, the pages hear of a change from the folder itself.
            if (o.Written.Any(w => !w.StartsWith(".studio/"))) store.Announce();
            await Settle(o);
        }
    }

    /// <summary>Brings the database up to date with what the app wrote.</summary>
    private async Task Flush(Opened o)
    {
        await o.Turn.WaitAsync();
        try
        {
            while (o.Written.Count > 0)
            {
                var slug = o.Kept.Slug;
                var paths = o.Written.ToList();
                o.Written.Clear();
                var texts = paths.Select(p => new Text(p, o.Known.GetValueOrDefault(p), Now(slug, p))).Where(t => t.Was != t.Now).ToList();
                if (texts.Count == 0) continue;
                Answer answer;
                try { answer = await storage.Save(slug, null, o.Kept.Rev, texts, [], []); }
                catch (StorageException)
                {
                    foreach (var p in paths) o.Written.Add(p);
                    Say("Your last changes aren't saved. This browser couldn't store them, and there may be no room left on this device. Keep this page open, make room, and then change something to try again.");
                    return;
                }
                if (answer.Clashes.Length > 0)
                {
                    await Newer(o);
                    // All of it or nothing, as on a PC.
                    if (open.ContainsKey(slug)) foreach (var t in texts) Put(slug, t.Path, o.Known.GetValueOrDefault(t.Path));
                    store.Announce();
                    Say(answer.Clashes.Contains("*") ? "This campaign was removed from this device in another tab." : "The same page was changed in another tab at the same moment. This tab now shows the other version. Make your last change again.");
                    return;
                }
                foreach (var t in texts) Know(o, t.Path, t.Now);
                // Another tab changed something in between.
                var alone = answer.Rev == o.Kept.Rev + 1;
                o.Kept = o.Kept with { Rev = answer.Rev };
                if (!alone) await Newer(o);
                Say(null);
            }
        }
        finally
        {
            storage.Busy(open.Values.Any(x => x.Written.Count > 0));
            o.Turn.Release();
        }
        Changed?.Invoke();
    }

    private static void Know(Opened o, string path, string? text) { if (text is null) o.Known.Remove(path); else o.Known[path] = text; }

    private void Say(string? problem)
    {
        if (problem == Problem) return;
        Problem = problem;
        Changed?.Invoke();
    }

    public void Understood() => Say(null);

    /// <summary>Takes over what another tab has kept. What this tab has written since stays, and is dealt with when it is kept.</summary>
    private async Task Newer(Opened o)
    {
        var slug = o.Kept.Slug;
        if ((await List()).FirstOrDefault(k => k.Slug == slug) is not { } kept) { Forget(slug); return; }
        var now = await storage.Texts(slug);
        foreach (var path in o.Known.Keys.Union(now.Keys).Where(p => o.Known.GetValueOrDefault(p) != now.GetValueOrDefault(p) && !o.Written.Contains(p)).ToList())
        {
            var text = now.GetValueOrDefault(path);
            Put(slug, path, text);
            Know(o, path, text);
        }
        o.Kept = kept;
        store.Announce();
    }

    /// <summary>Called from the browser when another tab kept something, or when this one comes back into view.</summary>
    [JSInvokable]
    public async Task Elsewhere(string? slug)
    {
        foreach (var o in open.Values.Where(o => slug is null || o.Kept.Slug == slug).ToList())
        {
            await o.Turn.WaitAsync();
            try { if ((await List()).FirstOrDefault(k => k.Slug == o.Kept.Slug) is not { } k || k.Rev != o.Kept.Rev) await Newer(o); }
            finally { o.Turn.Release(); }
            // Another program can have changed the folder while the GM was there.
            if (slug is null) Settled?.Invoke(o.Kept.Slug);
        }
        Changed?.Invoke();
    }

    /// <summary>Called from the browser with a picture for an entry. Returns what to write there, or why it wasn't saved.</summary>
    [JSInvokable]
    public async Task<Shown> Picture(string slug, byte[] bytes)
    {
        if (!open.TryGetValue(slug, out var o)) return new(null, "The campaign isn't open anymore.");
        if (bytes.Length > Images.Most) return new(null, "That picture is too big. The most is 20 MB.");
        if (Images.Extension(bytes) is not { } type) return new(null, "That isn't a PNG, JPEG, GIF or WebP picture.");
        var file = new SyncFile($"images/{DateTime.Now:yyyy-MM-dd-HHmmss-fff}{type}", SyncFile.IdOf(bytes));
        await o.Turn.WaitAsync();
        try
        {
            if (!await Keep(o, o.Kept with { Pictures = [.. o.Kept.Shown, file] }, [], [], [(file.Path, bytes)]))
                return new(null, "The picture wasn't saved, because the campaign was changed in another tab. Try again.");
        }
        catch (SyncException e) { return new(null, e.Message); }
        finally { o.Turn.Release(); }
        Settled?.Invoke(slug);
        return new($"![]({file.Path})", null);
    }

    /// <summary>Keeps everything given here or nothing. False if another tab was first. The caller has the turn.</summary>
    private async Task<bool> Keep(Opened o, Kept next, IReadOnlyList<Text> texts, IReadOnlyList<string> gone, IReadOnlyList<(string Path, byte[] Bytes)> pictures)
    {
        try
        {
            var answer = await storage.Save(next.Slug, next, o.Kept.Rev, texts, gone, pictures);
            if (answer.Clashes.Length > 0) { await Newer(o); return false; }
            foreach (var t in texts) Know(o, t.Path, t.Now);
            o.Kept = next with { Rev = answer.Rev };
            return true;
        }
        catch (StorageException) { throw new SyncException("The browser couldn't store it. There may be no room left on this device."); }
    }

    // ---- For the places that a campaign is synced with: see Syncs.cs

    /// <summary>This device, for an exchange with another place. Next says what to remember about that place afterwards.</summary>
    private sealed class Here(Shelf shelf, Opened o, Func<Kept, IReadOnlyList<SyncFile>, There, Kept> next) : IHere
    {
        public async Task<IReadOnlyDictionary<string, string>> Look()
        {
            await shelf.Flush(o);
            if (o.Written.Count > 0) throw new SyncException("Your last changes couldn't be kept on this device yet.");
            return o.Files();
        }

        public async Task<byte[]> Read(string path) => path.StartsWith("images/")
            ? await shelf.storage.Picture(o.Kept.Slug, path) ?? throw new SyncException($"{path} is missing on this device.")
            : Encoding.UTF8.GetBytes(o.Known[path]);

        public async Task<bool> Take(IReadOnlyDictionary<string, byte[]?> files, IReadOnlyDictionary<string, string> was, IReadOnlyDictionary<string, string> common, There there)
        {
            await shelf.Flush(o);
            await o.Turn.WaitAsync();
            try
            {
                var (mine, both) = (o.Files(), common.ToDictionary(StringComparer.Ordinal));
                var (texts, gone, pictures, shown) = (new List<Text>(), new List<string>(), new List<(string, byte[])>(), o.Kept.Shown.ToDictionary(p => p.Path));
                foreach (var (path, bytes) in files)
                {
                    if (mine.GetValueOrDefault(path) != was.GetValueOrDefault(path) || o.Written.Contains(path))
                    {
                        // Changed here since. What was common before stays that, so the next exchange sees both changes.
                        if (was.GetValueOrDefault(path) is { } old) both[path] = old; else both.Remove(path);
                        continue;
                    }
                    if (!path.StartsWith("images/")) texts.Add(new(path, o.Known.GetValueOrDefault(path), bytes is null ? null : Encoding.UTF8.GetString(bytes)));
                    else if (bytes is null) { gone.Add(path); shown.Remove(path); }
                    else { pictures.Add((path, bytes)); shown[path] = new(path, SyncFile.IdOf(bytes)); }
                }
                var name = texts.FirstOrDefault(t => t.Path == "campaign.md")?.Now is { } about ? CampaignStore.Head(about).Name ?? o.Kept.Slug : o.Kept.Name;
                var kept = next(o.Kept, [.. both.Select(f => new SyncFile(f.Key, f.Value))], there) with { Name = name, Pictures = [.. shown.Values] };
                if (!await shelf.Keep(o, kept, texts, gone, pictures)) return false;
                foreach (var t in texts.Where(t => !o.Written.Contains(t.Path))) shelf.Put(o.Kept.Slug, t.Path, t.Now);
                if (texts.Count > 0) shelf.store.Announce();
                return true;
            }
            finally { o.Turn.Release(); }
        }
    }

    /// <summary>This device's side of an exchange. Null if the campaign isn't open.</summary>
    public IHere? For(string slug, Func<Kept, IReadOnlyList<SyncFile>, There, Kept> next) => open.TryGetValue(slug, out var o) ? new Here(this, o, next) : null;

    /// <summary>The files of an open campaign, as every place names them.</summary>
    public IReadOnlyDictionary<string, string> Files(string slug) => open.TryGetValue(slug, out var o) ? o.Files() : new Dictionary<string, string>();

    /// <summary>Changes what is known about a campaign. False if another tab was first, or if it isn't open.</summary>
    public async Task<bool> Change(string slug, Func<Kept, Kept> how)
    {
        if (!open.TryGetValue(slug, out var o)) return false;
        await Flush(o);
        await o.Turn.WaitAsync();
        try { return await Keep(o, how(o.Kept), [], [], []); }
        finally { o.Turn.Release(); Changed?.Invoke(); }
    }

    // ---- Coming and going

    /// <summary>A name for a campaign's files that no other campaign on this device has.</summary>
    public async Task<string> Free(string wanted)
    {
        var taken = (await List()).Select(k => k.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var slug = wanted;
        for (var n = 2; taken.Contains(slug); n++) slug = $"{wanted}-{n}";
        return slug;
    }

    /// <summary>Puts a whole campaign on this device, in one step.</summary>
    public async Task Add(string slug, IReadOnlyDictionary<string, byte[]> files, Func<Kept, Kept>? more = null)
    {
        if (files.TryGetValue("campaign.md", out var about) && CampaignStore.Head(Encoding.UTF8.GetString(about)) is var head && head.Format > CampaignStore.Format)
            throw new SyncException("This campaign was saved by a newer version of Campaign Loom. Get the new version of this app first.");
        var pictures = files.Where(f => f.Key.StartsWith("images/")).ToList();
        var name = about is null ? slug : CampaignStore.Head(Encoding.UTF8.GetString(about)).Name ?? slug;
        var kept = new Kept(slug, name) { Pictures = [.. pictures.Select(p => new SyncFile(p.Key, SyncFile.IdOf(p.Value)))] };
        var fresh = new Opened(kept, []);
        if (!await Keep(fresh, more?.Invoke(kept) ?? kept, [.. files.Where(f => !f.Key.StartsWith("images/")).Select(f => new Text(f.Key, null, Encoding.UTF8.GetString(f.Value)))], [], [.. pictures.Select(p => (p.Key, p.Value))]))
            throw new SyncException("There is already a campaign with that name on this device.");
        await storage.Persist();
        Changed?.Invoke();
    }

    /// <summary>Every file of a campaign, to put in one file.</summary>
    public async Task<Dictionary<string, byte[]>> All(string slug)
    {
        if (!open.TryGetValue(slug, out var o)) throw new SyncException("This campaign isn't open.");
        var here = new Here(this, o, (k, _, _) => k);
        await here.Look();
        var all = new Dictionary<string, byte[]>();
        foreach (var path in o.Known.Keys.Concat(o.Kept.Shown.Select(p => p.Path))) all[path] = await here.Read(path);
        return all;
    }

    public async Task Remove(string slug)
    {
        await storage.Remove(slug);
        Forget(slug);
    }

    private void Forget(string slug)
    {
        open.Remove(slug);
        if (Directory.Exists(root + slug)) Directory.Delete(root + slug, true);
        store.Announce();
    }
}
