namespace CampaignLoom.Modules;

public abstract partial class Module
{
    /// <summary>What works in a browser. GitHub isn't in it, because the web app has a way of its own to sync. Whatever needs a program or a server on the PC can't be.</summary>
    public static readonly IReadOnlyList<Module> All = [new Sessions.SessionsModule(), new Brainstorming.BrainstormingModule()];
}
