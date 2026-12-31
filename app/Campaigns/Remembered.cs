using System.Text.Json;

namespace CampaignLoom.Campaigns;

/// <summary>Small things the app remembers on this PC, in .studio/. None of it is part of the campaign.</summary>
public static class Remembered
{
    private static string PathFor(Campaign c, string name) => Path.Combine(c.Folder, ".studio", name + ".json");

    public static T Read<T>(Campaign c, string name) where T : new()
    {
        try { return File.Exists(PathFor(c, name)) ? JsonSerializer.Deserialize<T>(File.ReadAllText(PathFor(c, name))) ?? new() : new(); }
        catch (Exception e) when (e is JsonException or IOException) { return new(); }
    }

    public static void Write<T>(Campaign c, string name, T value)
    {
        // A campaign that was deleted from this PC must not come back as a folder with only this in it.
        if (!Directory.Exists(c.Folder)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(PathFor(c, name))!);
        CampaignStore.Write(PathFor(c, name), JsonSerializer.Serialize(value));
    }

    public record Reason(string Thread, string Why);

    /// <summary>The connections Claude suggested for a page.</summary>
    public static List<Reason> Reasons(Campaign c, CampaignThread t) => Read<List<Reason>>(c, $"connect-{t.Name}");
    public static void SaveReasons(Campaign c, CampaignThread t, List<Reason> reasons) => Write(c, $"connect-{t.Name}", reasons);

    /// <summary>The groups in the left column that aren't in their usual state, open or closed.</summary>
    public static HashSet<string> Flipped(Campaign c) => Read<HashSet<string>>(c, "topics");
    public static void SaveFlipped(Campaign c, HashSet<string> names) => Write(c, "topics", names);
}
