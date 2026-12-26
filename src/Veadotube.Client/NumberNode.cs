using Veadotube.Client.Internal;

namespace Veadotube.Client;

/// <summary>A node with a number.</summary>
public sealed class NumberNode
{
    private readonly VeadotubeClient _client;

    internal NumberNode(VeadotubeClient client, string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _client = client;
        Id = id;
    }

    /// <summary>Gets its id.</summary>
    public string Id { get; }

    /// <summary>Gets its number.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The number, or null when it has none.</returns>
    public Task<VeadotubeNumber?> GetAsync(CancellationToken ct = default)
    {
        VeadotubeSession session = _client.Session;
        return session.AskAsync(
            session.Numbers,
            VeadotubeNodeTypes.Number,
            Id,
            Id,
            new("get"),
            VeadotubeJsonContext.Default.NodeCommand,
            ct
        );
    }

    /// <summary>Sets its number.</summary>
    /// <param name="value">The number.</param>
    /// <param name="range">The lowest and the highest number from now on. Without it the node has no range any more.</param>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task SetAsync(double value, NumberRange? range = null, CancellationToken ct = default) =>
        ChangeAsync("set", new(value, range), ct);

    /// <summary>Adds to its number.</summary>
    /// <param name="amount">How much; negative to subtract.</param>
    /// <param name="range">The lowest and the highest number from now on. Without it the node keeps its range.</param>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task AddAsync(
        double amount,
        NumberRange? range = null,
        CancellationToken ct = default
    ) => ChangeAsync("add", new(amount, range), ct);

    /// <summary>Takes its number away.</summary>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task ClearAsync(CancellationToken ct = default) =>
        _client.Session.SendAsync(
            VeadotubeNodeTypes.Number,
            Id,
            new("clear"),
            VeadotubeJsonContext.Default.NodeCommand,
            ct
        );

    /// <summary>Follows its number.</summary>
    /// <param name="changed">
    /// Gets the number whenever veadotube sends it, also as the answer to <see cref="GetAsync"/>. The next message waits
    /// until it returns.
    /// </param>
    /// <param name="ct">Cancels the start.</param>
    /// <returns>Ends the following when it is disposed. The end of the connection ends it too.</returns>
    public Task<IAsyncDisposable> WatchAsync(
        Action<VeadotubeNumber?> changed,
        CancellationToken ct = default
    )
    {
        VeadotubeSession session = _client.Session;
        return session.WatchAsync(session.Numbers, VeadotubeNodeTypes.Number, Id, changed, ct);
    }

    private Task ChangeAsync(string command, VeadotubeNumber number, CancellationToken ct) =>
        _client.Session.SendAsync(
            VeadotubeNodeTypes.Number,
            Id,
            new(command, number),
            VeadotubeJsonContext.Default.NumberCommand,
            ct
        );
}
