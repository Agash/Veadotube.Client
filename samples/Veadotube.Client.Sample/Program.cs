using Veadotube.Client;

// Veadotube.Client.Sample               shows the states of the running veadotube mini, then prints each change
// Veadotube.Client.Sample <state id>    shows a state for three seconds first
using CancellationTokenSource stop = new();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

try
{
    VeadotubeInstance? running = await new VeadotubeInstances().FindAsync(ct: stop.Token);
    if (running is not { Endpoint: { } endpoint })
    {
        await Console.Error.WriteLineAsync("No veadotube is running with its WebSocket server on.");
        return 1;
    }

    Console.WriteLine($"{running.Name} {running.Version} at {endpoint.Authority}");
    await using VeadotubeClient veadotube = new(
        new() { Endpoint = endpoint, ClientName = "Veadotube.Client sample" }
    );
    TaskCompletionSource ended = new();
    veadotube.Disconnected += (_, _) => ended.TrySetResult();
    await veadotube.ConnectAsync(stop.Token);
    foreach (VeadotubeNodeInfo node in await veadotube.GetNodesAsync(stop.Token))
    {
        Console.WriteLine($"{node.Type} {node.Id}: {node.Name}");
    }

    StatesNode avatar = veadotube.States();
    foreach (VeadotubeState state in await avatar.ListAsync(stop.Token))
    {
        Console.WriteLine($"State {state.Id}: {state.Name}");
    }

    await using IAsyncDisposable states = await avatar.WatchAsync(
        state => Console.WriteLine($"Shows {state ?? "nothing"}"),
        stop.Token
    );
    await using IAsyncDisposable talk = await veadotube
        .Boolean()
        .WatchAsync(value => Console.WriteLine($"Push-to-talk {value}"), stop.Token);
    if (args is [string stateId])
    {
        await avatar.PushAsync(stateId, stop.Token);
        await Task.Delay(TimeSpan.FromSeconds(3), TimeProvider.System, stop.Token);
        await avatar.PopAsync(stateId, stop.Token);
    }

    Console.WriteLine("Ctrl+C stops.");
    await ended.Task.WaitAsync(stop.Token);
}
catch (VeadotubeException ex)
{
    await Console.Error.WriteLineAsync(ex.Message);
    return 1;
}
catch (OperationCanceledException)
{
    // Ctrl+C ends the sample.
}

return 0;
