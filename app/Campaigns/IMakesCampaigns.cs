using System.Text;

namespace CampaignLoom.Campaigns;

/// <summary>What came of making a campaign. A note is something the GM should know although the campaign was made.</summary>
public sealed record NewCampaign(string? Slug, string? Problem, string? Note = null);

/// <summary>What the page for a new campaign needs. The PC app makes them in a folder with Git, and the web app in the browser.</summary>
public interface IMakesCampaigns
{
    /// <summary>False where a new campaign would be lost.</summary>
    bool Available { get; }
    /// <summary>Why a campaign can't have this name, or null if it can.</summary>
    string? Refuse(string name);
    Task<NewCampaign> Make(string name, bool fromExample);
}

/// <summary>What a new campaign is made of, wherever it is kept.</summary>
public static class MakingCampaigns
{
    public const string ExampleName = "The Empty Ferry";

    /// <summary>The files of a campaign with nothing in it yet.</summary>
    internal static readonly (string File, string Text)[] Empty =
    [
        (".gitignore", "# Chats and backups the app keeps on this PC\n.studio/\n*.md.tmp\n"),
        (".gitattributes", "* text=auto eol=lf\n*.png binary\n"),
        ("campaign.md", $"---\nformat: {CampaignStore.Format}\n---\n"),
    ];

    /// <summary>The folder a campaign with this name gets.</summary>
    public static string FolderFor(string name) => ThreadEditor.FileName(name, "campaign");

    /// <summary>
    /// The example's tag that fits this version of the app: the newest that isn't newer than the app. Null if there is none, and then the
    /// newest example is used. The tags are named after the app's versions, such as v0.1.0: see "Releases" in DESIGN.md.
    /// </summary>
    internal static string? For(Version app, IEnumerable<string> tags) => tags
        .Select(t => System.Text.RegularExpressions.Regex.Match(t, @"^v(\d{1,6}\.\d{1,6}\.\d{1,6})$")).Where(m => m.Success)
        .Select(m => (Tag: m.Value, Version: Version.Parse(m.Groups[1].Value)))
        .Where(t => t.Version <= new Version(app.Major, app.Minor, Math.Max(app.Build, 0))).OrderByDescending(t => t.Version).Select(t => t.Tag).FirstOrDefault();

    internal static string Clean(string name) => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Puts the name in campaign.md, and keeps whatever else is in it.</summary>
    internal static void Rename(string folder, string name)
    {
        var file = Path.Combine(folder, "campaign.md");
        var lines = File.Exists(file) ? File.ReadAllText(file).ReplaceLineEndings("\n").TrimEnd('\n').Split('\n').ToList() : [];
        // The part between the --- lines isn't text, and a comment in it looks like a title.
        var start = lines is ["---", ..] ? lines.IndexOf("---", 1) + 1 : 0;
        var title = lines.FindIndex(start, l => l.StartsWith("# "));
        if (title >= 0) lines[title] = $"# {name}"; else lines.Insert(start, $"# {name}");
        Write(folder, "campaign.md", string.Join('\n', lines) + "\n");
    }

    internal static void Write(string folder, string file, string text) => File.WriteAllText(Path.Combine(folder, file), text, new UTF8Encoding(false));
}
