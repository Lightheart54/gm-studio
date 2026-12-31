using System.IO.Compression;
using System.Text;
using static CampaignLoom.Campaigns.MakingCampaigns;

namespace CampaignLoom.Campaigns;

/// <summary>What came of deleting a campaign from this PC. Left is a folder that is out of the library, but couldn't be deleted.</summary>
public sealed record Deleted(string? Problem, string? Left = null);

/// <summary>
/// Makes campaigns in the library: empty, as the GM's own copy of the example, or with what a module puts in them. Also deletes them from this PC. It never writes into a folder that is
/// already there. A campaign is put together out of sight, so one that fails halfway is never seen.
/// </summary>
public sealed class NewCampaigns(CampaignStore store, Saves saves, string library, string example, bool available = true, Version? app = null) : IMakesCampaigns
{
    private const string Unfinished = ".new-", Unwanted = ".deleted-";
    private const string Closed = "Campaign Loom is about to start over. Try again in a moment.";
    private readonly object gate = new();
    private readonly Version app = app ?? typeof(NewCampaigns).Assembly.GetName().Version!;

    /// <summary>False when the app runs on a throwaway copy, where a new campaign would be deleted with it.</summary>
    public bool Available => available;

    /// <summary>Waits for a campaign that is being made, imported or deleted, and lets no other begin.</summary>
    public void Close() { lock (gate) available = false; }

    /// <summary>Why a campaign can't have this name, or null if it can.</summary>
    public string? Refuse(string name) =>
        Clean(name).Length == 0 ? "Give the campaign a name."
        : Path.Exists(Path.Combine(library, FolderFor(name))) ? $"There is already a folder named {FolderFor(name)} in your library. Choose another name."
        : null;

    public Task<NewCampaign> Make(string name, bool fromExample) => Task.Run(() => Create(name, fromExample));

    public NewCampaign Create(string name, bool fromExample)
    {
        if (!available) return new(null, "This is a throwaway copy, so a new campaign here would be lost.");
        name = Clean(name);
        lock (gate)
        {
            if (!available) return new(null, Closed);
            if (Refuse(name) is { } refused) return new(null, refused);
            var slug = FolderFor(name);
            var stopped = Build(slug, c =>
            {
                if (fromExample)
                {
                    var tags = Saves.Git(c, "ls-remote", "--quiet", "--tags", "--refs", example);
                    var got = tags.Code != 0 ? tags : Saves.Git(c, ["clone", "--quiet", "--depth", "1", .. For(app, tags.Text) is { } tag ? new[] { "--branch", tag } : [], example, "."]);
                    if (got.Code != 0) return $"The example couldn't be downloaded. {Saves.Reason(got)}";
                    // The copy is the GM's own, so it starts with a history of its own.
                    Remove(Path.Combine(c.Folder, ".git"));
                    if (IsNewer(c)) return "The example is made for a newer version of Campaign Loom. Update Campaign Loom on this PC to use it.";
                }
                else
                {
                    foreach (var (file, text) in Empty) Write(c.Folder, file, text);
                }
                Rename(c.Folder, name);
                var made = Saves.Git(c, "init", "--quiet", "-b", "main");
                return made.Code == 0 ? null : Saves.Reason(made);
            });
            if (stopped is not null) return new(null, stopped);

            var problem = saves.Snapshot(store.Load(slug)!, fromExample ? $"Start from {ExampleName}" : "Start the campaign");
            return new(slug, null, problem is null ? null : $"The campaign is ready, but its first snapshot wasn't saved. {problem}");
        }
    }

    /// <summary>
    /// Makes a campaign out of what is put in its folder, such as one from somewhere else. "fill" returns a problem if there is one, and
    /// then there is no campaign.
    /// </summary>
    public NewCampaign Add(string folder, Func<Campaign, string?> fill)
    {
        if (!available) return new(null, "This is a throwaway copy, so an imported campaign would be lost.");
        lock (gate)
        {
            if (!available) return new(null, Closed);
            var slug = Free(folder);
            return Build(slug, fill) is { } problem ? new(null, problem) : new(slug, null);
        }
    }

