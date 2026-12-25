using Veadotube.Client.Errors;
using Veadotube.Client.Messages;

namespace Veadotube.Client.Tests;

[TestClass]
public sealed class RequestTests(TestContext testContext)
{
    private static readonly TimeSpan _long = TimeSpan.FromSeconds(20);

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Messages_Are_The_Channel_A_Colon_And_Json()
    {
        using TestVeadotube app = TestVeadotube.Start();
        await using VeadotubeClient client = await app.ConnectAsync(_long, Ct);
        Assert.AreEqual("Veadotube.Client", app.ClientName, "veadotube refuses unnamed clients");

        Task<NodeListResponse> nodes = client.GetNodesAsync(Ct);
        Assert.AreEqual("""nodes:{"event":"list"}""", await app.ReceiveAsync(Ct));
        await app.SendAsync(
            """instance: {"event":"info","name":"veadotube mini","id":"mini-1","version":"2.1"}""",
            Ct
        );
        await app.SendAsync(
            """nodes: {"event":"list","entries":[{"type":"stateEvents","id":"mini","name":"avatar state"}]}""",
            Ct
        );

        Assert.AreEqual("mini", (await nodes).Entries.Single().Id);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Reply_Is_Readable_After_The_Next_Message_Arrived()
    {
        using TestVeadotube app = TestVeadotube.Start();
        await using VeadotubeClient client = await app.ConnectAsync(_long, Ct);

        for (int round = 0; round < 50; round++)
        {
            Task<StatePeekResponse> peek = client.States("mini").PeekAsync(Ct);
            if (round == 0)
            {
                await AnswerNodesAsync(app);
            }

            await app.ReceiveAsync(Ct);
            await app.SendAsync(State($"state-{round}"), Ct);
            await app.SendAsync(
                """nodes: {"event":"payload","type":"boolean","id":"mini","payload":{"event":"peek","value":true}}""",
                Ct
            );

            Assert.AreEqual($"state-{round}", (await peek).State);
        }
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Request_That_Timed_Out_Does_Not_Take_The_Next_Reply()
    {
        using TestVeadotube app = TestVeadotube.Start();
        await using VeadotubeClient client = await app.ConnectAsync(TimeSpan.FromSeconds(2), Ct);
        Task<StatePeekResponse> unanswered = client.States("mini").PeekAsync(Ct);
        await AnswerNodesAsync(app);
        await app.ReceiveAsync(Ct);
        _ = await Assert.ThrowsExactlyAsync<VeadotubeException>(() => unanswered);

        Task<StatePeekResponse> peek = client.States("mini").PeekAsync(Ct);
        await AnswerNodesAsync(app);
        await app.ReceiveAsync(Ct);
        await app.SendAsync(State("awake"), Ct);

        Assert.AreEqual("awake", (await peek).State);
    }

    [TestMethod]
    [Timeout(15_000, CooperativeCancellation = true)]
    public async Task Request_Fails_At_Once_When_The_App_Closes()
    {
        using TestVeadotube app = TestVeadotube.Start();
        await using VeadotubeClient client = await app.ConnectAsync(_long, Ct);
        Task<StatePeekResponse> peek = client.States("mini").PeekAsync(Ct);
        await AnswerNodesAsync(app);
        await app.ReceiveAsync(Ct);
        await app.CloseAsync(Ct);

        _ = await Assert.ThrowsExactlyAsync<VeadotubeException>(() => peek);
    }

    [TestMethod]
    [Timeout(15_000, CooperativeCancellation = true)]
    [DataRow(true, DisplayName = "Read")]
    [DataRow(false, DisplayName = "Change")]
    public async Task Node_That_Does_Not_Exist_Is_Reported_At_Once(bool read)
    {
        using TestVeadotube app = TestVeadotube.Start();
        await using VeadotubeClient client = await app.ConnectAsync(_long, Ct);
        StateEventsNodeAccessor states = client.States("maxi");

        Task call = read ? states.PeekAsync(Ct) : states.SetAsync("awake", Ct);
        await AnswerNodesAsync(app);

        VeadotubeNodeNotFoundException error =
            await Assert.ThrowsExactlyAsync<VeadotubeNodeNotFoundException>(() => call);
        Assert.AreEqual("maxi", error.NodeId);
        Assert.AreEqual("mini", error.AvailableIds.Single());
    }

    private async Task AnswerNodesAsync(TestVeadotube app)
    {
        Assert.AreEqual("""nodes:{"event":"list"}""", await app.ReceiveAsync(Ct));
        await app.SendAsync(
            """nodes: {"event":"list","entries":[{"type":"stateEvents","id":"mini","name":"avatar state"}]}""",
            Ct
        );
    }

    private static string State(string id) =>
        $$$"""nodes: {"event":"payload","type":"stateEvents","id":"mini","name":"avatar state","payload":{"event":"peek","state":"{{{id}}}"}}""";
}
