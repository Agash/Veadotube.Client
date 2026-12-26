# Veadotube.Client

.NET client for [veadotube](https://veado.tube) and veadotube mini: show, stack and follow the states of the avatar, get
their pictures, use push-to-talk, and read and change boolean and number nodes. It also finds the running programs and
sends single commands without a connection. Native AOT compatible, for `net11.0` and `net10.0`.

## Install

```shell
dotnet add package Veadotube.Client
dotnet add package Veadotube.Client.DependencyInjection   # optional
```

veadotube's WebSocket server has to be on. veadotube mini turns it on by itself; the switch is in its settings.

## Use

```csharp
using Veadotube.Client;

VeadotubeInstance? running = await new VeadotubeInstances().FindAsync(VeadotubeInstance.Mini);
if (running is { Endpoint: { } endpoint })
{
    await using VeadotubeClient veadotube = new(new() { Endpoint = endpoint, ClientName = "My app" });
    await veadotube.ConnectAsync();

    StatesNode avatar = veadotube.States();
    foreach (VeadotubeState state in await avatar.ListAsync())
    {
        Console.WriteLine($"{state.Id}: {state.Name}");
    }

    await avatar.PushAsync("happy");
}
```

veadotube lists each program that connects under its `ClientName`.

### Nodes

veadotube mini always has two nodes, both with the id `mini`, which `States()` and `Boolean()` use unless they are given
another one. In veadotube you add WebSocket nodes yourself and choose their ids.

| Node | Get with | Methods |
|---|---|---|
| States: the avatar | `States(id)` | `ListAsync`, `PeekAsync`, `GetThumbnailAsync`, `SetAsync`, `PushAsync`, `PopAsync`, `ToggleAsync`, `ClearAsync` |
| Boolean: push-to-talk, switches | `Boolean(id)` | `GetAsync`, `SetAsync`, `ToggleAsync`, `ClearAsync` |
| Number: counters, sliders | `Number(id)` | `GetAsync`, `SetAsync`, `AddAsync`, `ClearAsync` |

`GetNodesAsync` lists the nodes. A request for a node that is not there throws a `VeadotubeNodeNotFoundException` with the
ids there are. veadotube does not confirm a change, so a method that changes something ends when it is sent.

The states are a stack, and the one on top shows. `SetAsync` replaces the stack, `PushAsync` puts a state on top, and
`PopAsync` takes it away again, so the one below returns.

A number can have a range. `SetAsync` without a range removes it, `AddAsync` keeps it:

```csharp
NumberNode score = veadotube.Number("score");
await score.SetAsync(0, new NumberRange(0, 10));
await score.AddAsync(1);
```

### Follow changes

Every node has a `WatchAsync`, and `WatchNodesAsync` follows the list of nodes. Dispose the result to stop.

```csharp
await using IAsyncDisposable watch = await veadotube.States().WatchAsync(
    state => Console.WriteLine($"Shows {state ?? "nothing"}")
);
```

veadotube answers a request with the same message that tells of a change, so the handler hears those as well.

### Connection

The client does not connect again by itself. `Disconnected` occurs when the connection ends, what was followed ends with
it, and `ConnectAsync` opens a new one.

### Running programs

`VeadotubeInstances` reads the files veadotube keeps in `~/.veadotube/instances`. `GetRunningAsync` gets all programs, and
`WatchAsync` tells when one starts or ends:

```csharp
await foreach (var programs in new VeadotubeInstances().WatchAsync())
{
    Console.WriteLine(string.Join(", ", programs.Select(program => program.Name)));
}
```

### Single commands

`VeadotubeCommands` sends the commands of veadotube's command line over HTTP, without a connection:

```csharp
using HttpClient http = new();
VeadotubeCommands commands = new(http, new Uri("http://127.0.0.1:2424"));
await commands.RunAsync(["nodes", "stateEvents", "mini", "toggle", "happy"]);
```

### Newer versions

`SendAsync` sends a node something the client has no method for, with the types of your own source-generated JSON context.
`UnknownMessageReceived` passes on the messages it has no type for.

## Dependency injection

```csharp
using Veadotube.Client.DependencyInjection;

services.AddVeadotubeClient(options => options.ClientName = "My app");
```

This registers one `VeadotubeClient` for the whole application.

## Source

The client follows veadotube's [API documentation](https://veado.tube/docs/tech/api/) and its open source
[Stream Deck plugin](https://gitlab.com/veadotube/streamdeck).

## License

[MIT](LICENSE.txt). veadotube is made by olmewe and BELLA!; this project is not affiliated with it.
