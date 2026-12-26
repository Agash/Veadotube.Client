using System.Collections.Immutable;
using Veadotube.Client.Internal;

namespace Veadotube.Client;

/// <summary>
/// A node with a stack of states, such as the avatar of veadotube mini. The state on top is the one that shows.
/// </summary>
public sealed class StatesNode
{
    private readonly VeadotubeClient _client;

    internal StatesNode(VeadotubeClient client, string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _client = client;
        Id = id;
    }

    /// <summary>Gets its id.</summary>
    public string Id { get; }

    /// <summary>Gets the states there are.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The states.</returns>
    public Task<ImmutableArray<VeadotubeState>> ListAsync(CancellationToken ct = default)
    {
        VeadotubeSession session = _client.Session;
        return session.AskAsync(
            session.StateLists,
            VeadotubeNodeTypes.States,
            Id,
            Id,
            new("list"),
            VeadotubeJsonContext.Default.NodeCommand,
            ct
        );
    }

    /// <summary>Gets the state on top of the stack, the one that shows.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The state's id, or null when the stack is empty.</returns>
    public Task<string?> PeekAsync(CancellationToken ct = default)
    {
        VeadotubeSession session = _client.Session;
        return session.AskAsync(
            session.CurrentStates,
            VeadotubeNodeTypes.States,
            Id,
            Id,
            new("peek"),
            VeadotubeJsonContext.Default.NodeCommand,
            ct
        );
    }

    /// <summary>Gets the picture of a state.</summary>
    /// <param name="stateId">The state's id.</param>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The picture, or null when the state has none.</returns>
    public Task<VeadotubeThumbnail?> GetThumbnailAsync(
        string stateId,
        CancellationToken ct = default
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(stateId);
        VeadotubeSession session = _client.Session;
        return session.AskAsync(
            session.Thumbnails,
            VeadotubeNodeTypes.States,
            Id,
            (Id, stateId),
            new("thumb", stateId),
            VeadotubeJsonContext.Default.StateCommand,
            ct
        );
    }

    /// <summary>Shows a state and empties the rest of the stack.</summary>
    /// <param name="stateId">The state's id.</param>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task SetAsync(string stateId, CancellationToken ct = default) =>
        DoAsync("set", stateId, ct);

    /// <summary>Puts a state on top of the stack. When it goes, the one below shows again.</summary>
    /// <param name="stateId">The state's id.</param>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task PushAsync(string stateId, CancellationToken ct = default) =>
        DoAsync("push", stateId, ct);

    /// <summary>Takes a state from the stack, wherever it is in it.</summary>
    /// <param name="stateId">The state's id.</param>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task PopAsync(string stateId, CancellationToken ct = default) =>
        DoAsync("pop", stateId, ct);

    /// <summary>Takes the state that shows from the stack, so the one below shows again.</summary>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public async Task PopAsync(CancellationToken ct = default)
    {
        if (await PeekAsync(ct).ConfigureAwait(false) is { Length: > 0 } current)
        {
            await PopAsync(current, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Takes a state from the stack when it is in it, or else puts it on top.</summary>
    /// <param name="stateId">The state's id.</param>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task ToggleAsync(string stateId, CancellationToken ct = default) =>
        DoAsync("toggle", stateId, ct);

    /// <summary>Empties the stack. Where a state has to show, the one on top stays.</summary>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task ClearAsync(CancellationToken ct = default) =>
        _client.Session.SendAsync(
            VeadotubeNodeTypes.States,
            Id,
            new("clear"),
            VeadotubeJsonContext.Default.NodeCommand,
            ct
        );

    /// <summary>Follows which state shows.</summary>
    /// <param name="changed">
    /// Gets the id of the state on top, or null for none, whenever veadotube sends it, also as the answer to
    /// <see cref="PeekAsync"/>. The next message waits until it returns.
    /// </param>
    /// <param name="ct">Cancels the start.</param>
    /// <returns>Ends the following when it is disposed. The end of the connection ends it too.</returns>
    public Task<IAsyncDisposable> WatchAsync(
        Action<string?> changed,
        CancellationToken ct = default
    )
    {
        VeadotubeSession session = _client.Session;
        return session.WatchAsync(
            session.CurrentStates,
            VeadotubeNodeTypes.States,
            Id,
            changed,
            ct
        );
    }

    private Task DoAsync(string command, string stateId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrEmpty(stateId);
        return _client.Session.SendAsync(
            VeadotubeNodeTypes.States,
            Id,
            new(command, stateId),
            VeadotubeJsonContext.Default.StateCommand,
            ct
        );
    }
}
