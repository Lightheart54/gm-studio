namespace CampaignLoom.Chat;

public abstract record ChatEvent;
public record ChatText(string Text) : ChatEvent;
/// <summary>The whole answer, and what it takes to go on from it. By is the name of the AI that wrote it, unless that is Claude.</summary>
public record ChatDone(string Text, ChatKept? Kept = null, string? By = null) : ChatEvent;
public record ChatFailed(string Message) : ChatEvent;

/// <summary>
/// What an AI needs to go on with a conversation. Only the one named in By understands the rest. Any other starts from the messages.
/// </summary>
public sealed record ChatKept(string By, string Id, string? Brief);

/// <summary>
/// One message to an AI. Its parts stay apart, because each AI has its own way to put them together.
/// </summary>
public sealed record ChatQuestion(string Instructions, string Brief, string Text)
{
    /// <summary>What it is for: the name of the file in Steps with the instructions, such as "table".</summary>
    public string Step { get; init; } = "";
    /// <summary>What was said before this, as the app kept it.</summary>
    public IReadOnlyList<ChatMessage> Before { get; init; } = [];
    public ChatKept? Kept { get; init; }
    /// <summary>
    /// For an AI that can be held to a form: a JSON schema for an object with "propose", which has what the block after the answer holds.
    /// Null if there is no block.
    /// </summary>
    public string? Form { get; init; }
    /// <summary>Only the block is used, and nobody reads what is around it.</summary>
    public bool OnlyBlock { get; init; }
    /// <summary>Pictures to look at with it.</summary>
    public IReadOnlyList<ChatPicture> Pictures { get; init; } = [];
    /// <summary>The campaign's folder.</summary>
    public string Folder { get; init; } = "";
}

public sealed record ChatPicture(string Type, byte[] Bytes);

/// <summary>
/// An AI that the app can ask. It answers with text as it comes, and then with one ChatDone or ChatFailed. What it says when it fails
/// is shown to the GM as it is. It gets no tools, and nothing about the campaign but the question.
/// </summary>
public interface IChatProvider
{
    IAsyncEnumerable<ChatEvent> Send(ChatQuestion question, CancellationToken cancel);
}

/// <summary>The files in Steps, with what an AI is told for each thing it is asked.</summary>
public interface ISteps
{
    /// <summary>The text of one of them, or null if there is none with that name.</summary>
    Task<string?> Read(string file, CancellationToken cancel);
}

/// <summary>
/// The one way to ask an AI from a screen. It finds the instructions for what is asked, and doesn't know which AI answers.
/// </summary>
public sealed class Assistant(IChatProvider provider, ISteps steps)
{
    private int answering;
    /// <summary>True while an AI is answering on any page.</summary>
    public bool Busy => Volatile.Read(ref answering) > 0;

    /// <summary>Sends one message of a conversation. Without "kept", the answer starts from "before".</summary>
    public async IAsyncEnumerable<ChatEvent> Send(string step, Campaigns.Campaign c, string brief, string text, IReadOnlyList<ChatMessage>? before = null,
        ChatKept? kept = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel = default, bool onlyBlock = false, IReadOnlyList<ChatPicture>? pictures = null)
    {
        var instructions = await steps.Read(step + ".md", cancel) ?? throw new FileNotFoundException($"There are no instructions for {step}.");
        var question = new ChatQuestion(instructions, brief, text)
        {
            Step = step, Before = before ?? [], Kept = kept, Folder = c.Folder, OnlyBlock = onlyBlock, Pictures = pictures ?? [], Form = await steps.Read(step + ".json", cancel),
        };
        Interlocked.Increment(ref answering);
        try
        {
            await foreach (var e in provider.Send(question, cancel)) yield return e;
        }
        finally { Interlocked.Decrement(ref answering); }
    }

    /// <summary>One question outside any conversation. Gives the whole answer, or what went wrong. Both are null if it was stopped. If the step has a block, only that is used.</summary>
    public async Task<(string? Text, string? Error)> Ask(string step, Campaigns.Campaign c, string brief, string text, CancellationToken cancel, IReadOnlyList<ChatPicture>? pictures = null)
    {
        await foreach (var e in Send(step, c, brief, text, onlyBlock: true, cancel: cancel, pictures: pictures))
            switch (e)
            {
                case ChatDone d: return (d.Text, null);
                case ChatFailed f: return (null, f.Message);
            }
        return (null, null);
    }
}
