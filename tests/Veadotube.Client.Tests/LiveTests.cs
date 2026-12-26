using System.Collections.Immutable;
using System.Threading.Channels;

namespace Veadotube.Client.Tests;

/// <summary>Run against a real veadotube mini, and leave it as it was. README.md says how.</summary>
[TestClass]
[TestCategory("Integration")]
[DoNotParallelize]
public sealed class LiveTests(TestContext testContext)
{
    private static VeadotubeInstance? _instance;
    private static VeadotubeClient? _client;

    private static VeadotubeClient Client =>
        _client ?? throw new InvalidOperationException("veadotube is not connected.");

    private static Uri Endpoint =>
        _instance?.Endpoint ?? throw new InvalidOperationException("veadotube is not connected.");

    private CancellationToken Ct => testContext.CancellationToken;

    [ClassInitialize]
    public static async Task ConnectAsync(TestContext context)
    {
        if (Environment.GetEnvironmentVariable("VEADOTUBE_LIVE_TESTS") is not "1")
        {
            Assert.Inconclusive("Set VEADOTUBE_LIVE_TESTS to 1 while veadotube mini runs.");
        }

        _instance = await new VeadotubeInstances().FindAsync(
            VeadotubeInstance.Mini,
            context.CancellationToken
        );
        _client = new(new() { Endpoint = Endpoint, ClientName = "Veadotube.Client tests" });
        await _client.ConnectAsync(context.CancellationToken);
    }

    [ClassCleanup]
    public static async Task DisconnectAsync()
    {
        if (_client is not null)
        {
            await _client.DisposeAsync();
        }
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Instance_IsTheOneFoundAsync()
    {
        VeadotubeInstance instance = await Client.GetInstanceAsync(Ct);

        testContext.WriteLine(instance.ToString());
        Assert.AreEqual(_instance, instance);
        Assert.AreEqual(VeadotubeInstance.Mini, instance.Program);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Nodes_AreTheTwoOfMiniAsync()
    {
        var followed = Channel.CreateUnbounded<ImmutableArray<VeadotubeNodeInfo>>();
        ImmutableArray<VeadotubeNodeInfo> nodes = await Client.GetNodesAsync(Ct);
        await using IAsyncDisposable watch = await Client.WatchNodesAsync(
            list => followed.Writer.TryWrite(list),
            Ct
        );

        Assert.AreSequenceEqual(
            [VeadotubeNodeTypes.Boolean, VeadotubeNodeTypes.States],
            nodes.Select(static node => node.Type).Order(StringComparer.Ordinal)
        );
        Assert.IsTrue(nodes.All(static node => node.Id is VeadotubeClient.MiniNodeId));
        Assert.AreSequenceEqual(nodes, await followed.Reader.ReadAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Node_ThatIsNotThere_IsRefusedAsync()
    {
        VeadotubeNodeNotFoundException error =
            await Assert.ThrowsExactlyAsync<VeadotubeNodeNotFoundException>(() =>
                Client.States("nothing").ListAsync(Ct)
            );

        testContext.WriteLine(error.Message);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task States_ArePushedPoppedToggledAndSetAsync()
    {
        StatesNode avatar = Client.States();
        ImmutableArray<VeadotubeState> states = await avatar.ListAsync(Ct);
        string before = await ShownAsync(avatar);
        string other = states[^1].Id;
        testContext.WriteLine(string.Join(", ", states));
        var followed = Channel.CreateUnbounded<string?>();
        await using IAsyncDisposable watch = await avatar.WatchAsync(
            state => followed.Writer.TryWrite(state),
            Ct
        );
        Assert.AreEqual(before, await followed.Reader.ReadAsync(Ct));

        try
        {
            await avatar.PushAsync(other, Ct);
            Assert.AreEqual(other, await avatar.PeekAsync(Ct));
            await avatar.PopAsync(other, Ct);
            Assert.AreEqual(before, await avatar.PeekAsync(Ct));
            await avatar.ToggleAsync(other, Ct);
            await avatar.ClearAsync(Ct);
            testContext.WriteLine($"Cleared: {await avatar.PeekAsync(Ct) ?? "nothing"}");
            await avatar.SetAsync(other, Ct);
            Assert.AreEqual(other, await avatar.PeekAsync(Ct));
        }
        finally
        {
            await avatar.SetAsync(before, Ct);
        }

        Assert.AreEqual(before, await avatar.PeekAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Thumbnail_IsAPngOfItsSizeAsync()
    {
        StatesNode avatar = Client.States();
        VeadotubeState state = (await avatar.ListAsync(Ct))[0];

        VeadotubeThumbnail? thumbnail = await avatar.GetThumbnailAsync(state.Id, Ct);

        Assert.IsNotNull(thumbnail);
        testContext.WriteLine(thumbnail.ToString());
        Assert.AreEqual(state.ThumbnailHash, thumbnail.Hash);
        Assert.IsTrue(thumbnail.Png.Span[1..].StartsWith("PNG"u8));
        Assert.IsGreaterThan(0, thumbnail.Width);
        Assert.IsGreaterThan(0, thumbnail.Height);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task PushToTalk_IsSwitchedAndFollowedAsync()
    {
        BooleanNode talk = Client.Boolean();
        bool? before = await talk.GetAsync(Ct);
        testContext.WriteLine($"Push-to-talk {before?.ToString() ?? "off"}");
        var followed = Channel.CreateUnbounded<bool?>();
        try
        {
            await talk.ClearAsync(Ct);
            Assert.IsNull(await talk.GetAsync(Ct));
            await using IAsyncDisposable watch = await talk.WatchAsync(
                value => followed.Writer.TryWrite(value),
                Ct
            );
            await talk.SetAsync(value: true, Ct);
            await HeardAsync(followed.Reader, expected: true);
            Assert.IsTrue(await talk.GetAsync(Ct));
            await talk.ToggleAsync(Ct);
            await HeardAsync(followed.Reader, expected: false);
            Assert.IsFalse(await talk.GetAsync(Ct));
            await talk.ClearAsync(Ct);
            Assert.IsNull(await talk.GetAsync(Ct));
        }
        finally
        {
            await (before is { } value ? talk.SetAsync(value, Ct) : talk.ClearAsync(Ct));
        }
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Commands_WorkOrSayWhyNotAsync()
    {
        using HttpClient http = new();
        VeadotubeCommands commands = new(http, Endpoint);

        Assert.AreEqual(
            await ShownAsync(Client.States()),
            await commands.RunAsync(["nodes", VeadotubeNodeTypes.States, "mini", "peek"], Ct)
        );
        VeadotubeException refused = await Assert.ThrowsExactlyAsync<VeadotubeException>(() =>
            commands.RunAsync(["nodes", VeadotubeNodeTypes.States, "mini", "nonsense"], Ct)
        );
        VeadotubeException unknown = await Assert.ThrowsExactlyAsync<VeadotubeException>(() =>
            commands.RunAsync(["nonsense"], Ct)
        );
        testContext.WriteLine($"{refused.Message}\n{unknown.Message}");
    }

    // The answers to requests are heard as well, so a value can come more than once.
    private async Task HeardAsync(ChannelReader<bool?> followed, bool expected)
    {
        while (await followed.ReadAsync(Ct) != expected)
        {
            // The next one.
        }
    }

    private async Task<string> ShownAsync(StatesNode avatar)
    {
        string? shown = await avatar.PeekAsync(Ct);
        Assert.IsNotNull(shown);
        return shown;
    }
}
