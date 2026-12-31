using System.Text;
using CampaignLoom.Campaigns;
using CampaignLoom.Syncing;
using CampaignLoom.Web;
using Xunit;

namespace CampaignLoom.Tests;

/// <summary>The web app's saving and syncing, with a storage and a place that are only in memory.</summary>
public sealed class ShelfTests : IDisposable
{
    private sealed class Memory : ICampaignStorage
    {
        public Dictionary<string, Kept> Campaigns { get; } = [];
        public Dictionary<(string, string), string> Files { get; } = [];
        public bool Full { get; set; }

        public Task<List<Kept>> List() => Task.FromResult(Campaigns.Values.ToList());
        public Task<Dictionary<string, string>> Texts(string slug) => Task.FromResult(Files.Where(f => f.Key.Item1 == slug).ToDictionary(f => f.Key.Item2, f => f.Value));
        public Task<byte[]?> Picture(string slug, string path) => Task.FromResult<byte[]?>(null);
        public Task Remove(string slug) { Campaigns.Remove(slug); return Task.CompletedTask; }
        public Task Persist() => Task.CompletedTask;
        public void Busy(bool on) { }

        public Task<Answer> Save(string slug, Kept? next, int rev, IReadOnlyList<Text> texts, IReadOnlyList<string> gone, IReadOnlyList<(string Path, byte[] Bytes)> pictures)
        {
            if (Full) throw new StorageException("full");
            var now = Campaigns.GetValueOrDefault(slug);
            var clashes = texts.Where(t => Files.GetValueOrDefault((slug, t.Path)) != t.Was).Select(t => t.Path).ToList();
            if (next is null ? now is null : (now?.Rev ?? 0) != rev) clashes.Add("*");
            if (clashes.Count > 0) return Task.FromResult(new Answer(rev, [.. clashes]));
            foreach (var t in texts) if (t.Now is null) Files.Remove((slug, t.Path)); else Files[(slug, t.Path)] = t.Now;
            Campaigns[slug] = (next ?? now!) with { Rev = (now?.Rev ?? 0) + 1 };
            return Task.FromResult(new Answer(Campaigns[slug].Rev, []));
        }
    }

    private sealed class Place : ISyncService, ISyncPlace
    {
        public Dictionary<string, string> Files { get; } = [];
        public string Id { get; init; } = "somewhere";
        public bool Automatic { get; init; }
        public bool Locked { get; set; }
        public string There => "somewhere";
        public string Name => "Somewhere";
        public string State => "mine";
        public Type Card => typeof(object);
        public string Describe(SyncLink link) => link.Where;
        public Task<ISyncPlace?> Open(string slug, SyncLink link, bool asking) => Task.FromResult<ISyncPlace?>(Locked ? null : this);
        public Task<There> Look() => Task.FromResult(new There(Files.ToDictionary(f => f.Key, f => SyncFile.IdOf(Encoding.UTF8.GetBytes(f.Value)))));
        public async Task Get(There there, IReadOnlyList<SyncFile> files, Func<SyncFile, byte[], Task> got) { foreach (var f in files) await got(f, Encoding.UTF8.GetBytes(Files[f.Path])); }
        public Task<string?> Old(string sha) => Task.FromResult<string?>(null);
        public Task<There?> Send(There there, IReadOnlyDictionary<string, byte[]?> files, string? note)
        {
            foreach (var (path, bytes) in files) if (bytes is null) Files.Remove(path); else Files[path] = Encoding.UTF8.GetString(bytes);
            return Task.FromResult<There?>(there);
        }
    }

    private readonly string root = Directory.CreateTempSubdirectory("campaign-loom").FullName;
    private readonly Memory memory = new();
    private readonly CampaignStore store;
    private readonly Shelf shelf;

    public ShelfTests()
    {
        store = new(root);
        shelf = new(memory, store, root);
    }

    public void Dispose() => Directory.Delete(root, true);

