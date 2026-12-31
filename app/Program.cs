using CampaignLoom;
using CampaignLoom.Campaigns;
using CampaignLoom.Chat;
using CampaignLoom.Components;
using CampaignLoom.Modules;
using CampaignLoom.ServiceDefaults;
using Microsoft.AspNetCore.DataProtection;
using MudBlazor.Services;
using Velopack;

// The installer runs the app with commands of its own, which are dealt with here. This has to come first. An update is only
// installed when the app asks for it, not by itself at the next start.
VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
if (Launch.Detach(args)) return 0;

// Started from a shortcut or another folder, the app's own files are beside the program.
var here = Directory.GetCurrentDirectory();
var home = File.Exists(Path.Combine(here, "appsettings.json")) && Directory.Exists(Path.Combine(here, "Steps")) ? here : AppContext.BaseDirectory;
Launch? launch = null;

// The app starts over in the same process when the GM chooses another campaigns folder, so it can move them while none is open.
NextFolder? next = null;
try { do next = await Start(next); while (next is not null); }
catch (Exception e) when (launch is { Desktop: true })
{
    // There is no terminal to read it in.
    Launch.Tell($"Campaign Loom couldn't go on.\n\n{e.Message}");
    return 1;
}
return 0;

async Task<NextFolder?> Start(NextFolder? change)
{
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = home });
    // The browser keeps unsaved notes by address, so it has to be the same however the app is started.
    var address = builder.Configuration["urls"] is { Length: > 0 } urls ? urls.Split(';')[0] : "http://localhost:5210";
    if (string.IsNullOrEmpty(builder.Configuration["urls"])) builder.WebHost.UseUrls(address);
    var starting = launch is null;
    launch ??= new Launch(builder.Configuration.GetValue("Desktop", false));
    if (starting && launch.Desktop && !await Launch.First(address, Launch.OpenBrowser, Launch.Tell, TimeSpan.FromSeconds(20))) return null;
    builder.Services.AddSingleton(launch);
    builder.AddServiceDefaults();
    // An open page would otherwise hold up stopping for half a minute.
    builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(3));
    // Without this, MudBlazor's styles are only found in Development or once the app is published.
    builder.WebHost.UseStaticWebAssets();
    builder.Services.AddRazorComponents().AddInteractiveServerComponents();
    builder.Services.AddMudServices();
    // "TryCopyOf" runs the app on a throwaway copy of one campaign, and leaves the real ones alone.
    var copy = builder.Configuration["TryCopyOf"] is { Length: > 0 } original ? new Throwaway(Path.Combine(builder.Environment.ContentRootPath, original)) : null;
    var data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create);
    var settings = copy?.Library ?? Places.BringSettings(Path.Combine(data, "FractalStories"), Path.Combine(data, "CampaignLoom"));
    // "CampaignsPath" makes the app use one folder, whatever the GM chose.
    var places = copy is not null ? Places.Fixed(copy.Library, settings, home)
        : builder.Configuration["CampaignsPath"] is { Length: > 0 } told ? Places.Fixed(Path.Combine(home, told), settings, home)
        : Places.Find(settings, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Campaign Loom"), home, Path.Combine(home, "..", "library"), change);
    // Without the campaigns folder, the first page only says so. An empty stand-in keeps the rest of the app from making a new one.
    var standIn = places.Missing ? Directory.CreateTempSubdirectory("campaign-loom-none-").FullName : null;
    var library = standIn ?? places.Library;
    using var store = new CampaignStore(library);
    if (copy is not null && builder.Configuration["TryAt"] is { Length: > 0 } point && !Module.All.Any(m => m.StartAt(store, copy.Slug, point)))
        throw new ArgumentException($"TryAt can't be {point}. See \"Trying things out\" in DESIGN.md.");
    builder.Services.AddSingleton(places);
    builder.Services.AddSingleton(store);
    builder.Services.AddScoped<Saver>();
    builder.Services.AddSingleton(new ThemeStore(settings, old: library));
    builder.Services.AddSingleton(new Features(settings, builder.Configuration));
    builder.Services.AddSingleton(s => ActivatorUtilities.CreateInstance<ChosenAi>(s, settings));
    builder.Services.AddSingleton<IChatProvider>(s => s.GetRequiredService<ChosenAi>());
    builder.Services.AddSingleton<ISteps, StepFiles>();
    builder.Services.AddSingleton<Assistant>();
    var updates = new AppUpdates(settings, builder.Configuration["Updates"]);
    builder.Services.AddSingleton(updates);
    // On Windows only this account can decrypt the sign-in. On a Mac the key is a file that only this account can read.
    builder.Services.AddDataProtection().SetApplicationName("CampaignLoom");
    foreach (var m in Module.All) m.Register(builder.Services, new(settings, Throwaway: copy is not null, builder.Configuration));
    builder.Services.AddSingleton(s => new Saves(store, () => s.GetRequiredService<Features>().Using(s.GetServices<IElsewhere>())));
    builder.Services.AddSingleton<ISaving>(s => s.GetRequiredService<Saves>());
    builder.Services.AddSingleton<Copies>();
    builder.Services.AddSingleton(s => new NewCampaigns(s.GetRequiredService<CampaignStore>(), s.GetRequiredService<Saves>(), library,
        builder.Configuration["ExampleCampaign"]!, available: copy is null && !places.Missing));
    builder.Services.AddSingleton<IMakesCampaigns>(s => s.GetRequiredService<NewCampaigns>());

    var app = builder.Build();
    if (copy is not null) app.Lifetime.ApplicationStopped.Register(copy.Dispose);
    // An entry can hold HTML from someone else. Markup.cs already keeps it from loading anything, and this makes the browser refuse too.
    app.Use((context, next) =>
    {
        context.Response.Headers.ContentSecurityPolicy =
            "img-src 'self' data: blob:; media-src 'self'; font-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; frame-src 'none'; object-src 'none'; form-action 'self'; base-uri 'self'";
        return next();
    });
    // Without this, a browser decides by itself how long to keep a file, and shows a new version of the app with old styles.
    app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" });
    app.UseAntiforgery();
    app.MapDefaultEndpoints();
    app.MapImages();
    app.MapCopies();
    // After an update, the page that asked for it is still open and asks for this until the app is back.
    var awaited = false;
    app.MapGet("/run", () => { awaited = true; return places.Run; });
    launch.Map(app, places.Run);
    // When the app starts over, the page that asked for it is still open.
    if (starting && launch.Desktop) app.Lifetime.ApplicationStarted.Register(async () =>
    {
        // If the GM closed that page meanwhile, the app would be back without showing it.
        if (builder.Configuration.GetValue("Updated", false)) await Task.Delay(TimeSpan.FromSeconds(10));
        if (!awaited) Launch.OpenBrowser(address);
    });
    app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
    var (saves, campaigns) = (app.Services.GetRequiredService<Saves>(), app.Services.GetRequiredService<NewCampaigns>());
    await app.RunAsync();
    // Git may still be at work for a page that has closed. Nothing may change in a campaign once it is being moved, and quitting lets Git finish.
    if (places.Next is not null || launch.Desktop)
    {
        campaigns.Close();
        saves.Close();
    }
    if (standIn is not null) Directory.Delete(standIn, true);
    if (updates.Restarting && places.Next is null) updates.Install(args);
    return places.Next;
}
