namespace CampaignLoom.Modules;

public abstract partial class Module
{
    /// <summary>Every module there is, in the order the GM sees them. The web app has a list of its own, without what a browser can't do.</summary>
    public static readonly IReadOnlyList<Module> All = [new Sessions.SessionsModule(), new Players.PlayersModule(), new Brainstorming.BrainstormingModule(), new GitHub.GitHubModule(), new Claude.ClaudeModule(), new LocalAi.LocalAiModule(),
        new OpenRouter.OpenRouterModule()];
}