    /// <summary>
    /// Puts a copy that the GM saved back in the library, as a campaign of its own. It never replaces the one it was made from, and isn't
    /// tied to its repository on GitHub. Two with the same name would be hard to tell apart, so the copy gets another.
    /// </summary>
    public NewCampaign Open(string file, string fileName)
    {
        if (!available) return new(null, "This is a throwaway copy, so a campaign opened here would be lost.");
        lock (gate)
        {
            if (!available) return new(null, Closed);
            try
            {
                using var zip = ZipFile.OpenRead(file);
                var about = Copies.About(zip);
                if (about is not null && CampaignStore.Head(about).Format > CampaignStore.Format) return new(null, $"The copy wasn't opened. {CampaignStore.Newer}");
                var own = about is null ? null : CampaignStore.Head(about).Name;
                var first = Clean(own ?? Path.GetFileNameWithoutExtension(fileName));
                var taken = store.List().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var name = first;
                for (var n = 1; taken.Contains(name); n++) name = n == 1 ? $"{first} (copy)" : $"{first} (copy {n})";
                var (slug, whole) = (Free(FolderFor(name)), false);
                var stopped = Build(slug, c =>
                {
                    whole = Copies.Unpack(zip, c);
                    if (name != own) Rename(c.Folder, name);
                    return null;
                });
                if (stopped is not null) return new(null, stopped);
                var problem = whole ? null : saves.Snapshot(store.Load(slug)!, "Open a copy");
                return new(slug, null, problem is null ? null : $"The campaign is ready, but its first snapshot wasn't saved. {problem}");
            }
            catch (Saves.GitException e) { return new(null, e.Message); }
            catch (InvalidDataException) { return new(null, "This file can't be read. It may be damaged, or not a copy of a campaign."); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(null, $"The file couldn't be opened. {e.Message}"); }
        }
    }

    /// <summary>
    /// Deletes a campaign's folder from this PC, with its chats and backups. Nothing on GitHub is touched. It only counts for what
    /// the GM was shown. The folder leaves the library in one step, so a campaign is never left with half its files.
    /// </summary>
    public Deleted Delete(Campaign c, LocalCopy shown)
    {
        if (!available) return new("This is a throwaway copy. It is deleted when you stop the app.");
        lock (gate)
        {
            if (!available) return new(Closed);
            var gone = Path.Combine(library, Unwanted + Guid.NewGuid().ToString("N"));
            try
            {
                if (new DirectoryInfo(c.Folder).LinkTarget is not null) return new("This campaign's folder is a link to another place, so the app doesn't delete it.");
                if (saves.Release(c, shown, () => Move(c.Folder, gone)) is { } problem) return new(problem);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return new($"Nothing was deleted, because something is still using the campaign's folder. Close any program that has it open, and wait if an answer is being written in a chat. {e.Message}");
            }
            store.Announce();
            try { Remove(gone); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(null, gone); }
            return new(null);
        }
    }

    /// <summary>The folder's name, with a number if there is one already.</summary>
    private string Free(string folder)
    {
        var slug = folder;
        for (var n = 2; Path.Exists(Path.Combine(library, slug)); n++) slug = $"{folder}-{n}";
        return slug;
    }

    /// <summary>Puts a campaign together out of sight, and moves it into place once it is complete. Returns a problem, if there was one.</summary>
    private string? Build(string slug, Func<Campaign, string?> fill)
    {
        var draft = Path.Combine(library, Unfinished + Guid.NewGuid().ToString("N"));
        try
        {
            // Left behind if the app was closed at the wrong moment, or if a file was in use.
            foreach (var old in new[] { Unfinished, Unwanted }.SelectMany(p => Directory.GetDirectories(library, p + "*"))) Remove(old);
            Directory.CreateDirectory(draft);
            if (fill(new Campaign { Folder = draft }) is { } problem) return problem;
            Move(draft, Path.Combine(library, slug));
        }
        catch (Saves.GitException e) { return e.Message; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return $"The campaign's files couldn't be written. {e.Message}"; }
        finally
        {
            try { Remove(draft); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* The next new campaign tries again. */ }
        }
        store.Announce();
        return null;
    }

    /// <summary>The same for what Git says about the tags.</summary>
    internal static string? For(Version app, string tags) => MakingCampaigns.For(app, tags.Split('\n').Select(l => l.Split("\trefs/tags/")).Where(l => l.Length == 2).Select(l => l[1].Trim()));

    internal static bool IsNewer(Campaign c) =>
        Path.Combine(c.Folder, "campaign.md") is var file && File.Exists(file) && CampaignStore.Head(File.ReadAllText(file)).Format > CampaignStore.Format;

    /// <summary>Windows refuses to move a folder while something, such as a virus scanner, is still reading in it.</summary>
    private static void Move(string from, string to)
    {
        for (var attempt = 1; ; attempt++)
            try { Directory.Move(from, to); return; }
            catch (Exception e) when (attempt < 10 && !Path.Exists(to) && e is IOException or UnauthorizedAccessException) { Thread.Sleep(100 * attempt); }
    }

    private static void Remove(string folder)
    {
        if (!Directory.Exists(folder)) return;
        // Git marks its files as read-only, and Windows won't delete those.
        // What a link leads to isn't part of the campaign.
        var all = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var file in Directory.EnumerateFiles(folder, "*", all)) File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(folder, true);
    }
}
