using System.IO.Compression;
using CampaignLoom.Campaigns;
using CampaignLoom.Syncing;

namespace CampaignLoom.Web;

/// <summary>A whole campaign in one zip file, as the PC app makes and opens them. It has no history here, because that is only on GitHub.</summary>
public static class WebCopies
{
    /// <summary>The most that is taken out of a file, so a crafted one can't fill the device.</summary>
    public const long Most = 512L << 20;

    public static string FileName(string name, DateTime day) =>
        $"{(string.Join(' ', name.Split([.. "<>:\"/\\|?* "], StringSplitOptions.RemoveEmptyEntries)).Trim('.') is { Length: > 0 } clean ? clean : "Campaign")} {day:yyyy-MM-dd}.zip";

    public static byte[] Pack(IReadOnlyDictionary<string, byte[]> files)
    {
        using var all = new MemoryStream();
        using (var zip = new ZipArchive(all, ZipArchiveMode.Create, true))
            foreach (var (path, bytes) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                using var to = zip.CreateEntry(path, path.StartsWith("images/") ? CompressionLevel.Fastest : CompressionLevel.Optimal).Open();
                to.Write(bytes);
            }
        return all.ToArray();
    }

    /// <summary>Only the campaign's own files are taken out, and the rest is left in the zip.</summary>
    public static async Task<Dictionary<string, byte[]>> Unpack(Stream file)
    {
        // A zip is read from its end, which a file from the browser can't do.
        using var whole = new MemoryStream();
        await file.CopyToAsync(whole);
        var files = new Dictionary<string, byte[]>();
        try
        {
            using var zip = new ZipArchive(whole, ZipArchiveMode.Read);
            var left = Most;
            foreach (var e in zip.Entries.Where(e => SyncFile.Belongs(e.FullName) && !e.FullName.Contains('\\')))
            {
                using var from = e.Open();
                using var to = new MemoryStream();
                var buffer = new byte[81920];
                for (int n; (n = from.Read(buffer)) > 0; to.Write(buffer, 0, n)) if ((left -= n) < 0) throw new InvalidDataException("It wasn't opened, because it is too big for a campaign.");
                files[e.FullName] = to.ToArray();
            }
        }
        catch (InvalidDataException e) when (!e.Message.StartsWith("It wasn't")) { throw new InvalidDataException("This file can't be read. It may be damaged, or not a copy of a campaign."); }
        return files.Keys.Any(f => f == "campaign.md" || CampaignStore.Kinds.Any(k => f.StartsWith(k + "/"))) ? files : throw new InvalidDataException("This isn't a copy of a campaign.");
    }
}
