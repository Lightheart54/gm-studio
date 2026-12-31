using System.Runtime.CompilerServices;
using CampaignLoom.Modules;
using CampaignLoom.Modules.Brainstorming;
using CampaignLoom.Modules.Sessions;
using CampaignLoom.Modules.Sessions.AtTheTable;
using CampaignLoom.Modules.Sessions.Debriefing;
using CampaignLoom.Modules.Sessions.Planning;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CampaignLoom.Tests;

public sealed class ModuleTests : IDisposable
{
    /// <summary>Where the core still uses a module. Don't add to this: give the module a place on the screen instead, or move the code into it.</summary>
    private static readonly string[] Crossings = [];

    private sealed class Usual : Module { public override string Id => "usual"; public override string Name => "Usual"; public override string About => ""; }
    private sealed class New : Module { public override string Id => "new"; public override string Name => "New"; public override string About => ""; public override bool Trial => true; }

    private readonly string root = Directory.CreateTempSubdirectory("campaign-loom").FullName;
    private readonly Module usual = new Usual(), trial = new New();
    public void Dispose() => Directory.Delete(root, true);

    private Features Load(params (string, string?)[] settings) =>
        new(root, new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(s => s.Item1, s => s.Item2)).Build(), [usual, trial]);

    [Fact]
    public void A_trial_is_off_until_the_gm_turns_it_on_and_the_choice_is_kept()
    {
        var f = Load();
        Assert.Equal((true, false), (f.On(usual), f.On(trial)));
        f.Use(usual, false);
        f.Use(trial, true);
        f = Load();
        Assert.Equal((false, true), (f.On(usual), f.On(trial)));
        // Back to the usual leaves nothing behind, so it follows what a later version makes usual.
        f.Use(usual, true);
        f.Use(trial, false);
        Assert.Equal("{}", File.ReadAllText(Path.Combine(root, "features.json")));
    }

    [Fact]
    public void The_settings_win_over_the_gms_choice()
    {
        Load().Use(trial, true);
        var f = Load(("Features:new", "false"));
        Assert.False(f.On(trial));
        Assert.True(f.Fixed(trial));
        Assert.False(f.Fixed(usual));
    }

    [Fact]
    public void The_settings_can_name_the_only_modules_to_have_on()
    {
        var f = Load(("OnlyFeatures", "other, new"));
        Assert.Equal((false, true), (f.On(usual), f.On(trial)));
        Assert.True(f.Fixed(usual));
        // One that is named on its own wins.
        Assert.True(Load(("OnlyFeatures", "none"), ("Features:usual", "true")).On(usual));
    }

    [Fact]
    public void Choices_of_a_newer_version_are_kept_and_a_broken_file_changes_nothing()
    {
        var file = Path.Combine(root, "features.json");
        File.WriteAllText(file, "{ \"later\": true }");
        Load().Use(usual, false);
        Assert.Contains("later", File.ReadAllText(file));
        File.WriteAllText(file, "not json");
        Assert.True(Load().On(usual));
    }

    [Fact]
    public void Pages_belong_to_the_module_whose_folder_they_are_in()
    {
        var f = new Features(root, new ConfigurationBuilder().Build());
        Assert.IsType<BrainstormingModule>(f.Owner(typeof(BrainstormPage)));
        Assert.IsType<BrainstormingModule>(f.Owner(typeof(OrganizePage)));
        // Each step is in a folder of its own inside the module.
        Assert.All([typeof(SessionHome), typeof(InterviewStep), typeof(TablePage), typeof(Debrief)], t => Assert.IsType<SessionsModule>(f.Owner(t)));
        Assert.Null(f.Owner(typeof(Components.Pages.ThreadPage)));
    }

    [Fact]
    public void Every_module_is_listed_once_and_its_parts_take_a_campaign_and_a_page()
    {
        var types = typeof(Module).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Module)));
        Assert.Equal(types.OrderBy(t => t.Name), Module.All.Select(m => m.GetType()).OrderBy(t => t.Name));
        Assert.Equal(Module.All.Count, Module.All.Select(m => m.Id).Distinct().Count());
        // The first page and the form for a new campaign aren't about one that is there.
        var without = new[] { Place.Start, Place.StartButtons, Place.NewCampaign, Place.NewCampaignBelow };
        foreach (var part in Module.All.SelectMany(m => m.Adds).Where(a => !without.Contains(a.Key)).Select(a => a.Value))
        foreach (var name in new[] { "Campaign", "Page" })
            Assert.True(part.GetProperty(name)?.IsDefined(typeof(ParameterAttribute), true), $"{part.Name} needs the parameter {name}");
    }

    /// <summary>Reads the source, because a module's folder is what makes it one.</summary>
    [Fact]
    public void The_core_does_not_use_modules_and_they_do_not_use_each_other()
    {
        var app = Path.Combine(Path.GetDirectoryName(Here())!, "..", "app");
        var found = new List<string>();
        foreach (var file in Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".cs") || f.EndsWith(".razor")))
        {
            var path = Path.GetRelativePath(app, file).Replace('\\', '/');
            if (path.StartsWith("bin/") || path.StartsWith("obj/") || path == "Modules/Module.All.cs") continue;
            var text = File.ReadAllText(file);
            foreach (var name in Module.All.Select(m => m.GetType().Namespace!.Split('.')[^1]))
                if (!path.StartsWith($"Modules/{name}/") && text.Contains($"Modules.{name}")) found.Add($"{path} uses {name}");
        }
        Assert.Equal(Crossings.Order(StringComparer.Ordinal), found.Order(StringComparer.Ordinal));
    }

    private static string Here([CallerFilePath] string path = "") => path;
}
