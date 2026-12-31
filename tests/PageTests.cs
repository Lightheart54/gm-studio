using CampaignLoom.Campaigns;
using CampaignLoom.Modules;
using CampaignLoom.Modules.Brainstorming;
using CampaignLoom.Chat;
using CampaignLoom.Modules.Claude;
using CampaignLoom.Components;
using CampaignLoom.Components.Pages;
using CampaignLoom.Modules.GitHub;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.JSInterop;
using MudBlazor.Services;
using CampaignLoom.Modules.Sessions.AtTheTable;
using CampaignLoom.Modules.Sessions.Debriefing;
using CampaignLoom.Modules.Sessions.Planning;
using CampaignLoom.Modules.Sessions;
using Xunit;

namespace CampaignLoom.Tests;

/// <summary>
/// Renders each page of a session in every planning state. A page that fails to render takes the
/// connection down with it, which leaves every link on the screen dead.
/// </summary>
public sealed class PageTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("campaign-loom").FullName;
    private readonly CampaignStore store;

    public PageTests()
    {
        Directory.CreateDirectory(Path.Combine(root, "my game", "threads"));
        File.WriteAllText(Path.Combine(root, "my game", "threads", "a.md"), "---\ntitle: A\n---\n");
        store = new CampaignStore(root);
    }

    public void Dispose()
    {
        store.Dispose();
        // Git marks its files as read-only, and Windows won't delete those.
        foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(root, true);
    }

    public static TheoryData<Type, string> Pages()
    {
        var data = new TheoryData<Type, string>();
        foreach (var page in new[] { typeof(InterviewStep), typeof(ThreadsStep), typeof(ConceptStep), typeof(PrepStep), typeof(Debrief), typeof(TablePage) })
        foreach (var state in new[] { "new", "unconfirmed", "confirmed", "picked", "approved" })
            data.Add(page, state);
        return data;
    }

    [Theory, MemberData(nameof(Pages))]
    public async Task Every_page_renders_with_a_way_back_in_every_planning_state(Type page, string state)
    {
        var c = store.Load("my game")!;
        var s = Planner.Next(c)!;
        if (state != "new") s.Direction!.Tone = "Tense";
        if (state is "confirmed" or "picked" or "approved") s.Direction!.Confirmed = true;
        if (state is "picked" or "approved") Planner.Choose(s, "threads/a", PickState.Picked);
        if (state == "approved")
        {
            Planner.AddPiece(c, s, "Piece", "threads/a", "gm");
            s.Concept!.Pieces[0].Decision = Decision.Accepted;
            s.Concept.Summary = "Summary";
            Planner.Approve(c, s);
        }
        Assert.True(store.Create(c, s));

        var html = await Render(page, new() { ["Slug"] = "my game", ["SessionId"] = "s1" });
        Assert.Contains("href=\"/\"", html);
        Assert.Contains("class=\"home-icon\"", html);
        Assert.Contains("At the table", html);
        Assert.DoesNotContain("wasn't found", html);
    }

    [Fact]
    public void Every_script_and_style_has_another_address_in_each_version()
    {
        var app = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(app.FullName, "app", "CampaignLoom.csproj"))) app = app.Parent!;
        var pages = Directory.EnumerateFiles(Path.Combine(app.FullName, "app"), "*.razor", SearchOption.AllDirectories).ToList();
        Assert.NotEmpty(pages);
        // A browser that kept the file of an older version would go on using it.
        Assert.All(pages, p => Assert.DoesNotMatch("""(src|href)="[^"@]*\.(js|css)"|"import",\s*"/?[a-z]""", File.ReadAllText(p)));
        Assert.Matches(@"^app\.css\?v=[0-9a-f]{12}$", Urls.Asset("app.css"));
    }

    [Fact]
    public async Task Organize_shows_the_list_beside_what_was_said()
    {
        var c = store.Load("my game")!;
        var b = Brainstorms.New(c, null);
        c.Brainstorms.Add(b);
        var part = Brainstorms.Say(c, b, "The bell rings twice. Nobody hears it.", "gm")!;
        store.Save(c, b);
        var plan = new Organizing();
        Assert.Null(plan.Add(c, part, 0, 21));
        plan.PutNew(c, plan.Things[0], "Wren", "npc");
        plan.Save(c, b);
        Dictionary<string, object?> at = new() { ["Slug"] = "my game" };
        var html = await Render(typeof(OrganizePage), at, $"organize/my%20game?from={Uri.EscapeDataString(b.Key)}");
        Assert.Contains("1 thing to place", html);
        Assert.Contains("New page and idea", html);
        Assert.Contains("data-n=\"1\"", html);
        Assert.Contains("Accept", html);
        Assert.Contains("There is nothing to organize here", await Render(typeof(OrganizePage), at, "organize/my%20game?from=threads/a"));
    }

    [Fact]
    public async Task A_module_that_is_off_adds_nothing_to_the_screens()
    {
        var c = store.Load("my game")!;
        var b = Brainstorms.New(c, "threads/a", "The rope");
        c.Brainstorms.Add(b);
        Brainstorms.Say(c, b, "First thing.", "gm");
        Journal.Write(c, c.Threads[0], "The bell rings.");
        store.Save(c, b, c.Threads[0]);
        Dictionary<string, object?> at = new() { ["Slug"] = "my game", ["Name"] = "a" };
        var on = await Render(typeof(ThreadPage), at);
        foreach (var part in new[] { "New Brainstorm", "Brainstorm from here", ">Brainstorms<", $"/{b.Name}\"" }) Assert.Contains(part, on);

        features = new(root, new ConfigurationBuilder().Build());
        features.Use(features.Modules.Single(m => m is BrainstormingModule), false);
        var off = await Render(typeof(ThreadPage), at);
        Assert.Contains("The bell rings.", off);
        foreach (var part in new[] { "New Brainstorm", "Brainstorm from here", ">Brainstorms<", "Organize this" }) Assert.DoesNotContain(part, off);
        Assert.Contains("Brainstorming", await Render(typeof(FeaturesPage), []));
        // It is only hidden.
        Assert.Single(store.Load("my game")!.Brainstorms);
    }

    [Fact]
    public async Task Without_github_everything_can_still_be_saved_on_this_pc()
    {
        account = Account("public-id");
        var c = store.Load(new NewCampaigns(store, new Saves(store), root, "nowhere").Create("Next", false).Slug!)!;
        File.WriteAllText(Path.Combine(c.Folder, "campaign.md"), "# Next\n\nMore.\n");
        Dictionary<string, object?> at = new() { ["Slug"] = c.Slug };
        Assert.Contains("Not saved yet", await Render(typeof(SyncPage), at, look: c));

        features = new(root, new ConfigurationBuilder().Build());
        features.Use(features.Modules.Single(m => m is GitHubModule), false);
        foreach (var page in new[] { typeof(Home), typeof(NewCampaignPage) })
        {
            var html = await Render(page, []);
            foreach (var part in new[] { "Connect GitHub", "Import from GitHub", "on GitHub" }) Assert.DoesNotContain(part, html);
        }
        var history = await Render(typeof(HistoryPage), at, look: c);
        foreach (var part in new[] { "1 to save", "Save snapshot", "Not saved yet", "Save a copy" }) Assert.Contains(part, history);
        Assert.DoesNotContain("/sync\"", history);
    }

    [Fact]
    public async Task A_brainstorm_shows_who_said_what_and_has_no_file_until_something_is_written()
    {
        var html = await Render(typeof(BrainstormPage), new() { ["Slug"] = "my game", ["Name"] = "new" }, "b/my%20game/new?from=threads%2Fa");
        Assert.Contains("Started on A", html);
        Assert.False(Directory.Exists(Path.Combine(root, "my game", "brainstorms")));

        var c = store.Load("my game")!;
        var b = Brainstorms.New(c, "threads/a", "The rope");
        c.Brainstorms.Add(b);
        Brainstorms.Say(c, b, "First thing.", "gm");
        Brainstorms.Say(c, b, "Second thing.", "claude");
        store.Save(c, b);
        html = await Render(typeof(BrainstormPage), new() { ["Slug"] = "my game", ["Name"] = b.Name }, $"b/my%20game/{b.Name}");
        Assert.True(html.IndexOf("First thing.") is > 0 and var first && html.IndexOf("Second thing.") > first);
        Assert.Contains("claudes", html);
        Assert.Contains("Ask Claude", html);
        // Sessions are always above brainstorms in the left column.
        Assert.True(html.IndexOf("Plan Session 1") is > 0 and var plan && html.IndexOf(">Brainstorms<") > plan);
        // The page it started on leads to it, until it is archived.
        Assert.Contains($"/{b.Name}\"", await Render(typeof(ThreadPage), new() { ["Slug"] = "my game", ["Name"] = "a" }));
        b.Archived = true;
        store.Save(c, b);
        html = await Render(typeof(ThreadPage), new() { ["Slug"] = "my game", ["Name"] = "a" });
        Assert.DoesNotContain($"/{b.Name}\"", html);
        Assert.Contains("Show 1 archived", html);
        Assert.Contains("That brainstorm was", await Render(typeof(BrainstormPage), new() { ["Slug"] = "my game", ["Name"] = "gone" }));
    }

    [Fact]
    public async Task An_entry_from_another_page_can_be_opened_changed_and_taken_off()
    {
        var c = store.Load("my game")!;
        var (a, b) = (c.Threads[0], ThreadEditor.New(c, ThreadType.Npc, "Brannoc"));
        Assert.True(store.Create(c, b));
        ThreadEditor.AddIdea(c, a, "They share a debt.", "gm");
        var e = a.Entries[0];
        c.Threads.Add(b);
        store.Save(c, EntryPages.Put(c, e, b)!);

        var closed = await Render(typeof(ThreadPage), new() { ["Slug"] = "my game", ["Name"] = b.Name });
        Assert.Contains("They share a debt.", closed);
        Assert.Contains("Also on", closed);
        Assert.Contains("On both pages", closed);
        Assert.Contains($"/t/my%20game/{b.Name}?entry={e.Name}", closed);
        var open = await Render(typeof(ThreadPage), new() { ["Slug"] = "my game", ["Name"] = b.Name }, $"t/my%20game/{b.Name}?entry={e.Name}");
        Assert.Contains("Take it off A", open);
        Assert.Contains("Take it off Brannoc", open);
        Assert.Contains("Edit text", open);
    }

    [Fact]
    public async Task The_list_of_a_kind_shows_what_is_on_pages_and_opens_what_isnt()
    {
        var c = store.Load("my game")!;
        foreach (var (title, home) in new (string, IPage)[] { ("Marsh Hound", c.Threads[0]), ("Harbor watch", c.Unplaced) })
            Entry.New(c, home, "**AC** 13", "gm", null, title).Kind = EntryKind.StatBlock;
        store.Save(c, c.Threads[0]);
        store.Save(c, c.Unplaced);
        var (hound, watch) = (c.Threads[0].Entries[0], c.Unplaced.Entries[0]);

        var list = await Render(typeof(KindPage), new() { ["Slug"] = "my game", ["Kind"] = "stat-block" });
        Assert.Contains($"/t/my%20game/a?entry={hound.Name}", list);
        Assert.Contains($"/r/my%20game/stat-block?entry={watch.Name}", list);
        Assert.Contains("Not on a page yet · 1", System.Net.WebUtility.HtmlDecode(list));
        Assert.Contains("Edit text", await Render(typeof(KindPage), new() { ["Slug"] = "my game", ["Kind"] = "stat-block" }, $"r/my%20game/stat-block?entry={watch.Name}"));
        var page = await Render(typeof(ThreadPage), new() { ["Slug"] = "my game", ["Name"] = "a" }, $"t/my%20game/a?entry={hound.Name}");
        Assert.Contains("No status", page);
        Assert.Contains("At hand", page);
        Assert.Contains("Edit text", page);
    }

    [Theory, InlineData(ThreadType.Story), InlineData(ThreadType.Pc), InlineData(ThreadType.Npc)]
    public async Task A_thread_page_opens_with_no_session_and_shows_every_entry_but_the_dropped_ones(string type)
    {
        var c = store.Load("my game")!;
        var t = ThreadEditor.New(c, type, "Someone");
        if (type == ThreadType.Pc) t.Player = "Sam";
        t.Links = ["threads/a"];
        foreach (var state in FactState.All) t.Entries.Add(new() { Id = $"entries/{state}", Text = $"A {state} fact", State = state });
        // As if a debrief had made it canon.
        t.Entries.Single(e => e.Settled).Debriefed = true;
        Assert.True(store.Create(c, t));

        var html = await Render(typeof(ThreadPage), new() { ["Slug"] = "my game", ["Name"] = "someone" });
        foreach (var state in FactState.All) Assert.Equal(state != FactState.Retired, html.Contains($"A {state} fact"));
        Assert.Contains("Show 1 dropped", html);
        Assert.Contains("href=\"/\"", html);
        Assert.Contains("class=\"home-icon\"", html);
        Assert.Contains("href=\"/t/my%20game/a\"", html);
        Assert.Equal(type == ThreadType.Pc, html.Contains("<dt>Player<"));
        Assert.Contains("wasn&#x27;t found", (await Render(typeof(ThreadPage), new() { ["Slug"] = "my game", ["Name"] = "nobody" })).Replace("wasn't", "wasn&#x27;t"));
    }

    [Theory]
    [InlineData("Nobody", null, "What should it be?"), InlineData("Twin", "threads/a", "Always use this one"), InlineData("", null, "no name")]
    [InlineData("A", "threads/gone", "This page has that name")]
    public async Task A_link_that_leads_nowhere_or_to_several_pages_asks(string name, string? from, string expected)
    {
        foreach (var file in new[] { "x", "y" }) File.WriteAllText(Path.Combine(root, "my game", "threads", file + ".md"), "---\ntitle: Twin\n---\n");
        var html = await Render(typeof(LinkPage), new() { ["Slug"] = "my game" },
            $"link/my%20game?name={Uri.EscapeDataString(name)}{(from is null ? "" : $"&from={Uri.EscapeDataString(from)}")}");
        Assert.Contains(expected, html);
        Assert.Contains("href=\"/", html);
    }

    [Fact]
    public async Task A_characters_color_is_used_wherever_it_is_named()
    {
        File.WriteAllText(Path.Combine(root, "my game", "threads", "cass.md"), "---\ntype: npc\ntitle: Cass\ncolor: '#ff7fae'\n---\n");
        File.WriteAllText(Path.Combine(root, "my game", "threads", "b.md"), "---\ntitle: B\nsummary: About [[Cass]].\n---\n[[Cass]] again.\n");
        var c = store.Load("my game")!;
        var s = Planner.Next(c)!;
        s.Direction!.Confirmed = true;
        s.Scenes.Add(new() { Title = "One", Cast = [new() { Thread = "threads/cass" }] });
        store.Create(c, s);

        const string color = "--who:#ff7fae";
        var thread = await Render(typeof(ThreadPage), new() { ["Slug"] = "my game", ["Name"] = "b" });
        // The summary, the notes, the connected card, the name on it and what Claude can see. The usual page has no color of its own.
        Assert.Equal(5, thread.Split(color).Length - 1);
        Assert.Contains("wiki tinted", thread);
        Assert.Contains("conn tinted-card", thread);
        Assert.Contains("<h1><span>B</span></h1>", thread);
        foreach (var (page, args) in new (Type, Dictionary<string, object?>)[]
        {
            (typeof(ThreadPage), new() { ["Name"] = "cass" }), (typeof(KindPage), new() { ["Kind"] = "npc" }),
            (typeof(ThreadsStep), new() { ["SessionId"] = "s1" }), (typeof(PrepStep), new() { ["SessionId"] = "s1" }), (typeof(TablePage), new() { ["SessionId"] = "s1" }),
        })
        {
            args["Slug"] = "my game";
            Assert.Contains(color, await Render(page, args));
        }
    }

    [Fact]
    public async Task Names_in_plain_text_are_pointed_out_without_changing_it()
    {
        File.WriteAllText(Path.Combine(root, "my game", "threads", "cass.md"), "---\ntype: npc\ntitle: Cass Reed\ncolor: '#ff7fae'\n---\n");
        var c = store.Load("my game")!;
        string Shown(string html) => System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", "");

        var html = await Render(typeof(Mentioned), new() { ["Campaign"] = c, ["Text"] = "Ask Cass's brother,\n(Cass Reed) left." });
        Assert.Equal("Ask Cass's brother,\n(Cass Reed) left.", System.Net.WebUtility.HtmlDecode(Shown(html)));
        Assert.Equal(2, html.Split("class=\"mention tinted\"").Length - 1);
        Assert.Contains("href=\"/t/my%20game/cass\"", html);
        Assert.DoesNotContain("<a", await Render(typeof(Mentioned), new() { ["Campaign"] = c, ["Text"] = "Cass left.", ["Link"] = false }));
        Assert.DoesNotContain("mention", await Render(typeof(Mentioned), new() { ["Campaign"] = c, ["Text"] = "Cass left.", ["From"] = c.Threads.Single(t => t.Name == "cass") }));
    }

    [Theory, InlineData("/t/x/y", "/t/x/y"), InlineData("//evil.example", "/"), InlineData("https://evil.example", "/"), InlineData(null, "/")]
    public async Task The_colors_page_leads_back_only_into_the_app(string? back, string expected)
    {
        var html = await Render(typeof(ColorsPage), [], back is null ? "colors" : $"colors?back={Uri.EscapeDataString(back)}");
        Assert.Contains($"<a href=\"{expected}\">← Back", html.Replace("&#x2190;", "←"));
        Assert.Contains("color-prepped", html);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task A_campaign_only_on_this_pc_can_be_put_on_github_and_nothing_offers_that_without_a_github_app(bool available)
    {
        if (available) account = Account("public-id");
        var made = new NewCampaigns(store, new Saves(store), root, "nowhere").Create("Next", false);
        var saves = new Saves(store);
        saves.Look(store.Load(made.Slug!)!, false);
        Assert.True(saves.Last(store.Load(made.Slug!)!)!.OnlyHere);
        Assert.Equal(available, (await Render(typeof(Home), [])).Contains("Import from GitHub"));
        Assert.Contains("Delete my game from this PC?", await Render(typeof(DeletePage), new() { ["Slug"] = "my game" }));
        foreach (var page in new[] { typeof(Home), typeof(NewCampaignPage), typeof(ImportPage) })
            Assert.Equal(available, (await Render(page, [])).Contains("Connect GitHub"));
        var html = await Render(typeof(PutOnGitHub), new() { ["Campaign"] = store.Load(made.Slug!)! });
        Assert.Contains("only on this PC", html);
        Assert.Equal(available, html.Contains("Connect GitHub"));
    }

    [Fact]
    public async Task Saves_and_copies_can_be_reached_from_the_pages_that_need_them()
    {
        var c = store.Load(new NewCampaigns(store, new Saves(store), root, "nowhere").Create("Next", false).Slug!)!;
        Assert.Contains("href=\"/open\"", await Render(typeof(Home), []));
        Assert.Contains("type=\"file\"", await Render(typeof(OpenPage), []));
        Assert.Contains($"href=\"{Urls.HistoryUrl(c)}\"", await Render(typeof(SyncPage), new() { ["Slug"] = c.Slug }));
        Assert.Contains("Save history", await Render(typeof(HistoryPage), new() { ["Slug"] = c.Slug }));
        Assert.Contains("Save a copy", await Render(typeof(SaveCopy), new() { ["Campaign"] = c }));
    }

    [Fact]
    public async Task A_campaign_from_a_newer_app_is_listed_but_cant_be_opened()
    {
        File.WriteAllText(Path.Combine(root, "my game", "campaign.md"), $"---\nformat: {CampaignStore.Format + 1}\n---\n# My game\n");
        var html = await Render(typeof(Home), []);
        Assert.Contains("My game", html);
        Assert.Contains("Update Campaign Loom on this PC", html);
        Assert.DoesNotContain("/c/my%20game\"", html);
        // The browser is sent to the first page. The page itself is never drawn.
        await Assert.ThrowsAnyAsync<Exception>(() => Render(typeof(SyncPage), new() { ["Slug"] = "my game" }));
        Assert.Contains("Delete My game from this PC?", await Render(typeof(DeletePage), new() { ["Slug"] = "my game" }));
    }

    [Fact]
    public async Task The_first_page_says_where_campaigns_are_and_never_looks_empty_when_the_folder_is_gone()
    {
        var (app, settings, usual) = (Path.Combine(root, ".app"), Path.Combine(root, ".settings"), Path.Combine(root, ".usual"));
        File.WriteAllText(Path.Combine(root, "my game", "campaign.md"), "# My game\n");
        places = Places.Find(settings, usual, app, root);
        var html = await Render(typeof(Home), []);
        Assert.Contains("Move them", html);
        Assert.Contains(usual, await Render(typeof(FolderPage), []));

        places = Places.Find(settings, usual, app, Path.Combine(root, ".none"));
        html = await Render(typeof(Home), []);
        Assert.Contains("Campaigns folder", html);
        Assert.DoesNotContain("Move them", html);

        Directory.Delete(usual);
        places = Places.Find(settings, usual, app, Path.Combine(root, ".none"));
        html = await Render(typeof(Home), []);
        Assert.Contains("Try again", html);
        Assert.DoesNotContain("There are no campaigns", html);
        Assert.Contains("Use this folder", await Render(typeof(FolderPage), []));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_first_page_can_quit_the_app_only_when_no_terminal_can(bool desktop)
    {
        launch = new(desktop);
        Assert.Equal(desktop, (await Render(typeof(Home), [])).Contains("Quit Campaign Loom"));
    }

    [Fact]
    public async Task Turned_off_nothing_on_the_pages_mentions_claude()
    {
        var c = store.Load("my game")!;
        var (slug, thread) = (c.Slug, new CampaignThread { Key = "threads/plain", Title = "Plain" });
        var session = new Session { Key = "sessions/s90", Id = "s90", Title = "Session 90", Direction = new() { Tone = "Slow", Confirmed = true }, Step = "table" };
        session.Picks.Add(new() { Thread = thread.Key, State = PickState.Picked });
        session.Scenes.Add(new() { Title = "The dock" });
        Directory.CreateDirectory(Path.Combine(c.Folder, "sessions"));
        store.Save(c, thread);
        store.Save(c, session);
        (Type Page, Dictionary<string, object?> With)[] pages = [(typeof(BrainstormPage), new() { ["Slug"] = slug, ["Name"] = "new" }), (typeof(ThreadPage), new() { ["Slug"] = slug, ["Name"] = "plain" }),
            .. new[] { typeof(InterviewStep), typeof(ThreadsStep), typeof(ConceptStep), typeof(PrepStep), typeof(Debrief), typeof(TablePage) }
                .Select(p => (p, new Dictionary<string, object?> { ["Slug"] = slug, ["SessionId"] = "s90" }))];
        foreach (var (page, with) in pages)
        {
            claude = true;
            Assert.Contains("Claude", await Render(page, with));
            claude = false;
            var html = await Render(page, with);
            Assert.DoesNotContain("wasn't found", System.Net.WebUtility.HtmlDecode(html));
            Assert.DoesNotContain("Claude", html);
            // Another AI goes by its own name everywhere.
            gemma = true;
            html = await Render(page, with);
            Assert.Contains("Gemma 4", html);
            Assert.DoesNotContain("Claude", html);
            gemma = false;
        }
        var storm = Brainstorms.New(c, null, "The bell");
        c.Brainstorms.Add(storm);
        Brainstorms.Say(c, storm, "Who rang it?", "gm");
        store.Save(c, storm);
        foreach (var on in new[] { true, false })
        {
            claude = on;
            var html = await Render(typeof(OrganizePage), new() { ["Slug"] = slug }, $"organize/my%20game?from={Uri.EscapeDataString(storm.Key)}");
            Assert.Contains("Place something yourself", html);
            Assert.Equal(on, html.Contains("Claude"));
        }
    }

    [Fact]
    public async Task A_step_says_what_is_missing_when_the_gm_has_nothing_to_choose_from()
    {
        var c = store.Load("my game")!;
        Directory.CreateDirectory(Path.Combine(c.Folder, "sessions"));
        var session = new Session { Key = "sessions/s90", Id = "s90", Title = "Session 90", Direction = new() { Tone = "Slow", Confirmed = true }, Step = "debrief" };
        session.Items.Add(new() { Id = "i1", Text = "They bribed the clerk", Outcome = Outcome.Happened });
        store.Save(c, session);
        Dictionary<string, object?> at = new() { ["Slug"] = c.Slug, ["SessionId"] = "s90" };
        Assert.Contains("0 still to review, 1 without a thread", await Render(typeof(Debrief), at));
        Assert.DoesNotContain("+ Page</strong> under Topics", await Render(typeof(ThreadsStep), at));
        File.Delete(Path.Combine(c.Folder, "threads", "a.md"));
        Assert.Contains("+ Page</strong> under Topics", await Render(typeof(ThreadsStep), at));
    }

    [Fact]
    public async Task Without_sessions_a_campaign_opens_on_its_name_and_shows_none()
    {
        var at = new Dictionary<string, object?> { ["Slug"] = "my game" };
        Directory.CreateDirectory(Path.Combine(root, "my game", "sessions"));
        File.WriteAllText(Path.Combine(root, "my game", "sessions", "s1.md"), "---\ntype: session\nid: s1\ntitle: Session 1\nstep: prep\n---\n");
        var link = "href=\"/c/my%20game/s1";
        // With them, the newest session opens instead, so there is nothing to see here.
        Assert.DoesNotContain("Choose a page", await Render(typeof(CampaignHome), at));
        Assert.Contains("At the table", await Render(typeof(ThreadPage), new(at) { ["Name"] = "a" }));
        features = new(root, new ConfigurationBuilder().Build());
        features.Use(features.Modules.Single(m => m is SessionsModule), false);
        Assert.Contains("Choose a page", await Render(typeof(CampaignHome), at));
        var page = await Render(typeof(ThreadPage), new(at) { ["Name"] = "a" });
        Assert.DoesNotContain("At the table", page);
        Assert.DoesNotContain("Plan Session", page);
        Assert.DoesNotContain(link, page);
    }

    [Fact]
    public async Task The_guide_and_the_claude_page_open_with_and_without_claude()
    {
        foreach (var on in new[] { true, false })
        {
            claude = on;
            Assert.Contains("Working canon", await Render(typeof(GuidePage), []));
            var html = await Render(typeof(ClaudePage), [], "claude?back=%2F%2Fevil.example");
            Assert.Contains("Where your words go", html);
            Assert.DoesNotContain("evil.example", html);
            Assert.Contains(on ? "Claude answers. What you ask goes to Anthropic" : "Not set up. The app works without it.", await Render(typeof(Home), []));
        }
    }

    [Fact]
    public async Task A_new_version_is_offered_and_the_page_warns_if_campaigns_get_a_new_format()
    {
        var html = await Render(typeof(UpdatesPage), []);
        Assert.Contains("runs from its source code", html);
        Assert.Contains("/updates", await Render(typeof(Home), []));

        var releases = Directory.CreateDirectory(Path.Combine(root, ".releases")).FullName;
        foreach (var format in new[] { CampaignStore.Format, CampaignStore.Format + 1 })
        {
            updates = AppUpdatesTests.Installed(Path.Combine(root, ".settings"), releases, "1.0.0");
            AppUpdatesTests.Release(releases, "1.1.0", $"A **bell**.\n\n<!-- campaign-format: {format} -->");
            Assert.DoesNotContain("1.1.0", await Render(typeof(Home), []));
            await updates.Look();
            Assert.Contains("Version 1.1.0 of Campaign Loom is out", await Render(typeof(Home), []));
            html = await Render(typeof(UpdatesPage), []);
            Assert.Contains("Offer previews too", html);
            Assert.Contains("<strong>bell</strong>", html);
            Assert.Contains("Download it", html);
            Assert.Equal(format > CampaignStore.Format, html.Contains("older versions can't open it", StringComparison.Ordinal));
            await updates.Download();
            Assert.Contains("Restart and update", await Render(typeof(UpdatesPage), []));
        }
    }

    [Fact]
    public async Task The_feedback_page_warns_that_it_is_public_and_waits_for_text()
    {
        Assert.Contains("no place to send feedback", await Render(typeof(FeedbackPage), []));
        settings["Feedback"] = "https://github.com/someone/app/issues";
        var html = await Render(typeof(FeedbackPage), [], "feedback?back=%2F%2Fevil.example");
        Assert.Contains("Anyone can read it", html);
        Assert.DoesNotContain("issues/new", html);
        Assert.DoesNotContain("evil.example", html);
        Assert.Contains("/feedback", await Render(typeof(Home), []));
        Assert.Contains("/feedback?back=", await Render(typeof(GuidePage), []));
    }

    private readonly Dictionary<string, string?> settings = [];
    private bool claude = true;
    private bool gemma;
    private sealed class Gemma(bool chosen) : IAi
    {
        public bool Chosen => chosen;
        public string Name => "Gemma 4";
        public string Settings => "/gemma";
        public string Id => "gemma";
        public string Title => "Gemma";
        public bool Offered => chosen;
        public string? Model => "gemma";
        public IReadOnlyList<AiModel> Mine => [];
        public string Goes => "It goes nowhere.";
        public void Use(string model) { }
        public IAsyncEnumerable<ChatEvent> Send(ChatQuestion question, CancellationToken cancel) => throw new NotSupportedException();
    }

    /// <summary>With a stand-in for Claude Code that is there, but does nothing.</summary>
    private ClaudeSetup Claude()
    {
        var file = Path.Combine(Directory.CreateDirectory(Path.Combine(root, ".claude-code")).FullName, "claude");
        File.WriteAllText(file, "");
        return new(root, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Claude:Path"] = file }).Build(), []);
    }

    /// <summary>Claude is on or off as the test wants. The rest is as usual.</summary>
    private Features Usual()
    {
        var usual = features ?? new Features(root, new ConfigurationBuilder().Build());
        if (usual.On<ClaudeModule>() != claude) usual.Use(usual.Modules.OfType<ClaudeModule>().Single(), claude);
        return usual;
    }

    private Places? places;
    private AppUpdates? updates;
    private Features? features;
    private sealed class FakeLife : Microsoft.Extensions.Hosting.IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => default;
        public CancellationToken ApplicationStopping => default;
        public CancellationToken ApplicationStopped => default;
        public void StopApplication() { }
    }

    private Launch launch = new(false);
    private GitHubAccount account = Account(null);
    private static GitHubAccount Account(string? id) =>
        new(new HttpClient(), new SignInFile(new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider(), Path.Combine(Path.GetTempPath(), $"gm-none-{Guid.NewGuid():N}")), id);

    private async Task<string> Render(Type page, Dictionary<string, object?> parameters, string url = "", Campaign? look = null)
    {
        var services = new ServiceCollection().AddLogging().AddMudServices()
            .AddSingleton(store).AddScoped<Saver>().AddSingleton(new ThemeStore(root))
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .AddSingleton(Claude()).AddSingleton<ClaudeCode>().AddSingleton<IAi>(s => s.GetRequiredService<ClaudeCode>()).AddSingleton<ChosenAi>().AddSingleton<IChatProvider>(s => s.GetRequiredService<ChosenAi>()).AddSingleton<Assistant>().AddSingleton<Sync>().AddSingleton<IElsewhere>(s => s.GetRequiredService<Sync>()).AddSingleton<Imports>().AddSingleton(s => new Saves(store, () => s.GetRequiredService<Features>().Using(s.GetServices<IElsewhere>()))).AddSingleton(places ?? Places.Fixed(root, root, root)).AddSingleton<Microsoft.Extensions.Hosting.IHostApplicationLifetime, FakeLife>().AddSingleton(account).AddSingleton(launch).AddSingleton(updates ?? new AppUpdates(root, null))
            .AddSingleton(s => new NewCampaigns(store, s.GetRequiredService<Saves>(), root, "nowhere"))
            .AddSingleton<IMakesCampaigns>(s => s.GetRequiredService<NewCampaigns>()).AddSingleton<ISaving>(s => s.GetRequiredService<Saves>()).AddSingleton<ISteps, StepFiles>()
            .AddSingleton<NavigationManager>(new FakeNavigation(url))
            .AddSupplyValueFromQueryProvider()
            .AddSingleton<IJSRuntime, FakeJs>().AddSingleton(Usual())
            .AddSingleton<IWebHostEnvironment, FakeHost>()
            .AddSingleton<IAi>(new Gemma(gemma))
            .BuildServiceProvider();
        if (look is not null) services.GetRequiredService<Saves>().Look(look, false);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync(page, ParameterView.FromDictionary(parameters))).ToHtmlString());
    }

    private sealed class FakeNavigation : NavigationManager
    {
        public FakeNavigation(string url) => Initialize("http://localhost/", "http://localhost/" + url);
        protected override void SetNavigationLockState(bool value) { }
    }

    private sealed class FakeJs : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => default;
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken token, object?[]? args) => default;
    }

    private sealed class FakeHost : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "";
    }
}
