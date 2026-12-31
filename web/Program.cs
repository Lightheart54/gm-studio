using CampaignLoom.Campaigns;
using CampaignLoom.Chat;
using CampaignLoom.Components;
using CampaignLoom.Modules;
using CampaignLoom.Modules.GitHub;
using CampaignLoom.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
Address.InBrowser = true;
Address.Root = new Uri(builder.HostEnvironment.BaseAddress).AbsolutePath.TrimEnd('/');
builder.Services.AddMudServices();
builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(60) });
// These folders are in the browser's memory, and gone when the page is closed. Shelf.cs keeps the campaigns on the device.
builder.Services.AddSingleton(new CampaignStore("/campaigns"));
// Without the address of the sign-in service, nothing about connecting GitHub is shown.
var service = builder.Configuration["GitHub:SignIn"] is { Length: > 0 } told ? told : null;
builder.Services.AddSingleton<ISignInPlace, SignInHere>();
builder.Services.AddSingleton(s => new GitHubAccount(s.GetRequiredService<HttpClient>(), s.GetRequiredService<ISignInPlace>(),
    service is null ? null : builder.Configuration["GitHub:ClientId"], appName: builder.Configuration["GitHub:AppName"], service: service ?? ""));
builder.Services.AddSingleton<Download>();
// Saving: where this device keeps its campaigns.
builder.Services.AddSingleton<ICampaignStorage, BrowserStorage>();
builder.Services.AddSingleton(s => new Shelf(s.GetRequiredService<ICampaignStorage>(), s.GetRequiredService<CampaignStore>(), "/campaigns"));
// Syncing: the other places a campaign can be in. Their cards are shown in this order.
builder.Services.AddSingleton<FolderSync>().AddSingleton<ISyncService>(s => s.GetRequiredService<FolderSync>());
builder.Services.AddSingleton<GitHubSync>().AddSingleton<ISyncService>(s => s.GetRequiredService<GitHubSync>());
builder.Services.AddSingleton<Syncs>();
builder.Services.AddSingleton<ISaving, WebSaving>();
builder.Services.AddSingleton<IMakesCampaigns, MakesCampaigns>();
builder.Services.AddScoped<Saver>();
// Read when they are first asked for, which is after Settings.Bring.
builder.Services.AddSingleton(_ => new ThemeStore(Settings.Folder));
builder.Services.AddSingleton(s => new Features(Settings.Folder, s.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton<ISteps, StepsHere>();
builder.Services.AddSingleton(s => new ChosenAi(s.GetRequiredService<Features>(), []));
builder.Services.AddSingleton<IChatProvider>(s => s.GetRequiredService<ChosenAi>());
builder.Services.AddSingleton<Assistant>();
var app = builder.Build();
var js = (IJSInProcessRuntime)app.Services.GetRequiredService<IJSRuntime>();
Settings.Bring(js);
app.Services.GetRequiredService<ThemeStore>().Changed += () => Settings.Keep(js);
app.Services.GetRequiredService<Features>().Changed += () => Settings.Keep(js);
// It listens for campaigns being opened, so it has to be there before the first one is.
app.Services.GetRequiredService<Syncs>();
await app.RunAsync();
