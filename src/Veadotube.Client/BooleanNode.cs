using Veadotube.Client.Internal;

namespace Veadotube.Client;

/// <summary>A node with a value that is on or off, such as the push-to-talk of veadotube mini.</summary>
public sealed class BooleanNode
{
    private readonly VeadotubeClient _client;

    internal BooleanNode(VeadotubeClient client, string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _client = client;
        Id = id;
    }

    /// <summary>Gets its id.</summary>
    public string Id { get; }

    /// <summary>Gets its value.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The value, or null when it has none.</returns>
    public Task<bool?> GetAsync(CancellationToken ct = default)
    {
        VeadotubeSession session = _client.Session;
        return session.AskAsync(
            session.Booleans,
            VeadotubeNodeTypes.Boolean,
            Id,
            Id,
            new("get"),
            VeadotubeJsonContext.Default.NodeCommand,
            ct
        );
    }

    /// <summary>Sets its value.</summary>
    /// <param name="value">The value.</param>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task SetAsync(bool value, CancellationToken ct = default) =>
        _client.Session.SendAsync(
            VeadotubeNodeTypes.Boolean,
            Id,
            new("set", value),
            VeadotubeJsonContext.Default.BooleanCommand,
            ct
        );

    /// <summary>Switches its value to the other one.</summary>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task ToggleAsync(CancellationToken ct = default) => DoAsync("toggle", ct);

    /// <summary>Takes its value away.</summary>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task ClearAsync(CancellationToken ct = default) => DoAsync("clear", ct);

    /// <summary>Follows its value.</summary>
    /// <param name="changed">
    /// Gets the value whenever veadotube sends it, also as the answer to <see cref="GetAsync"/>. The next message waits
    /// until it returns.
    /// </param>
    /// <param name="ct">Cancels the start.</param>
    /// <returns>Ends the following when it is disposed. The end of the connection ends it too.</returns>
    public Task<IAsyncDisposable> WatchAsync(Action<bool?> changed, CancellationToken ct = default)
    {
        VeadotubeSession session = _client.Session;
        return session.WatchAsync(session.Booleans, VeadotubeNodeTypes.Boolean, Id, changed, ct);
    }

    private Task DoAsync(string command, CancellationToken ct) =>
        _client.Session.SendAsync(
            VeadotubeNodeTypes.Boolean,
            Id,
            new(command),
            VeadotubeJsonContext.Default.NodeCommand,
            ct
        );
}
