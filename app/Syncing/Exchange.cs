using System.Text;
using CampaignLoom.Campaigns;

namespace CampaignLoom.Syncing;

/// <summary>One file that is different on this device and in the other place. A side is null if the file was removed there.</summary>
public sealed record Clash(string Path, string? Mine, string? Theirs, string? Combined, string MineId, string TheirsId);

/// <summary>What the GM picked for a clash. It only counts for the two versions they were shown.</summary>
public sealed record Pick(string Use, string MineId, string TheirsId)
{
    public const string Mine = "mine", Theirs = "theirs", Combined = "combined";
}

/// <summary>What came of an exchange. Without a problem and clashes, both places hold the same.</summary>
public sealed record Exchanged(string? Problem, IReadOnlyList<Clash> Clashes, int Sent = 0, int Received = 0);

/// <summary>The device's side of an exchange.</summary>
public interface IHere
{
    /// <summary>The files as they are now, after everything written so far is on the device.</summary>
    Task<IReadOnlyDictionary<string, string>> Look();
    Task<byte[]> Read(string path);
    /// <summary>
    /// Takes in what came, all of it or nothing, and remembers what both places had in common. A file that isn't the one in "was" anymore is
    /// left alone, and the next exchange deals with it. False if nothing was taken in.
    /// </summary>
    Task<bool> Take(IReadOnlyDictionary<string, byte[]?> files, IReadOnlyDictionary<string, string> was, IReadOnlyDictionary<string, string> common, There there);
}

/// <summary>
/// Brings a campaign on this device and in another place to the same state. What only one side changed goes to the other. If both changed a
/// file, nothing goes anywhere until the GM has chosen. It never decides that by itself, and never by which one is newer.
/// </summary>
public static class Exchange
{
    /// <summary>What the two sides changed, by comparing both with what they had in common the last time.</summary>
    public static (List<string> Incoming, List<string> Outgoing, List<string> Both) Compare(IReadOnlyDictionary<string, string> mine, IReadOnlyDictionary<string, string> theirs, IReadOnlyDictionary<string, string> common)
    {
        var (incoming, outgoing, both) = (new List<string>(), new List<string>(), new List<string>());
        foreach (var path in mine.Keys.Union(theirs.Keys).Order(StringComparer.Ordinal))
        {
            var (m, t, b) = (mine.GetValueOrDefault(path), theirs.GetValueOrDefault(path), common.GetValueOrDefault(path));
            if (m == t) continue;
            (m == b ? incoming : t == b ? outgoing : both).Add(path);
        }
        return (incoming, outgoing, both);
    }

