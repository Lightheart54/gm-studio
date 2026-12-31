using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CampaignLoom.Campaigns;
using CampaignLoom.Chat;

namespace CampaignLoom.Modules.Brainstorming;

/// <summary>What to do about something the campaign already says.</summary>
public static class Clash
{
    /// <summary>It is the same thing, so nothing new is made and the words only point there.</summary>
    public const string Same = "same";
    public const string Replace = "replace", Both = "both";
}

/// <summary>One thing waiting for its place. It is no part of the campaign until the GM accepts it.</summary>
public class Placing
{
    public int Number { get; set; }
    /// <summary>The entry its words are in, those words as the file has them, and where they were when it was added.</summary>
    public string Part { get; set; } = "";
    public string Words { get; set; } = "";
    public int At { get; set; }
    /// <summary>What the new entry will say.</summary>
    public string Text { get; set; } = "";
    /// <summary>The keys of the pages it goes on, or the ids of new ones. The first will be its home.</summary>
    public List<string> On { get; set; } = [];
    public string State { get; set; } = FactState.Idea;
    public string? Kind { get; set; }
    public string? Title { get; set; }
    /// <summary>The entry it is close to, or clashes with.</summary>
    public string? Existing { get; set; }
    public string Choice { get; set; } = Clash.Both;
    /// <summary>Why Claude thinks it clashes.</summary>
    public string? Reason { get; set; }
    /// <summary>Claude put it on the list, and not the GM.</summary>
    public bool Suggested { get; set; }
    public bool Skipped { get; set; }
}

/// <summary>A page that is made once something is accepted for it.</summary>
public class NewPage
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Type { get; set; } = ThreadType.Npc;
}

/// <summary>Something in the brainstorm that the campaign already says.</summary>
public record AlreadyThere(string Text, string Entry);

public record ThingProposal(int Part, string? Words, string? Text, List<string>? On, string? Kind, string? Name, string? Clash, string? Reason);
public record PageProposal(string? Title, string? Type);
public record KnownProposal(string? Text, string? Entry);
public record OrganizeProposal(List<ThingProposal>? Things, List<PageProposal>? NewPages, List<string>? Undecided, List<KnownProposal>? Already);

/// <summary>What accepting something changed. New pages have no file yet. The rest is saved after them.</summary>
public record Placed(string? Problem = null, IReadOnlyList<CampaignThread>? New = null, IReadOnlyList<IPage>? Pages = null);

