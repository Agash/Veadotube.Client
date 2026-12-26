namespace Veadotube.Client.Tests;

[TestClass]
public sealed class VeadotubeCommandsTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Run_SendsEachWordAsDocumentedAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        app.CommandAnswer = ("Success", "boolean mini\nstateEvents mini\n");
        using HttpClient http = new();

        string answer = await new VeadotubeCommands(http, app.Endpoint).RunAsync(
            ["nodes", "stateEvents", "mini", "push", "#1 & more"],
            Ct
        );

        Assert.AreEqual("boolean mini\nstateEvents mini", answer);
        Assert.AreEqual(
            "?cmd0=nodes&cmd1=stateEvents&cmd2=mini&cmd3=push&cmd4=%231%20%26%20more",
            app.Command
        );
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Run_WhatVeadotubeRefuses_ThrowsAsync()
    {
        await using FakeVeadotube app = await FakeVeadotube.StartAsync(Ct);
        app.CommandAnswer = ("Error", "unknown channel");
        using HttpClient http = new();

        VeadotubeException error = await Assert.ThrowsExactlyAsync<VeadotubeException>(() =>
            new VeadotubeCommands(http, app.Endpoint).RunAsync(["knots"], Ct)
        );

        Assert.AreEqual("veadotube refused 'knots': unknown channel", error.Message);
    }
}
