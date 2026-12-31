using System.Runtime.CompilerServices;
using CampaignLoom.Campaigns;
using CampaignLoom.Chat;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace CampaignLoom.Tests;

public sealed class AssistantTests : IDisposable
{
    private sealed class Another : IChatProvider
    {
        public ChatQuestion? Asked;
        public ChatEvent[] Says = [new ChatText("Per"), new ChatDone("Perhaps Cass.", new("another", "7", null)), new ChatText("Too late")];
        public async IAsyncEnumerable<ChatEvent> Send(ChatQuestion question, [EnumeratorCancellation] CancellationToken cancel)
        {
            Asked = question;
            await Task.Yield();
            foreach (var e in Says) yield return e;
        }
    }

    private sealed class Host(string root) : IWebHostEnvironment
    {
        public string ContentRootPath { get; set; } = root;
        public string WebRootPath { get; set; } = "";
        public string ApplicationName { get; set; } = "";
        public string EnvironmentName { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private readonly string root = Directory.CreateTempSubdirectory("campaign-loom").FullName;
    private readonly Another other = new();
    private readonly Assistant assistant;
    private readonly Campaign c;

    public AssistantTests()
    {
        Directory.CreateDirectory(Path.Combine(root, "Steps"));
        File.WriteAllText(Path.Combine(root, "Steps", "table.md"), "Be quick.");
        (assistant, c) = (new(other, new StepFiles(new Host(root))), new Campaign { Folder = root });
    }

    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public async Task Any_ai_gets_the_parts_of_a_question_apart()
    {
        IReadOnlyList<ChatMessage> before = [new("gm", "Who rang the bell?")];
        await foreach (var _ in assistant.Send("table", c, "The brief", "Why?", before, new("another", "6", null))) { }
        Assert.Equal(new ChatQuestion("Be quick.", "The brief", "Why?") { Step = "table", Before = before, Kept = new("another", "6", null), Folder = root }, other.Asked);
    }

    [Fact]
    public async Task One_question_gives_the_whole_answer_or_what_went_wrong()
    {
        Assert.Equal(("Perhaps Cass.", null), await assistant.Ask("table", c, "", "Who?", default));
        other.Says = [new ChatFailed("Nobody is home.")];
        Assert.Equal((null, "Nobody is home."), await assistant.Ask("table", c, "", "Who?", default));
    }

    [Fact]
    public void A_chat_remembers_which_ai_it_was_with_and_an_old_one_was_with_claude_code()
    {
        Directory.CreateDirectory(Path.Combine(root, ".studio", "chats"));
        File.WriteAllText(Path.Combine(root, ".studio", "chats", "old.json"), """{"sessionId":"x","lastBrief":"The brief"}""");
        var chat = ChatLog.Load(root, "old");
        Assert.Equal(new ChatKept(FirstAi.Id, "x", "The brief"), chat.Kept);
        chat.Kept = new("another", "7", null);
        chat.Save(root, "old");
        Assert.Equal(new ChatKept("another", "7", null), ChatLog.Load(root, "old").Kept);
    }

    [Fact]
    public async Task It_is_busy_until_the_answer_ends_or_nobody_reads_it_any_more()
    {
        Assert.False(assistant.Busy);
        await foreach (var _ in assistant.Send("table", c, "", "Who?"))
        {
            Assert.True(assistant.Busy);
            break;
        }
        Assert.False(assistant.Busy);
    }
}
