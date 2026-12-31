using System.Text.Json;
using System.Text.Json.Serialization;
using CampaignLoom.Syncing;
using Microsoft.JSInterop;

namespace CampaignLoom.Web;

[JsonSerializable(typeof(Kept))]
[JsonSerializable(typeof(List<Kept>))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
public sealed partial class KeptJson : JsonSerializerContext;

/// <summary>Keeps campaigns in the browser's own database: see device.js.</summary>
public sealed class BrowserStorage(IJSRuntime js) : ICampaignStorage
{
    public Task<List<Kept>> List() => Try(async () =>
        JsonSerializer.Deserialize(await js.InvokeAsync<string>("device.list"), KeptJson.Default.ListKept)!.Select(Upgraded).ToList());

    public Task<Dictionary<string, string>> Texts(string slug) => Try(async () =>
        JsonSerializer.Deserialize(await js.InvokeAsync<string>("device.texts", slug), KeptJson.Default.DictionaryStringString)!);

    public Task<byte[]?> Picture(string slug, string path) => Try(async () => await js.InvokeAsync<byte[]?>("device.picture", slug, path));

    public Task<Answer> Save(string slug, Kept? next, int rev, IReadOnlyList<Text> texts, IReadOnlyList<string> gone, IReadOnlyList<(string Path, byte[] Bytes)> pictures) => Try(async () =>
    {
        if (pictures.Count > 0) await js.InvokeVoidAsync("device.begin");
        foreach (var (path, bytes) in pictures) await js.InvokeVoidAsync("device.add", path, bytes);
        return await js.InvokeAsync<Answer>("device.save", slug, next is null ? null : JsonSerializer.Serialize(next, KeptJson.Default.Kept), rev, texts, gone);
    });

    public Task Remove(string slug) => Try(async () => { await js.InvokeVoidAsync("device.remove", slug); return true; });
    public Task Persist() => Try(async () => { await js.InvokeVoidAsync("device.persist"); return true; });
    public void Busy(bool on) { try { ((IJSInProcessRuntime)js).InvokeVoid("device.busy", on); } catch (JSException) { } }

    /// <summary>What the first versions wrote only knew GitHub. They also tied the example to its own repository, where nobody's changes belong.</summary>
    internal static Kept Upgraded(Kept k)
    {
        if (k.Repo is null && k.Files is null) return k;
        var files = k.Files ?? [];
        return k with
        {
            Repo = null, Commit = null, Files = null,
            Pictures = k.Pictures ?? [.. files.Where(f => f.Path.StartsWith("images/"))],
            Links = k.Repo is null or MakesCampaigns.Example ? k.Links : [new SyncLink(GitHubSync.Name, k.Repo, k.Commit, files)],
        };
    }

    private static async Task<T> Try<T>(Func<Task<T>> what)
    {
        try { return await what(); }
        catch (JSException e) { throw new StorageException(e.Message); }
    }
}
