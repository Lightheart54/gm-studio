using System.Text;
using CampaignLoom.Syncing;
using Xunit;

namespace CampaignLoom.Tests;

/// <summary>How the web app keeps a campaign the same on a device and in another place, without losing what either side wrote.</summary>
public class ExchangeTests
{
    private sealed class Side(Dictionary<string, string> files) : ISyncPlace, IHere
    {
        public Dictionary<string, string> Files { get; } = files;
        public Dictionary<string, string> Common { get; private set; } = [];
        public Dictionary<string, string> Kept { get; } = [];
        /// <summary>Happens once, just before something is sent.</summary>
        public Action? Meanwhile { get; set; }
        public int Sends { get; private set; }

        public string Name => "GitHub";
        public static string Id(string text) => SyncFile.IdOf(Encoding.UTF8.GetBytes(text));
        private Dictionary<string, string> Ids() { foreach (var t in Files.Values) Kept[Id(t)] = t; return Files.ToDictionary(f => f.Key, f => Id(f.Value)); }

        Task<There> ISyncPlace.Look() => Task.FromResult(new There(Ids(), string.Join(",", Ids().Select(f => f.Key + f.Value).Order())));
        Task<IReadOnlyDictionary<string, string>> IHere.Look() => Task.FromResult<IReadOnlyDictionary<string, string>>(Ids());
        public Task<byte[]> Read(string path) => Task.FromResult(Encoding.UTF8.GetBytes(Files[path]));
        public async Task Get(There there, IReadOnlyList<SyncFile> files, Func<SyncFile, byte[], Task> got) { foreach (var f in files) await got(f, Encoding.UTF8.GetBytes(Kept[f.Sha])); }
        public Task<string?> Old(string sha) => Task.FromResult(Kept.GetValueOrDefault(sha));

        public async Task<There?> Send(There there, IReadOnlyDictionary<string, byte[]?> files, string? note)
        {
            (var m, Meanwhile) = (Meanwhile, null);
            m?.Invoke();
            if ((await ((ISyncPlace)this).Look()).Moment != there.Moment) return null;
            Sends++;
            Write(files);
            return there;
        }

        public Task<bool> Take(IReadOnlyDictionary<string, byte[]?> files, IReadOnlyDictionary<string, string> was, IReadOnlyDictionary<string, string> common, There there)
        {
            Write(files);
            Common = common.ToDictionary();
            return Task.FromResult(true);
        }

        private void Write(IReadOnlyDictionary<string, byte[]?> files) { foreach (var (p, b) in files) if (b is null) Files.Remove(p); else Files[p] = Encoding.UTF8.GetString(b); }
    }

    private const string Head = "---\ntitle: A\n---\n", Lines = Head + "one\ntwo\nthree\nfour\nfive\n";
    private readonly Side here = new(Start()), there = new(Start());

    private static Dictionary<string, string> Start() => new() { ["campaign.md"] = "# Game\n", ["threads/a.md"] = Lines, ["threads/b.md"] = "b\n", ["npcs/c.md"] = "c\n" };
    private Task<Exchanged> Run(params (string Path, Pick Pick)[] picks) => Exchange.Run(here, there, here.Common, null, picks.ToDictionary(p => p.Path, p => p.Pick));

    private async Task Begin() { await Run(); Assert.Equal(4, here.Common.Count); }
    private void Same() => Assert.Equal(here.Files.OrderBy(f => f.Key), there.Files.OrderBy(f => f.Key));

    [Fact]
    public async Task What_only_one_side_changed_goes_to_the_other()
    {
        await Begin();
        here.Files["threads/a.md"] = "mine\n"; here.Files["threads/new.md"] = "new\n"; here.Files.Remove("npcs/c.md");
        there.Files["threads/b.md"] = "theirs\n"; there.Files["npcs/new.md"] = "new\n";
        var done = await Run();
        Assert.Equal((3, 2, 0), (done.Sent, done.Received, done.Clashes.Count));
        Same();
        Assert.Equal(["campaign.md", "npcs/new.md", "threads/a.md", "threads/b.md", "threads/new.md"], here.Files.Keys.Order(StringComparer.Ordinal));
        Assert.Equal((0, 0), ((await Run()).Sent, there.Sends - 1));
    }