    public static async Task<Exchanged> Run(IHere here, ISyncPlace other, IReadOnlyDictionary<string, string> common, string? note, IReadOnlyDictionary<string, Pick>? picks = null)
    {
        // Someone can write a file on either side between two steps. Then the only safe thing is to look again.
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var there = await other.Look();
            var mine = await here.Look();
            var theirs = there.Files;
            // An emptied folder or a new repository with an old name would otherwise look as if everything had been removed on purpose.
            if (common.Count > 0 && !theirs.ContainsKey("campaign.md")) return new($"{other.Name} no longer has this campaign, so nothing was changed. It is still complete on this device.", []);
            var (incoming, outgoing, both) = Compare(mine, theirs, common);
            // Taking this in would leave the GM with a campaign that this app can't open.
            if (theirs.TryGetValue("campaign.md", out var about) && about != mine.GetValueOrDefault("campaign.md")
                && CampaignStore.Head(Encoding.UTF8.GetString((await One(other, there, "campaign.md", about))!)).Format > CampaignStore.Format)
                return new($"Not synced. {other.Name} has this campaign from a newer version of Campaign Loom. Get the new version of this app first.", []);
            var (clashes, joined) = (new List<Clash>(), new Dictionary<string, byte[]>());
            foreach (var path in both)
            {
                var (m, t) = (mine.GetValueOrDefault(path), theirs.GetValueOrDefault(path));
                var clash = await Show(here, other, there, path, m, t, common.GetValueOrDefault(path));
                if (picks?.GetValueOrDefault(path) is not { } pick || pick.MineId != clash.MineId || pick.TheirsId != clash.TheirsId || pick.Use == Pick.Combined && clash.Combined is null) { clashes.Add(clash); continue; }
                if (pick.Use == Pick.Theirs) incoming.Add(path); else outgoing.Add(path);
                if (pick.Use == Pick.Combined) joined[path] = Encoding.UTF8.GetBytes(clash.Combined!);
            }
            if (clashes.Count > 0) return new(null, clashes);

            // Everything that comes is here and complete before anything is sent.
            var taken = new Dictionary<string, byte[]?>();
            await other.Get(there, [.. incoming.Where(theirs.ContainsKey).Select(p => new SyncFile(p, theirs[p]))], (f, bytes) => { lock (taken) taken[f.Path] = bytes; return Task.CompletedTask; });
            foreach (var path in incoming.Where(p => !theirs.ContainsKey(p))) taken[path] = null;
            foreach (var (path, bytes) in joined) taken[path] = bytes;
            var after = theirs.ToDictionary(StringComparer.Ordinal);
            if (outgoing.Count > 0)
            {
                var sent = new Dictionary<string, byte[]?>();
                foreach (var path in outgoing)
                {
                    sent[path] = joined.TryGetValue(path, out var both2) ? both2 : mine.ContainsKey(path) ? await here.Read(path) : null;
                    if (sent[path] is { } bytes) after[path] = SyncFile.IdOf(bytes); else after.Remove(path);
                }
                // It changed while it was being read.
                if (outgoing.Any(p => !joined.ContainsKey(p) && after.GetValueOrDefault(p) != mine.GetValueOrDefault(p))) continue;
                if (await other.Send(there, sent, note) is not { } next) continue;
                there = next;
            }
            if (!await here.Take(taken, mine, after, there with { Files = after })) return new("The campaign was changed in another tab at the same moment. Sync again.", []);
            return new(null, [], outgoing.Count, incoming.Count + joined.Count);
        }
        return new("Files kept changing while this was syncing. Your changes are safe on this device. Try again in a moment.", []);
    }

    private static async Task<byte[]?> One(ISyncPlace other, There there, string path, string? sha)
    {
        if (sha is null) return null;
        byte[]? found = null;
        await other.Get(there, [new(path, sha)], (_, bytes) => { found = bytes; return Task.CompletedTask; });
        return found;
    }

    private static async Task<Clash> Show(IHere here, ISyncPlace other, There there, string path, string? mine, string? theirs, string? common)
    {
        if (path.StartsWith("images/")) return new(path, mine is null ? null : "A picture", theirs is null ? null : "Another picture", null, mine ?? "", theirs ?? "");
        var m = mine is null ? null : Encoding.UTF8.GetString(await here.Read(path));
        var t = await One(other, there, path, theirs) is { } bytes ? Encoding.UTF8.GetString(bytes) : null;
        var old = common is null || m is null || t is null ? null : await other.Old(common);
        return new(path, m, t, old is null ? null : Combine(m!, old, t!), mine ?? "", theirs ?? "");
    }

    /// <summary>Both sets of changes in one text. Null if they touch the same or neighboring lines, or if the result can't be read.</summary>
    public static string? Combine(string mine, string old, string theirs)
    {
        // Each line keeps its end, so a missing last one is a difference too.
        static List<string> Lines(string text) => [.. System.Text.RegularExpressions.Regex.Matches(text, "[^\n]*\n|[^\n]+").Select(m => m.Value)];
        var (o, a, b) = (Lines(old), Lines(mine), Lines(theirs));
        int[] Same(List<string> other)
        {
            var at = Enumerable.Repeat(-1, o.Count).ToArray();
            foreach (var (i, j) in Differences.Steps(o, other)) if (i >= 0 && j >= 0) at[i] = j;
            return at;
        }
        var (inA, inB) = (Same(a), Same(b));
        var (io, ia, ib) = (0, 0, 0);
        var all = new StringBuilder();
        while (true)
        {
            var next = io;
            while (next < o.Count && (inA[next] < 0 || inB[next] < 0)) next++;
            var (endA, endB) = next < o.Count ? (inA[next], inB[next]) : (a.Count, b.Count);
            var (was, x, y) = (string.Concat(o[io..next]), string.Concat(a[ia..endA]), string.Concat(b[ib..endB]));
            if (x != was && y != was && x != y) return null;
            all.Append(x != was ? x : y);
            if (next == o.Count) break;
            all.Append(o[next]);
            (io, ia, ib) = (next + 1, endA + 1, endB + 1);
        }
        return CampaignStore.IsReadable(all.ToString()) ? all.ToString() : null;
    }
}
