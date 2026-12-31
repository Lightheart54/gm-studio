using System.Security.Cryptography;
using System.Text;
using CampaignLoom.Campaigns;

namespace CampaignLoom.Syncing;

/// <summary>One file of a campaign, as every place names it. Sha is Git's own name for exactly these bytes.</summary>
public sealed record SyncFile(string Path, string Sha)
{
    /// <summary>True for what the app reads. The rest, such as a README, stays where it is.</summary>
    public static bool Belongs(string path) => path.Split('/') switch
    {
        ["campaign.md" or "topics.md" or ".gitignore" or ".gitattributes"] => true,
        ["images", var name] => name.Length > 0,
        [var folder, var name] => CampaignStore.Kinds.Contains(folder) && name.EndsWith(".md", StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>Git's name for a file with these bytes.</summary>
    public static string IdOf(byte[] bytes) =>
        Convert.ToHexStringLower(SHA1.HashData([.. Encoding.ASCII.GetBytes($"blob {bytes.Length}\0"), .. bytes]));
}

/// <summary>Something went wrong with another place. The message is for the GM.</summary>
public class SyncException(string message) : Exception(message);

/// <summary>What another place holds at one moment. The names are Git's, so the same file has the same one everywhere.</summary>
public sealed record There(IReadOnlyDictionary<string, string> Files, string? Moment = null);

/// <summary>
/// One place outside the app that keeps a campaign too, such as a repository on GitHub or a folder. A new place only has to do this much.
/// What happens when both sides changed something is the same for all of them, and is in <see cref="Exchange"/>.
/// </summary>
public interface ISyncPlace
{
    /// <summary>What to call it in a message.</summary>
    string Name { get; }
    Task<There> Look();
    Task Get(There there, IReadOnlyList<SyncFile> files, Func<SyncFile, byte[], Task> got);
    /// <summary>A text that both sides started from. Null if it can't be had.</summary>
    Task<string?> Old(string sha);
    /// <summary>
    /// Writes these files there, and deletes those without bytes. Returns the moment after that, or null if something changed there since it was looked at. Then it has to be looked at again.
    /// It may stop halfway: what already arrived is then the same on both sides, and the next exchange sends the rest.
    /// </summary>
    Task<There?> Send(There there, IReadOnlyDictionary<string, byte[]?> files, string? note);
    /// <summary>What the place needs to know the next time, in its own words, such as when each file was written. The app only keeps it.</summary>
    string? State => null;
}
