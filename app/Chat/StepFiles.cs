namespace CampaignLoom.Chat;

/// <summary>Steps as the PC app has them: a folder beside the program.</summary>
public sealed class StepFiles(IWebHostEnvironment env) : ISteps
{
    public async Task<string?> Read(string file, CancellationToken cancel) =>
        Path.Combine(env.ContentRootPath, "Steps", file) is var path && File.Exists(path) ? await File.ReadAllTextAsync(path, cancel) : null;
}