/// <summary>
/// The list of things to put in their place, for one brainstorm or journal entry. The GM fills it by selecting words, which needs no Claude, or
/// asks Claude to. It is kept on this PC, so leaving the page loses nothing.
/// </summary>
public partial class Organizing
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public List<Placing> Things { get; set; } = [];
    public List<NewPage> Pages { get; set; } = [];
    /// <summary>What Claude left alone, because the GM hasn't decided it.</summary>
    public List<string> Undecided { get; set; } = [];
    public List<AlreadyThere> Already { get; set; } = [];
    /// <summary>The keys of pages that got prep or canon, so their summary may need a look.</summary>
    public List<string> Firmer { get; set; } = [];
    public int Last { get; set; }

    [JsonIgnore] public IEnumerable<Placing> Waiting => Things.Where(t => !t.Skipped);

    private static string PathFor(Campaign c, IPage from) => Path.Combine(c.Folder, ".studio", "organize", from.Key.Replace('/', '-') + ".json");

    public static Organizing Load(Campaign c, IPage from)
    {
        var path = PathFor(c, from);
        try { return File.Exists(path) ? JsonSerializer.Deserialize<Organizing>(File.ReadAllText(path), Json) ?? new() : new(); }
        catch (JsonException) { return new(); }
    }

    public void Save(Campaign c, IPage from)
    {
        if (!Directory.Exists(c.Folder)) return;
        var path = PathFor(c, from);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        CampaignStore.Write(path, JsonSerializer.Serialize(this, Json));
    }

    /// <summary>What is being organized: a brainstorm, or one journal entry. Null for anything else.</summary>
    public static IPage? Source(Campaign c, string? key) =>
        (IPage?)c.Brainstorms.FirstOrDefault(b => b.Key == key) ?? c.Entries.FirstOrDefault(e => e.Id == key && CanOrganize(c, e));

    /// <summary>Only words can be put in place. What already has a status has one, and notes on what the table enjoys stay apart.</summary>
    public static bool CanOrganize(Campaign c, Entry e) => e.State is null && e.Kind is null && EntryPages.Home(c, e) is not (null or Unplaced or CampaignThread { Type: ThreadType.Taste });

    public static IReadOnlyList<Entry> Parts(IPage from) => from switch { Brainstorm b => b.Parts(), Entry e => [e], _ => [] };

    /// <summary>What came out of it so far.</summary>
    public static IReadOnlyList<Entry> CameOut(Campaign c, IPage from) => Parts(from).SelectMany(e => Journal.Became(c, e)).Distinct().ToList();

    /// <summary>The pages Claude is told everything live about: where it started, and those it names. The GM can take a page out of a brainstorm.</summary>
    public static IReadOnlyList<CampaignThread> PagesFor(Campaign c, IPage from, IReadOnlyList<Entry> parts, ChatPicks? picks) =>
        new[] { from switch { Brainstorm b => c.Find(b.StartedOn), Entry e => EntryPages.Home(c, e), _ => null } }.Concat(Brainstorms.NamedIn(c, parts))
            .OfType<CampaignThread>().Where(t => t.Type != ThreadType.Taste && !ChatContext.IsOut(picks, t)).Distinct().ToList();

    /// <summary>The pages something can go on.</summary>
    public static IEnumerable<CampaignThread> Choices(Campaign c) => c.Threads.Where(t => t.Type != ThreadType.Taste).OrderBy(t => t.Title);

    /// <summary>What it could take the place of: whatever isn't settled on its pages.</summary>
    public static IReadOnlyList<Entry> Replaceable(Campaign c, Placing t) =>
        c.Threads.Where(p => t.On.Contains(p.Key)).SelectMany(p => EntryPages.On(c, p)).Where(Versions.CanReplace).Distinct().ToList();

    public static Entry? ExistingFor(Campaign c, Placing t) => t.Existing is null ? null : c.Entries.FirstOrDefault(e => e.Id == t.Existing && e.State is not null and not FactState.Retired);

    /// <summary>Puts words the GM selected on the list, with the pages they name. Gives what is wrong, or null.</summary>
    public string? Add(Campaign c, Entry part, int start, int end)
    {
        var picked = Journal.Pick(part, start, end);
        if (picked.Problem is not null) return picked.Problem;
        if (Waiting.Any(t => t.Part == part.Id && Find(part, t) is { } r && picked.Start < r.End && picked.End > r.Start)) return "Some of those words are already on the list.";
        var thing = new Placing { Number = ++Last, Part = part.Id, At = picked.Start, Words = part.Text[picked.Start..picked.End], Text = picked.Words.Trim() };
        if (thing.Text.StartsWith("<div class=\"stat-block\"", StringComparison.OrdinalIgnoreCase)) (thing.Kind, thing.Title) = (EntryKind.StatBlock, Heading(thing.Text));
        // What is written on a page is about that page. Where a brainstorm started says nothing.
        if (EntryPages.Home(c, part) is CampaignThread home) thing.On.Add(home.Key);
        thing.On.AddRange(Brainstorms.NamedIn(c, [new() { Text = thing.Text }]).OfType<CampaignThread>().Where(t => t.Type != ThreadType.Taste).Select(t => t.Key).Except(thing.On));
        // A page that isn't made yet can be named too.
        thing.On.AddRange(Pages.Where(p => Regex.IsMatch(Links.Said(thing.Text), $@"(?<!\w){Regex.Escape(p.Title)}(?!\w)")).Select(p => p.Id));
        Compare(c, thing);
        Things.Add(thing);
        return null;
    }

    private static void Compare(Campaign c, Placing thing)
    {
        if (Journal.Close(c, thing.Text) is { } near) (thing.Existing, thing.Choice) = (near.Id, Clash.Same);
    }

    /// <summary>A stat block often starts with its name.</summary>
    public static string? Heading(string text) => text.Split('\n').FirstOrDefault(l => l.TrimStart().StartsWith('#')) is { } l && Links.Said(l).Trim() is { Length: > 0 } name ? name : null;

    /// <summary>Puts it on one more page.</summary>
    public static void Put(Placing t, string page) { if (page.Length > 0 && !t.On.Contains(page)) t.On.Add(page); }

    /// <summary>Puts it on a page that doesn't exist yet, or on the one that already has that name.</summary>
    public void PutNew(Campaign c, Placing t, string title, string type)
    {
        if (title.Trim().Length > 0) Put(t, PageNamed(c, title.Trim(), type));
    }

    /// <summary>The key of the page with this name, or the id of a new one.</summary>
    private string PageNamed(Campaign c, string title, string type)
    {
        if (Choices(c).FirstOrDefault(t => t.Names.Any(n => n.Equals(title, StringComparison.OrdinalIgnoreCase))) is { } there) return there.Key;
        if (Pages.FirstOrDefault(p => p.Title.Equals(title, StringComparison.OrdinalIgnoreCase)) is { } waiting) return waiting.Id;
        Pages.Add(new() { Id = $"new:{title}", Title = title, Type = type });
        return Pages[^1].Id;
    }

    /// <summary>Where the words of a thing are now. Null if they were changed or taken since. Claude may quote them without their formatting.</summary>
    public static (int Start, int End)? Find(Entry part, Placing t)
    {
        if (t.Words.Length == 0) return null;
        var taken = Links.TakenIn(part.Text);
        var found = new List<(int Start, int End)>();
        for (var at = part.Text.IndexOf(t.Words, StringComparison.Ordinal); at >= 0; at = part.Text.IndexOf(t.Words, at + 1, StringComparison.Ordinal)) found.Add((at, at + t.Words.Length));
        if (found.Count == 0 && Word().Matches(t.Words) is { Count: > 0 } words)
            found = Regex.Matches(part.Text, $@"(?<![\p{{L}}\p{{N}}]){string.Join(@"[^\p{L}\p{N}]+", words.Select(w => Regex.Escape(w.Value)))}(?![\p{{L}}\p{{N}}])[.!?]?", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
                .Select(m => (m.Index, m.Index + m.Length)).ToList();
        return found.Where(r => !taken.Any(x => r.Start < x.Start + x.Length && r.End > x.Start)).OrderBy(r => Math.Abs(r.Start - t.At)).Select(r => ((int, int)?)r).FirstOrDefault();
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")] private static partial Regex Word();

    /// <summary>The passages of a part that are on the list.</summary>
    public IReadOnlyList<Links.Mark> Marks(Entry part) => Waiting.Where(t => t.Part == part.Id).Select(t => (t.Number, At: Find(part, t))).Where(t => t.At is not null)
        .Select(t => new Links.Mark(t.At!.Value.Start, t.At.Value.End, t.Number)).ToList();

    /// <summary>
    /// Makes an entry of it, on its pages. The words are crossed out where they came from. Nothing is saved here, and the thing stays on the list
    /// until <see cref="Done"/>, so that it isn't lost if saving fails.
    /// </summary>
    public Placed Accept(Campaign c, Placing t)
    {
        if (c.Entries.FirstOrDefault(e => e.Id == t.Part && e.State != FactState.Retired) is not { } part) return new("The text it came from is gone. Skip it, or bring that text back first.");
        var existing = ExistingFor(c, t);
        var passage = Find(part, t) is { } at ? Journal.Pick(part, at.Start, at.End) : null;
        if (existing is not null && t.Choice == Clash.Same)
        {
            if (passage is { Problem: null }) Journal.Take(part, passage, existing);
            return new(Pages: Homes(c, part, existing));
        }

        if (string.IsNullOrWhiteSpace(t.Text)) return new("It needs some words.");
        if (t.Kind is not null && string.IsNullOrWhiteSpace(t.Title)) return new($"Give the {EntryKind.Label(t.Kind).ToLowerInvariant()} a name first.");
        if (Journal.Targets.All(x => x.State != t.State)) return new("Pick how settled it is.");
        var fresh = new List<CampaignThread>();
        var on = new List<CampaignThread>();
        foreach (var key in t.On)
        {
            var page = Choices(c).FirstOrDefault(p => p.Key == key);
            if (page is null && Pages.FirstOrDefault(p => p.Id == key) is { } wanted)
            {
                // It may have been made by hand in the meantime.
                page = Choices(c).FirstOrDefault(p => p.Title.Equals(wanted.Title, StringComparison.OrdinalIgnoreCase));
                if (page is null) { page = ThreadEditor.New(c, wanted.Type, wanted.Title); c.Threads.Add(page); fresh.Add(page); }
            }
            if (page is not null && !on.Contains(page)) on.Add(page);
        }
        if (on.Count == 0 && t.Kind is null) return new("Choose a page for it first.");

        var made = Entry.New(c, on.Count > 0 ? on[0] : c.Unplaced, t.Text.ReplaceLineEndings("\n"), part.Source, t.State, t.Kind is null ? null : t.Title);
        (made.On, made.Ai, made.Kind, made.Early) = ([.. on.Select(p => p.Key)], part.Ai, t.Kind, t.State == FactState.Canon);
        // If the words can't be crossed out, it still says where it came from.
        if (passage is { Problem: null }) Journal.Take(part, passage, made); else made.From = part.Id;

        var pages = Homes(c, made, part).ToList();
        if (existing is not null && t.Choice == Clash.Replace)
        {
            var change = Versions.Replace(c, existing, made);
            pages.AddRange([.. change.Threads, .. change.Sessions]);
        }
        return new(New: fresh, Pages: pages.Except(fresh).Distinct().ToList());
    }

    private static IReadOnlyList<IPage> Homes(Campaign c, params Entry[] entries) => entries.Select(e => EntryPages.Home(c, e)).OfType<IPage>().Distinct().ToList();

    /// <summary>Takes something off the list after it was saved. What else was waiting for a page it made goes on that page.</summary>
    public void Done(Campaign c, Placing t)
    {
        Things.Remove(t);
        foreach (var page in Pages.ToList())
        {
            if (Choices(c).FirstOrDefault(p => p.Title.Equals(page.Title, StringComparison.OrdinalIgnoreCase)) is { } made)
            {
                foreach (var other in Things.Append(t))
                    if (other.On.IndexOf(page.Id) is >= 0 and var at) other.On[at] = made.Key;
                Pages.Remove(page);
            }
            else if (!Things.Any(o => o.On.Contains(page.Id))) Pages.Remove(page);
        }
        if (t.State != FactState.Idea && (t.Existing is null || t.Choice != Clash.Same))
            Firmer.AddRange(t.On.Where(k => c.Threads.Any(p => p.Key == k)).Except(Firmer).ToList());
    }

    /// <summary>Puts Claude's suggestions on the list. Gives how many there were, or null if the answer couldn't be read.</summary>
    public int? Read(Campaign c, IReadOnlyList<Entry> parts, string? block)
    {
        if (Proposals.Read<OrganizeProposal>(block) is not { } answer) return null;
        var types = (answer.NewPages ?? []).Where(p => !string.IsNullOrWhiteSpace(p?.Title)).DistinctBy(p => p.Title!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(p => p.Title!.Trim(), p => p.Type is ThreadType.Story or ThreadType.Npc or ThreadType.Location or ThreadType.Loot ? p.Type : p.Type == "story" ? ThreadType.Story : ThreadType.Npc, StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var p in answer.Things ?? [])
        {
            if (p is null || p.Part < 1 || p.Part > parts.Count) continue;
            var part = parts[p.Part - 1];
            var thing = new Placing { Part = part.Id, Words = p.Words?.Trim() ?? "", Text = p.Text?.Trim() ?? "", Suggested = true, Kind = EntryKind.All.Contains(p.Kind) ? p.Kind : null, Reason = p.Reason?.Trim() is { Length: > 0 } why ? why : null };
            if (Find(part, thing) is { } at)
            {
                if (Things.Any(t => t.Part == part.Id && Find(part, t) is { } r && at.Start < r.End && at.End > r.Start && t.Text.Equals(thing.Text, StringComparison.OrdinalIgnoreCase))) continue;
                thing.At = at.Start;
                // A stat block is taken as it stands, so nothing in it changes on the way.
                if (thing.Text.Length == 0 && Journal.Pick(part, at.Start, at.End) is { Problem: null } whole) (thing.Text, thing.Words) = (whole.Words.Trim(), part.Text[whole.Start..whole.End]);
            }
            if (thing.Text.Length == 0 || Things.Any(t => t.Text.Equals(thing.Text, StringComparison.OrdinalIgnoreCase))) continue;
            if (thing.Kind is not null) thing.Title = p.Name?.Trim() is { Length: > 0 } name ? name : Heading(thing.Text);
            foreach (var on in Proposals.Lines(p.On))
            {
                if (c.Threads.FirstOrDefault(t => t.Key.Equals(on, StringComparison.OrdinalIgnoreCase)) is { } there) { if (there.Type != ThreadType.Taste) Put(thing, there.Key); }
                else if (types.TryGetValue(on, out var type)) Put(thing, PageNamed(c, on, type));
                else if (Links.Resolve(c, on) is [CampaignThread { Type: not ThreadType.Taste } named]) Put(thing, named.Key);
            }
            if (p.Clash is not null && c.Entries.FirstOrDefault(e => e.Id == p.Clash && e.State is not null and not FactState.Retired) is { } old)
                // An idea can give way to another idea. Losing prep or canon to one is for the GM to choose.
                (thing.Existing, thing.Choice) = (old.Id, old.State == FactState.Idea && Versions.CanReplace(old) ? Clash.Replace : Clash.Both);
            else { thing.Reason = null; Compare(c, thing); }
            thing.Number = ++Last;
            Things.Add(thing);
            added++;
        }
        Undecided = Proposals.Lines(answer.Undecided);
        Already = (answer.Already ?? []).Where(a => !string.IsNullOrWhiteSpace(a?.Text) && c.Entries.Any(e => e.Id == a.Entry && e.State is not null and not FactState.Retired)).Select(a => new AlreadyThere(a.Text!.Trim(), a.Entry!)).ToList();
        return added;
    }
}
