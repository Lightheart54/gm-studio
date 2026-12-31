namespace CampaignLoom.Campaigns;

/// <summary>Pictures in entries. They are kept in the campaign's images/ folder, so they travel with it.</summary>
public static partial class Images
{
    internal const int Most = 20 * 1024 * 1024;
    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png", [".jpg"] = "image/jpeg", [".gif"] = "image/gif", [".webp"] = "image/webp",
    };

    /// <summary>What the file really is, from its first bytes. Null for anything that isn't a picture the app shows.</summary>
    public static string? Extension(ReadOnlySpan<byte> start) =>
        start.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47]) ? ".png" : start.StartsWith<byte>([0xFF, 0xD8, 0xFF]) ? ".jpg"
        : start.StartsWith("GIF8"u8) ? ".gif" : start.Length > 12 && start.StartsWith("RIFF"u8) && start[8..].StartsWith("WEBP"u8) ? ".webp" : null;

    /// <summary>Saves a picture under a new name and returns what to write in an entry.</summary>
    public static string? Save(Campaign c, byte[] bytes)
    {
        if (Extension(bytes) is not { } ext) return null;
        var folder = Directory.CreateDirectory(Path.Combine(c.Folder, "images")).FullName;
        var name = $"{DateTime.Now:yyyy-MM-dd-HHmmss-fff}{ext}";
        using (var file = new FileStream(Path.Combine(folder, name), FileMode.CreateNew)) file.Write(bytes);
        return $"![](images/{name})";
    }

    /// <summary>The pictures from the campaign's folder that a text shows, with what kind each is.</summary>
    public static IReadOnlyList<(string Type, string Path)> In(Campaign c, string text) => [.. Shown().Matches(text).Select(m => Uri.UnescapeDataString(m.Groups[1].Value)).Distinct()
        .Select(n => Find(c, n)).OfType<string>().Select(p => (Types[Path.GetExtension(p)], p))];

    [System.Text.RegularExpressions.GeneratedRegex(@"images/([^\s()""'<>/\\]+)")] private static partial System.Text.RegularExpressions.Regex Shown();

    public static string? Find(Campaign c, string name)
    {
        var folder = Path.Combine(c.Folder, "images");
        // Matching against real files keeps a crafted name from leaving the folder.
        return !Directory.Exists(folder) || !Types.ContainsKey(Path.GetExtension(name)) ? null
            : Directory.GetFiles(folder).FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase));
    }
}
