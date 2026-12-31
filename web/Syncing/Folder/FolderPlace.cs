using System.Text.Json;
using CampaignLoom.Campaigns;
using CampaignLoom.Syncing;
using Microsoft.JSInterop;

namespace CampaignLoom.Web;

/// <summary>A file in a folder, as it was the last time. While the stamp is the same, the file is too, and it needn't be read again.</summary>
public sealed record Stamped(string Path, string Stamp, string Sha);

/// <summary>A folder on this PC that the GM chose: see folder in device.js. It never touches files that aren't part of a campaign, such as a .git folder.</summary>
public sealed class FolderPlace(IJSRuntime js, string slug, SyncLink? link) : ISyncPlace
{
    private readonly Stamped[] before = link?.State is { } state ? JsonSerializer.Deserialize<Stamped[]>(state)! : [];
    private readonly HashSet<string> common = [.. link?.Common.Select(f => f.Path) ?? []];

    public sealed record Found(string Path, string Stamp);

    public string Name => "The folder";

    /// <summary>The files as they are in the folder after the exchange.</summary>
    private Dictionary<string, Stamped> Now = [];
    public string State => JsonSerializer.Serialize(Now.Values.ToArray());

    public async Task<There> Look()
    {
        var known = before.Concat(Now.Values).GroupBy(s => s.Path).ToDictionary(g => g.Key, g => g.Last());
        var now = new Dictionary<string, Stamped>();
        foreach (var f in await Try(() => js.InvokeAsync<Found[]>("folder.list", slug, CampaignStore.Kinds.Append("images").ToArray())))
        {
            // The browser first makes an empty file and then fills it. One that is left over from a write that was cut off isn't what the GM wrote.
            if (!SyncFile.Belongs(f.Path) || f.Stamp.EndsWith(" 0") && !common.Contains(f.Path)) continue;
            now[f.Path] = known.TryGetValue(f.Path, out var k) && k.Stamp == f.Stamp ? k : new(f.Path, f.Stamp, SyncFile.IdOf(await Bytes(f.Path)));
        }
        Now = now;
        return new(now.Values.ToDictionary(s => s.Path, s => s.Sha));
    }

    public async Task Get(There there, IReadOnlyList<SyncFile> files, Func<SyncFile, byte[], Task> got)
    {
        foreach (var f in files)
        {
            var bytes = await Bytes(f.Path);
            if (SyncFile.IdOf(bytes) != f.Sha) throw new SyncException($"{f.Path} changed while it was being read. Try again.");
            await got(f, bytes);
        }
    }

    // A folder has no history, so both changes can't be put together. The GM picks one.
    public Task<string?> Old(string sha) => Task.FromResult<string?>(null);

    public async Task<There?> Send(There there, IReadOnlyDictionary<string, byte[]?> files, string? note)
    {
        // What belongs to a page goes after it, so another program that looks meanwhile finds the page.
        foreach (var (path, bytes) in files.OrderBy(f => f.Key.StartsWith("entries/")))
        {
            if (await Try(() => js.InvokeAsync<string?>("folder.write", slug, path, bytes, Now.GetValueOrDefault(path)?.Stamp)) is not { } stamp) return null;
            if (bytes is null) Now.Remove(path); else Now[path] = new(path, stamp, SyncFile.IdOf(bytes));
        }
        return there;
    }

    private Task<byte[]> Bytes(string path) => Try(() => js.InvokeAsync<byte[]>("folder.read", slug, path));

    private static async Task<T> Try<T>(Func<ValueTask<T>> what)
    {
        try { return await what(); }
        catch (JSException e) { throw new SyncException($"The folder couldn't be used. It may have been moved, or another program is using a file. {e.Message.Split('\n')[0]}"); }
    }
}