    [Theory]
    [InlineData(Pick.Mine, Head + "ONE\ntwo\nthree\nfour\nfive\n")]
    [InlineData(Pick.Theirs, Head + "one\ntwo\nthree\nfour\nFIVE\n")]
    [InlineData(Pick.Combined, Head + "ONE\ntwo\nthree\nfour\nFIVE\n")]
    public async Task What_both_changed_waits_for_the_gm(string use, string expected)
    {
        await Begin();
        here.Files["threads/a.md"] = Lines.Replace("one", "ONE"); there.Files["threads/a.md"] = Lines.Replace("five", "FIVE");
        here.Files["threads/b.md"] = "mine\n";
        var clash = Assert.Single((await Run()).Clashes);
        // Nothing else has gone anywhere either.
        Assert.Equal(("b\n", 0), (there.Files["threads/b.md"], there.Sends));
        Assert.Empty((await Run((clash.Path, new(use, clash.MineId, clash.TheirsId)))).Clashes);
        Same();
        Assert.Equal(expected, here.Files["threads/a.md"]);
    }

    [Fact]
    public async Task A_choice_doesnt_count_for_a_version_the_gm_hasnt_seen()
    {
        await Begin();
        here.Files["threads/a.md"] = "mine\n"; there.Files["threads/a.md"] = "theirs\n";
        var clash = Assert.Single((await Run()).Clashes);
        there.Files["threads/a.md"] = "newer\n";
        Assert.Single((await Run((clash.Path, new(Pick.Mine, clash.MineId, clash.TheirsId)))).Clashes);
        Assert.Equal("newer\n", there.Files["threads/a.md"]);
    }

    [Fact]
    public async Task A_page_removed_on_one_side_and_changed_on_the_other_is_a_choice_too()
    {
        await Begin();
        here.Files.Remove("threads/a.md"); there.Files["threads/a.md"] = "theirs\n";
        var clash = Assert.Single((await Run()).Clashes);
        Assert.Equal((null, "theirs\n", null), (clash.Mine, clash.Theirs, clash.Combined));
        await Run((clash.Path, new(Pick.Mine, clash.MineId, clash.TheirsId)));
        Same();
        Assert.DoesNotContain("threads/a.md", there.Files.Keys);
    }

    [Fact]
    public async Task What_arrives_there_while_sending_is_brought_in_and_not_written_over()
    {
        await Begin();
        here.Files["threads/a.md"] = "mine\n";
        there.Meanwhile = () => there.Files["threads/b.md"] = "late\n";
        await Run();
        Same();
        Assert.Equal(("mine\n", "late\n"), (here.Files["threads/a.md"], here.Files["threads/b.md"]));
    }

    [Fact]
    public async Task An_emptied_place_doesnt_empty_the_device()
    {
        await Begin();
        there.Files.Clear();
        var done = await Run();
        Assert.Contains("no longer has this campaign", done.Problem);
        Assert.Equal(4, here.Files.Count);
    }

    [Fact]
    public async Task A_campaign_from_a_newer_version_is_not_brought_in()
    {
        await Begin();
        there.Files["campaign.md"] = "---\nformat: 999\n---\n# Game\n"; there.Files["threads/a.md"] = "new\n";
        Assert.Contains("newer version", (await Run()).Problem);
        Assert.Equal(Lines, here.Files["threads/a.md"]);
    }

    [Theory]
    [InlineData("a\nb\nc\n", "X\nb\nc\n", "a\nb\nY\n", "X\nb\nY\n")]
    [InlineData("a\nb\nc\n", "a\nX\nc\n", "a\nY\nc\n", null)]
    [InlineData("a\nb\nc\n", "X\nb\nc\n", "a\nY\nc\n", null)]
    [InlineData("a\nb\nc\n", "a\nc\n", "a\nb\nc\nd\n", "a\nc\nd\n")]
    [InlineData("a\nb\n", "a\nb\nX\n", "a\nb\nY\n", null)]
    [InlineData("a\r\nb\r\nc", "X\r\nb\r\nc", "a\r\nb\r\nY", "X\r\nb\r\nY")]
    public void Two_changes_are_only_put_together_if_they_are_apart(string old, string mine, string theirs, string? expected) =>
        Assert.Equal(expected is null ? null : Head + expected, Exchange.Combine(Head + mine, Head + old, Head + theirs));

    [Fact]
    public void A_page_that_couldnt_be_read_afterwards_isnt_offered() => Assert.Null(Exchange.Combine("---\na: 1\nx: 1\nb: 1\n---\n", "---\nx: 1\nb: 1\n---\n", "---\nx: 1\nb: 1\na: 2\n---\n"));
}
