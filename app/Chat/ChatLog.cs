using System.Text.Json;
using System.Text.Json.Serialization;
using CampaignLoom.Campaigns;

namespace CampaignLoom.Chat;

/// <summary>
/// The role is gm, or claude for any AI. By is the name of that AI, unless it is Claude. Model and From are what the GM saw where they
/// chose it, such as "Claude Opus" and "Claude". Messages from before 2026-12-30 don't have those two.
/// </summary>
public record ChatMessage(string Role, string Text, int Proposed = 0, string? By = null, string? Model = null, string? From = null);

/// <summary>A conversation. Each session step has one and a thread can have several, so none inherits another's chatter.</summary>
public class ChatLog
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public string? SessionId { get; set; }
    public string? LastBrief { get; set; }
    /// <summary>Which AI those two are for. Chats from before 2026-12-28 don't say, and are all from Claude Code.</summary>
    public string? By { get; set; }

    /// <summary>What it takes to go on with this conversation.</summary>
    [JsonIgnore]
    public ChatKept? Kept
    {
        get => SessionId is null ? null : new(By ?? FirstAi.Id, SessionId, LastBrief);
        set => (By, SessionId, LastBrief) = (value?.By, value?.Id, value?.Brief);
    }
    /// <summary>What the GM wrote but Claude hasn't answered, so leaving the page doesn't lose it.</summary>
    public string? Draft { get; set; }
    public List<ChatMessage> Messages { get; set; } = [];
    /// <summary>Claude's ideas the GM hasn't answered. They are not part of the campaign.</summary>
    public List<Proposal> Suggestions { get; set; } = [];
    /// <summary>What the GM changed about what this chat can see.</summary>
    public ChatPicks Picks { get; set; } = new();
    /// <summary>What its tab says. Only for a thread's extra chats.</summary>
    public string? Title { get; set; }
    /// <summary>Closed by the GM. Its file is kept, so it can be opened again.</summary>
    public bool Closed { get; set; }

    /// <summary>A thread's extra chats, oldest first. They are named after its first one, with a number.</summary>
    public static IReadOnlyList<(string Name, ChatLog Chat)> Extra(string folder, string first) => Numbers(folder, first)
        .Select(n => $"{first}~{n}").Select(name => (name, Load(folder, name))).ToList();

    /// <summary>Starts another chat beside a thread's first one, and returns its name.</summary>
    public static string Start(string folder, string first, string title, ChatPicks picks)
    {
        var name = $"{first}~{Numbers(folder, first).DefaultIfEmpty(1).Max() + 1}";
        new ChatLog { Title = title, Picks = picks }.Save(folder, name);
        return name;
    }

    private static IEnumerable<int> Numbers(string folder, string first)
    {
        var chats = Path.Combine(folder, ".studio", "chats");
        return !Directory.Exists(chats) ? [] : Directory.GetFiles(chats, first + "~*.json")
            .Select(f => int.TryParse(Path.GetFileNameWithoutExtension(f)[(first.Length + 1)..], out var n) ? n : 0).Where(n => n > 0).Order();
    }

    private static string PathFor(string folder, string name) =>
        Path.Combine(folder, ".studio", "chats", $"{name}.json");

    public static ChatLog Load(string folder, string name)
    {
        var path = PathFor(folder, name);
        try { return File.Exists(path) ? JsonSerializer.Deserialize<ChatLog>(File.ReadAllText(path), Json) ?? new() : new(); }
        catch (JsonException) { return new(); }
    }

    public void Save(string folder, string name)
    {
        // A reply can arrive after its campaign was deleted from this PC. Saving it would bring the folder back.
        if (!Directory.Exists(folder)) return;
        var path = PathFor(folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Campaigns.CampaignStore.Write(path, JsonSerializer.Serialize(this, Json));
    }
}
