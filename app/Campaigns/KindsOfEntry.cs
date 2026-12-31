using System.Text;

namespace CampaignLoom.Campaigns;

/// <summary>
/// Makes stat block, map, handout and rules pages into entries, which they are since format 2. It works on the files, because an update runs
/// before a campaign can be read. Nothing else in the campaign is changed: the entry remembers the page it was, so links, folders and scenes still find it.
/// </summary>
public static class KindsOfEntry
{
    private sealed record Page(string Key, List<ExtraField> Fields, string Body, string Text)
    {
        public string? Value(string name) => Fields.FirstOrDefault(f => f.Name == name)?.Value?.Trim();
        public string Type => Value("type") is { Length: > 0 } t ? t : ThreadType.Story;
        public string Title => Value("title") is { Length: > 0 } t ? t : Key[(Key.IndexOf('/') + 1)..];
    }

    /// <summary>
    /// Fields that the GM made up and that the app uses now get another name, so that they aren't read as something else.
    /// </summary>
    internal static void FreeNames(string folder)
    {
        foreach (var (path, e) in Read(folder, "entries"))
        {
            if (EntryKind.All.Contains(e.Value("kind"))) continue;
            var taken = e.Fields.Where(f => f.Name is "kind" or "title" or "aliases" or "color" or "was").ToList();
            if (taken.Count == 0) continue;
            CampaignStore.Write(path, $"---\n{string.Concat(e.Fields.Select(f => taken.Contains(f) ? "my_" + f.Raw : f.Raw))}---\n{e.Body}");
        }
    }

    /// <summary>
    /// Converts every such page, or only one. A page with entries of its own stays as it is, so that no canon ends up on the wrong page. So does
    /// one that a debrief or a plan still has something for. It is safe to run again after it was cut off.
    /// </summary>
    public static int Convert(string folder, string? only = null)
    {
        var threads = Read(folder, "threads");
        var entries = Read(folder, "entries");
        var needed = entries.Select(e => First(e.Page, "on")).Concat(Read(folder, "sessions").SelectMany(s => Expects(s.Page))).ToHashSet();
        var done = 0;
        foreach (var (path, page) in threads.Where(t => ThreadType.Former.Contains(t.Page.Type) && !needed.Contains(t.Page.Key) && (only is null || t.Page.Key == only)))
        {
            var (head, text) = Entry(page, On(page, threads.Select(t => t.Page).ToList(), entries.Select(e => e.Page).ToList()));
            var name = page.Key[(page.Key.IndexOf('/') + 1)..];
            // The same page, from an update that was cut off after writing the entry.
            var same = entries.Any(e => e.Page.Value("was") == page.Key && e.Page.Value("kind") == page.Type && e.Page.Body.Trim() == text);
            if (!same)
            {
                var target = PathOf(name);
                for (var n = 2; File.Exists(target); n++) target = PathOf($"{name}-{n}");
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                CampaignStore.Write(target, $"---\n{head}---\n{text}\n");
            }
            CampaignStore.Delete(path);
            done++;
        }
        return done;

        string PathOf(string name) => Path.Combine(folder, "entries", name + ".md");
    }

    /// <summary>The pages it was linked with: the ones either file lists or, if there are none, the ones whose text links to it or that it links to.</summary>
    private static List<string> On(Page page, List<Page> threads, List<Page> entries)
    {
        // What is becoming an entry itself can't hold one.
        var hosts = threads.Where(t => t != page && !ThreadType.Former.Contains(t.Type) && t.Type != ThreadType.Taste).ToList();
        var mine = List(page, "links");
        var linked = mine.Concat(hosts.Where(t => List(t, "links").Contains(page.Key)).Select(t => t.Key)).Where(k => hosts.Any(t => t.Key == k)).Distinct().ToList();
        if (linked.Count > 0) return linked;

        var said = entries.Where(e => e.Value("state") != FactState.Retired).ToList();
        return hosts.Where(t => Leads(page.Text, t) || Leads(t.Text, page) || said.Any(e => First(e, "on") == t.Key && Leads(e.Text, page))).Select(t => t.Key).ToList();

        // Only if the name leads to one page, because the app never guesses which one is meant.
        bool Leads(string text, Page to) => Links.Targets(text).Any(target => Meant(target) == to);
        Page? Meant(string target)
        {
            bool Same(string? name) => target.Equals(name?.Trim(), StringComparison.OrdinalIgnoreCase);
            var found = threads.Where(t => Same(t.Key)).ToList();
            if (found.Count == 0) found = threads.Where(t => Same(t.Title) || List(t, "aliases").Any(Same)).ToList();
            if (found.Count == 0) found = threads.Where(t => Same(t.Key[(t.Key.IndexOf('/') + 1)..])).ToList();
            return found.Count == 1 ? found[0] : null;
        }
    }

    /// <summary>The front matter and the words of the entry a page becomes.</summary>
    private static (string Head, string Text) Entry(Page page, List<string> on)
    {
        var head = new StringBuilder("type: entry\n");
        if (on.Count > 0) head.Append("on:\n").AppendJoin("", on.Select(k => $"- {k}\n"));
        head.Append($"kind: {page.Type}\n").Append(CampaignStore.Field("title", page.Title).Raw);
        foreach (var f in page.Fields.Where(f => f.Name is "aliases" or "color")) head.Append(f.Raw);
        head.Append($"was: {page.Key}\n");

        var known = CampaignStore.Known(typeof(Entry));
        var others = page.Fields.Where(f => f.Name is not ("type" or "title" or "aliases" or "color" or "links" or "summary") && !(f.Name == "status" && f.Value == "open")).ToList();
        foreach (var f in others.Where(f => !known.Contains(f.Name))) head.Append(f.Raw);
        // An entry has fields with these names that mean something else, so the GM's own are kept as words.
        var words = others.Where(f => known.Contains(f.Name)).Select(f => f.Raw.Trim());
        return (head.ToString(), string.Join("\n\n", words.Prepend(page.Body.Trim()).Prepend(page.Value("summary") ?? "").Where(x => x.Length > 0)));
    }

    /// <summary>The threads that a session still has something for.</summary>
    private static IEnumerable<string?> Expects(Page session) =>
        CampaignStore.Threads(string.Concat(session.Fields.Where(f => f.Name is "items" or "concept" or "log" or "recaps").Select(f => f.Raw)));

    private static string? First(Page p, string field) => List(p, field).FirstOrDefault();

    private static List<string> List(Page p, string field) => p.Fields.FirstOrDefault(f => f.Name == field) is { } f ? CampaignStore.Values(f) : [];

    /// <summary>The files that can be read. The app reports the others and leaves them alone, and so does this.</summary>
    private static List<(string Path, Page Page)> Read(string folder, string kind)
    {
        var found = new List<(string, Page)>();
        if (!Directory.Exists(Path.Combine(folder, kind))) return found;
        foreach (var file in Directory.GetFiles(Path.Combine(folder, kind), "*.md").Order(StringComparer.Ordinal))
            try
            {
                var text = File.ReadAllText(file);
                var (yaml, body) = CampaignStore.Split(text);
                found.Add((file, new($"{kind}/{Path.GetFileNameWithoutExtension(file)}", CampaignStore.Fields(yaml), body, text)));
            }
            catch (Exception e) when (e is InvalidDataException or YamlDotNet.Core.YamlException) { }
        return found;
    }
}
