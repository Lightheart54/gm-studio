using Microsoft.JSInterop;
using CampaignLoom.Chat;

namespace CampaignLoom.Web;

/// <summary>No AI works in the web app yet, so nothing asks for its instructions.</summary>
public sealed class StepsHere : ISteps
{
    public Task<string?> Read(string file, CancellationToken cancel) => Task.FromResult<string?>(null);
}

/// <summary>The app's own settings, which the shared code keeps in files. Here those are only in memory, so the browser keeps them.</summary>
public static class Settings
{
    public const string Folder = "/settings";
    private static readonly string[] Files = ["theme.json", "features.json"];

    public static void Bring(IJSInProcessRuntime js)
    {
        Directory.CreateDirectory(Folder);
        foreach (var f in Files) if (js.Invoke<string?>("device.get", "campaign-loom:" + f) is { } text) File.WriteAllText(Path.Combine(Folder, f), text);
    }

    public static void Keep(IJSInProcessRuntime js)
    {
        foreach (var f in Files)
            if (Path.Combine(Folder, f) is var file && File.Exists(file))
                try { js.InvokeVoid("device.set", "campaign-loom:" + f, File.ReadAllText(file)); }
                catch (JSException) { /* They last until the page is closed. */ }
    }
}
