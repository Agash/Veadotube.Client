using System.Collections.Immutable;
using System.Threading.Channels;

namespace Veadotube.Client.Tests;

[TestClass]
public sealed class VeadotubeClientTests(TestContext testContext)
{
    private const string States = VeadotubeNodeTypes.States;

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Connect_NamesTheClientAndListsTheNodesAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);

        Assert.AreEqual("Veadotube.Client", app.ClientName);
        Assert.AreSequenceEqual(
            [
                new VeadotubeNodeInfo("boolean", "mini", "push-to-talk"),
                new VeadotubeNodeInfo("stateEvents", "mini", "avatar state"),
                new VeadotubeNodeInfo("number", "score", "Score"),
            ],
            await client.GetNodesAsync(Ct)
        );
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task GetInstance_AsDocumented_IsReadAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        _ = app.Answers(
            """instance:{"event":"info"}""",
            """instance: {"event":"info","name":"veadotube mini","id":"mini-08dd3cd72f015bb9-000681a2","version":"2.1","language":"en","server":"127.0.0.1:2424"}"""
        );
        await using VeadotubeClient client = await app.ConnectAsync(Ct);

        VeadotubeInstance instance = await client.GetInstanceAsync(Ct);

        Assert.AreEqual(
            new VeadotubeInstance(
                "mini-08dd3cd72f015bb9-000681a2",
                "veadotube mini",
                "2.1",
                "en",
                new Uri("ws://127.0.0.1:2424")
            ),
            instance
        );
        Assert.AreEqual(VeadotubeInstance.Mini, instance.Program);
        Assert.AreEqual(0x681a2, instance.ProcessId);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    [DataRow("true", true)]
    [DataRow("false", false)]
    [DataRow("1", true)]
    [DataRow("0", false)]
    [DataRow("{}", null)]
    public async Task Boolean_EachFormOfTheValue_IsReadAsync(string payload, bool? expected)
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        _ = app.Answers(
            FakeVeadotube.Sent("boolean", "mini", """{"event":"get"}"""),
            FakeVeadotube.Payload("boolean", "mini", payload)
        );
        await using VeadotubeClient client = await app.ConnectAsync(Ct);

        Assert.AreEqual(expected, await client.Boolean().GetAsync(Ct));
        Assert.IsTrue(client.IsConnected);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Get_ANodeWithoutAValueSaysNothing_IsNullAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);

        Assert.IsNull(await client.Boolean().GetAsync(Ct));
        Assert.IsNull(await client.Number("score").GetAsync(Ct));
        _ = app.Answers(
            FakeVeadotube.Sent("boolean", "mini", """{"event":"get"}"""),
            FakeVeadotube.Payload("boolean", "mini", "true")
        );
        Assert.IsTrue(await client.Boolean().GetAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Boolean_Changes_AreSentAsDocumentedAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        BooleanNode talk = client.Boolean();

        await talk.SetAsync(value: true, Ct);
        await talk.ToggleAsync(Ct);
        await talk.ClearAsync(Ct);

        await SentAsync(app, "boolean", "mini", """{"event":"set","value":true}""");
        await SentAsync(app, "boolean", "mini", """{"event":"toggle"}""");
        await SentAsync(app, "boolean", "mini", """{"event":"clear"}""");
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Number_WithAndWithoutARange_IsReadAsync()
    {
        string get = FakeVeadotube.Sent("number", "score", """{"event":"get"}""");
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        NumberNode score = client.Number("score");

        _ = app.Answers(get, FakeVeadotube.Payload("number", "score", """{"value":3}"""));
        Assert.AreEqual(new VeadotubeNumber(3), await score.GetAsync(Ct));
        _ = app.Answers(
            get,
            FakeVeadotube.Payload("number", "score", """{"value":3.5,"min":0,"max":10}""")
        );
        Assert.AreEqual(new VeadotubeNumber(3.5, new(0, 10)), await score.GetAsync(Ct));
        _ = app.Answers(get, FakeVeadotube.Payload("number", "score", "{}"));
        Assert.IsNull(await score.GetAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Number_Changes_AreSentAsDocumentedAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        NumberNode score = client.Number("score");

        await score.SetAsync(2, ct: Ct);
        await score.SetAsync(2, new(0, 10), Ct);
        await score.AddAsync(-1, ct: Ct);
        await score.AddAsync(-1, new(0, 10), Ct);
        await score.ClearAsync(Ct);

        await SentAsync(app, "number", "score", """{"event":"set","value":2}""");
        await SentAsync(
            app,
            "number",
            "score",
            """{"event":"set","value":{"value":2,"min":0,"max":10}}"""
        );
        await SentAsync(app, "number", "score", """{"event":"add","value":-1}""");
        await SentAsync(
            app,
            "number",
            "score",
            """{"event":"add","value":{"value":-1,"min":0,"max":10}}"""
        );
        await SentAsync(app, "number", "score", """{"event":"clear"}""");
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task States_AsDocumented_AreReadAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        _ = app.Answers(
                FakeVeadotube.Sent(States, "mini", """{"event":"list"}"""),
                FakeVeadotube.Payload(
                    States,
                    "mini",
                    """{"event":"list","states":[{"id":"awake","name":"awake","thumbHash":"a1"},{"id":"17","name":"asleep"}]}"""
                )
            )
            .Answers(
                FakeVeadotube.Sent(States, "mini", """{"event":"peek"}"""),
                FakeVeadotube.Payload(States, "mini", """{"event":"peek","state":"awake"}""")
            );
        await using VeadotubeClient client = await app.ConnectAsync(Ct);

        Assert.AreSequenceEqual(
            [new VeadotubeState("awake", "awake", "a1"), new VeadotubeState("17", "asleep")],
            await client.States().ListAsync(Ct)
        );
        Assert.AreEqual("awake", await client.States().PeekAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Thumbnails_OfTwoStatesAtOnce_GoToTheirRequestsAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        Task<VeadotubeThumbnail?> awake = client.States().GetThumbnailAsync("awake", Ct);
        Task<VeadotubeThumbnail?> asleep = client.States().GetThumbnailAsync("asleep", Ct);
        _ = await app.ReceiveAsync(Ct);
        _ = await app.ReceiveAsync(Ct);

        await app.SendAsync(
            FakeVeadotube.Payload(
                States,
                "mini",
                """{"event":"thumb","state":"asleep","hash":"","width":0,"height":0,"png":""}"""
            ),
            Ct
        );
        await app.SendAsync(
            FakeVeadotube.Payload(
                States,
                "mini",
                """{"event":"thumb","state":"awake","hash":"a1","width":128,"height":64,"png":"iVBO"}"""
            ),
            Ct
        );

        Assert.IsNull(await asleep);
        VeadotubeThumbnail? picture = await awake;
        Assert.IsNotNull(picture);
        Assert.AreEqual(
            ("awake", "a1", 128, 64),
            (picture.StateId, picture.Hash, picture.Width, picture.Height)
        );
        Assert.AreEqual("iVBO", Convert.ToBase64String(picture.Png.Span));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task States_Changes_AreSentAsDocumentedAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        _ = app.Answers(
            FakeVeadotube.Sent(States, "mini", """{"event":"peek"}"""),
            FakeVeadotube.Payload(States, "mini", """{"event":"peek","state":"top"}""")
        );
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        StatesNode avatar = client.States();

        await avatar.SetAsync("a", Ct);
        await avatar.PushAsync("b", Ct);
        await avatar.PopAsync("b", Ct);
        await avatar.ToggleAsync("c", Ct);
        await avatar.ClearAsync(Ct);
        await avatar.PopAsync(Ct);

        await SentAsync(app, States, "mini", """{"event":"set","state":"a"}""");
        await SentAsync(app, States, "mini", """{"event":"push","state":"b"}""");
        await SentAsync(app, States, "mini", """{"event":"pop","state":"b"}""");
        await SentAsync(app, States, "mini", """{"event":"toggle","state":"c"}""");
        await SentAsync(app, States, "mini", """{"event":"clear"}""");
        await SentAsync(app, States, "mini", """{"event":"peek"}""");
        await SentAsync(app, States, "mini", """{"event":"pop","state":"top"}""");
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Watch_TwoFollowers_ListensOnceAndStopsWithTheLastAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        var seen = Channel.CreateUnbounded<string>();
        StatesNode avatar = client.States();

        IAsyncDisposable first = await avatar.WatchAsync(s => seen.Writer.TryWrite($"1 {s}"), Ct);
        IAsyncDisposable second = await avatar.WatchAsync(
            s => seen.Writer.TryWrite($"2 {s ?? "none"}"),
            Ct
        );
        string listen = await app.ReceiveAsync(Ct);

        // A key twice: neither of the two values is passed on.
        await app.SendAsync(
            FakeVeadotube.Payload(States, "mini", """{"event":"peek","state":"a","state":"b"}"""),
            Ct
        );
        await app.SendAsync(
            FakeVeadotube.Payload(States, "mini", """{"event":"peek","state":"awake"}"""),
            Ct
        );
        Assert.AreEqual("1 awake", await seen.Reader.ReadAsync(Ct));
        Assert.AreEqual("2 awake", await seen.Reader.ReadAsync(Ct));

        await first.DisposeAsync();
        await first.DisposeAsync();
        await app.SendAsync(FakeVeadotube.Payload(States, "mini", """{"event":"peek"}"""), Ct);
        Assert.AreEqual("2 none", await seen.Reader.ReadAsync(Ct));
        await second.DisposeAsync();

        Assert.Contains("""{"event":"listen","token":""", listen);
        Assert.AreEqual(
            listen.Replace("listen", "unlisten", StringComparison.Ordinal),
            await app.ReceiveAsync(Ct)
        );
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Watch_AFollowerThatFails_KeepsTheOthersAndTheConnectionAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        TaskCompletionSource<bool?> seen = new();
        await using IAsyncDisposable broken = await client
            .Boolean()
            .WatchAsync(static _ => throw new InvalidOperationException("broken"), Ct);
        await using IAsyncDisposable follower = await client
            .Boolean()
            .WatchAsync(value => seen.TrySetResult(value), Ct);

        await app.SendAsync(FakeVeadotube.Payload("boolean", "mini", "true"), Ct);

        Assert.IsTrue(await seen.Task.WaitAsync(Ct));
        Assert.IsTrue(client.IsConnected);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task WatchNodes_ANodeIsAdded_CanBeUsedAtOnceAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        var seen = Channel.CreateUnbounded<ImmutableArray<VeadotubeNodeInfo>>();
        await using IAsyncDisposable follower = await client.WatchNodesAsync(
            nodes => seen.Writer.TryWrite(nodes),
            Ct
        );
        Assert.StartsWith("""nodes:{"event":"listen","token":""", await app.ReceiveAsync(Ct));
        Assert.HasCount(3, await seen.Reader.ReadAsync(Ct));

        await app.SendAsync(
            """nodes: {"event":"list","entries":[{"type":"number","id":"new"}]}""",
            Ct
        );

        Assert.AreSequenceEqual(
            [new VeadotubeNodeInfo("number", "new", "new")],
            await seen.Reader.ReadAsync(Ct)
        );
        await client.Number("new").ClearAsync(Ct);
        await SentAsync(app, "number", "new", """{"event":"clear"}""");
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Message_WithZerosAtItsEnd_IsReadAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        _ = app.Answers(
            FakeVeadotube.Sent(States, "mini", """{"event":"peek"}"""),
            FakeVeadotube.Payload(States, "mini", """{"event":"peek","state":"awake"}""") + "\0\0"
        );
        await using VeadotubeClient client = await app.ConnectAsync(Ct);

        Assert.AreEqual("awake", await client.States().PeekAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Message_BrokenOrUnknown_KeepsTheConnectionAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        TaskCompletionSource<UnknownMessageReceivedEventArgs> unknown = new();
        client.UnknownMessageReceived += (_, e) => unknown.TrySetResult(e);

        await app.SendAsync("no channel", Ct);
        await app.SendAsync("nodes: {", Ct);
        await app.SendAsync("""scenes: {"event":"changed"}""", Ct);

        UnknownMessageReceivedEventArgs message = await unknown.Task.WaitAsync(Ct);
        Assert.AreEqual("scenes", message.Channel);
        Assert.AreSequenceEqual(""" {"event":"changed"}"""u8.ToArray(), message.Content.ToArray());
        Assert.HasCount(3, await client.GetNodesAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    [DataRow(true, DisplayName = "Read")]
    [DataRow(false, DisplayName = "Change")]
    public async Task ANodeThatDoesNotExist_IsReportedAsync(bool read)
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        StatesNode states = client.States("maxi");

        VeadotubeNodeNotFoundException error =
            await Assert.ThrowsExactlyAsync<VeadotubeNodeNotFoundException>(() =>
                read ? states.PeekAsync(Ct) : states.SetAsync("awake", Ct)
            );

        Assert.AreEqual(("stateEvents", "maxi"), (error.NodeType, error.NodeId));
        Assert.AreSequenceEqual(["mini"], error.AvailableIds);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task ARequestWithoutAnAnswer_DoesNotTakeTheNextOneAsync()
    {
        string peek = FakeVeadotube.Sent(States, "mini", """{"event":"peek"}""");
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct, TimeSpan.FromSeconds(1));

        VeadotubeException error = await Assert.ThrowsExactlyAsync<VeadotubeException>(() =>
            client.States().PeekAsync(Ct)
        );
        Assert.AreEqual("veadotube did not answer within 1 seconds.", error.Message);

        _ = app.Answers(
            peek,
            FakeVeadotube.Payload(States, "mini", """{"event":"peek","state":"awake"}""")
        );
        Assert.AreEqual("awake", await client.States().PeekAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task TheApplicationCloses_WhatWaitsFailsAndTheClientCanConnectAgainAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        await using VeadotubeClient client = await app.ConnectAsync(Ct);
        TaskCompletionSource disconnected = new();
        client.Disconnected += (_, _) => disconnected.TrySetResult();
        Task<string?> peek = client.States().PeekAsync(Ct);
        _ = await app.ReceiveAsync(Ct);

        await app.CloseAsync(Ct);

        _ = await Assert.ThrowsExactlyAsync<VeadotubeException>(() => peek);
        await disconnected.Task.WaitAsync(Ct);
        Assert.IsFalse(client.IsConnected);
        _ = await Assert.ThrowsExactlyAsync<VeadotubeException>(() =>
            client.States().PeekAsync(Ct)
        );
        await client.ConnectAsync(Ct);
        Assert.HasCount(3, await client.GetNodesAsync(Ct));
    }

    private async Task SentAsync(FakeVeadotube app, string type, string id, string payload) =>
        Assert.AreEqual(FakeVeadotube.Sent(type, id, payload), await app.ReceiveAsync(Ct));
}
