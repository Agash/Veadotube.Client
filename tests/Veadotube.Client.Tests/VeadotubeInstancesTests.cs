using System.Collections.Immutable;
using System.Globalization;

namespace Veadotube.Client.Tests;

[TestClass]
public sealed class VeadotubeInstancesTests : IDisposable
{
    private const string First = "mini-08dd3cd72f015bb9-000681a2";
    private const string Second = "veado-08dd3cd72f015bba-00000001";

    private readonly TestContext _testContext;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("veadotube-");
    private readonly VeadotubeInstances _instances;

    public VeadotubeInstancesTests(TestContext testContext)
    {
        _testContext = testContext;
        _instances = new(_directory.FullName);
    }

    private CancellationToken Ct => _testContext.CancellationToken;

    public void Dispose() => _directory.Delete(recursive: true);

    [TestMethod]
    public async Task GetRunning_LeavesOutWhatIsOldOrBrokenAsync()
    {
        await WriteAsync(Second, server: "");
        await WriteAsync(First);
        await WriteAsync("mini-08dd3cd72f015bb0-00000002", age: 11);
        await File.WriteAllTextAsync(Path.Combine(_directory.FullName, "broken"), "{", Ct);

        ImmutableArray<VeadotubeInstance> running = await _instances.GetRunningAsync(Ct);

        Assert.AreSequenceEqual([First, Second], running.Select(static i => i.Id));
        Assert.AreEqual(new Uri("ws://127.0.0.1:2424"), running[0].Endpoint);
        Assert.IsNull(running[1].Endpoint);
    }

    [TestMethod]
    public async Task Find_TakesTheOneWithAnOpenServerAsync()
    {
        await WriteAsync(First, server: "");
        await WriteAsync(Second);

        VeadotubeInstance? any = await _instances.FindAsync(ct: Ct);
        Assert.IsNotNull(any);
        Assert.AreEqual(Second, any.Id);
        Assert.AreEqual(any, await _instances.FindAsync(VeadotubeInstance.Veado, Ct));
        Assert.IsNull(await _instances.FindAsync(VeadotubeInstance.Mini, Ct));
    }

    [TestMethod]
    public async Task GetRunning_WithoutTheFolder_IsEmptyAsync() =>
        Assert.IsEmpty(
            await new VeadotubeInstances(Path.Combine(_directory.FullName, "none")).GetRunningAsync(
                Ct
            )
        );

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Watch_TellsOfAStartAndAnEndAsync()
    {
        await using IAsyncEnumerator<ImmutableArray<VeadotubeInstance>> seen = _instances
            .WatchAsync(Ct)
            .GetAsyncEnumerator(Ct);

        Assert.IsTrue(await seen.MoveNextAsync());
        Assert.IsEmpty(seen.Current);
        await WriteAsync(First);
        Assert.IsTrue(await seen.MoveNextAsync());
        Assert.AreEqual(First, Assert.ContainsSingle(seen.Current).Id);
        File.Delete(Path.Combine(_directory.FullName, First));
        Assert.IsTrue(await seen.MoveNextAsync());
        Assert.IsEmpty(seen.Current);
    }

    private Task WriteAsync(string id, string server = "127.0.0.1:2424", int age = 0)
    {
        string time = TimeProvider
            .System.GetUtcNow()
            .AddSeconds(-age)
            .ToUnixTimeSeconds()
            .ToString(CultureInfo.InvariantCulture);
        return File.WriteAllTextAsync(
            Path.Combine(_directory.FullName, id),
            $$"""{"time":{{time}},"name":"veadotube","id":"{{id}}","version":"2.1","language":"en","server":"{{server}}"}""",
            Ct
        );
    }
}