    private async Task Begin()
    {
        await shelf.Add("game", new Dictionary<string, byte[]> { ["campaign.md"] = "---\nformat: 3\n---\n# Game\n"u8.ToArray(), ["threads/a.md"] = "---\ntype: thread\ntitle: A\n---\nBody\n"u8.ToArray() });
        Assert.True(await shelf.Open("game"));
    }

    private void Edit(string body)
    {
        var c = store.Load("game")!;
        CampaignStore.Write(Path.Combine(c.Folder, "threads", "a.md"), $"---\ntype: thread\ntitle: A\n---\n{body}\n");
    }

    private static async Task Until(Func<bool> what)
    {
        for (var n = 0; n < 200 && !what(); n++) await Task.Delay(10);
        Assert.True(what());
    }

    [Fact]
    public async Task What_the_app_writes_is_kept_at_once()
    {
        await Begin();
        Edit("Changed");
        await Until(() => memory.Files[("game", "threads/a.md")].Contains("Changed"));
        Assert.Null(shelf.Problem);
    }

    [Fact]
    public async Task What_couldnt_be_kept_is_said_and_tried_again()
    {
        await Begin();
        memory.Full = true;
        Edit("First");
        await Until(() => shelf.Problem is not null);
        memory.Full = false;
        CampaignStore.Write(Path.Combine(root, "game", "topics.md"), "---\ntopics: []\n---\n");
        await Until(() => memory.Files[("game", "threads/a.md")].Contains("First"));
        await Until(() => shelf.Problem is null);
    }

    [Fact]
    public async Task A_page_another_tab_changed_is_shown_and_not_written_over()
    {
        await Begin();
        memory.Files[("game", "threads/a.md")] = "---\ntype: thread\ntitle: A\n---\nTheirs\n";
        Edit("Mine");
        await Until(() => shelf.Problem is not null);
        Assert.Contains("Theirs", memory.Files[("game", "threads/a.md")]);
        Assert.Contains("Theirs", File.ReadAllText(Path.Combine(root, "game", "threads", "a.md")));
    }

    [Fact]
    public async Task Two_places_each_remember_what_they_had()
    {
        await Begin();
        var (chosen, auto) = (new Place { Id = "chosen" }, new Place { Id = "auto", Automatic = true });
        var syncs = new Syncs(shelf, [chosen, auto]);
        Assert.Null((await syncs.Start("game", new("chosen", "x", null, []))).Problem);
        Assert.Null((await syncs.Start("game", new("auto", "y", null, []))).Problem);
        Edit("Changed");
        await Until(() => auto.Files["threads/a.md"].Contains("Changed"));
        Assert.DoesNotContain("Changed", chosen.Files["threads/a.md"]);
        Assert.Equal(["threads/a.md"], syncs.Waiting("game"));

        await syncs.Run("game", "chosen");
        Assert.Contains("Changed", chosen.Files["threads/a.md"]);
        Assert.Empty(syncs.Waiting("game"));
        Assert.All(memory.Campaigns["game"].Places, l => Assert.Equal(("mine", 2), (l.State, l.Common.Count)));

        // What comes from one goes on to the one that syncs by itself.
        chosen.Files["threads/a.md"] = "---\ntype: thread\ntitle: A\n---\nFrom afar\n";
        Assert.Equal(1, (await syncs.Run("game", "chosen")).Received);
        await Until(() => auto.Files["threads/a.md"].Contains("From afar"));
    }

    [Fact]
    public async Task A_place_that_needs_the_gm_is_not_a_failure_and_changes_nothing()
    {
        await Begin();
        var place = new Place { Automatic = true, Locked = true };
        var syncs = new Syncs(shelf, [place]);
        var done = await syncs.Start("game", new("somewhere", "x", null, []));
        Assert.True(syncs.Blocked("game", "somewhere") && syncs.Stuck("game"));
        Assert.Equal((null, 0), (done.Problem, place.Files.Count));
        place.Locked = false;
        await syncs.Run("game", "somewhere", asking: true);
        Assert.False(syncs.Stuck("game"));
        Assert.Equal(2, place.Files.Count);
    }
}
