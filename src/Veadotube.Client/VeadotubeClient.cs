using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Veadotube.Client.Internal;

namespace Veadotube.Client;

/// <summary>
/// Controls veadotube and veadotube mini through their WebSocket server. The client can be used from several threads at
/// once. Every request throws a <see cref="VeadotubeException"/> when veadotube does not answer in time or is not
/// connected, and a <see cref="VeadotubeNodeNotFoundException"/> for a node it does not have. veadotube confirms no change:
/// a method that changes something ends when the change is sent.
/// </summary>
/// <param name="options">Where veadotube listens, and how long to wait for it.</param>
/// <param name="logger">The logger.</param>
public sealed partial class VeadotubeClient(
    VeadotubeClientOptions? options = null,
    ILogger<VeadotubeClient>? logger = null
) : IAsyncDisposable
{
    /// <summary>The id of both nodes of veadotube mini: its avatar and its push-to-talk.</summary>
    public const string MiniNodeId = "mini";

    private readonly VeadotubeClientOptions _options = options ?? new();
    private readonly ILogger _logger = logger ?? NullLogger<VeadotubeClient>.Instance;

    [SuppressMessage(
        "Usage",
        "CA2213",
        Justification = "Holds nothing to free while its wait handle is unused, and a caller may still release it."
    )]
    private readonly SemaphoreSlim _changing = new(1, 1);
    private VeadotubeSession? _session;
    private bool _isDisposed;

    /// <summary>Occurs when a connection has ended, whichever side ended it.</summary>
    public event EventHandler? Disconnected;

    /// <summary>Occurs when veadotube sends a message the client has no type for, such as one of a newer version.</summary>
    public event EventHandler<UnknownMessageReceivedEventArgs>? UnknownMessageReceived;

    /// <summary>Gets a value indicating whether veadotube is connected.</summary>
    public bool IsConnected => _session is { Completion.IsCompleted: false };

    internal VeadotubeSession Session
    {
        get
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            return _session is { Completion.IsCompleted: false } session
                ? session
                : throw new VeadotubeException("veadotube is not connected.");
        }
    }

    /// <summary>Connects to veadotube. Does nothing when it is connected already.</summary>
    /// <param name="ct">Cancels the connecting.</param>
    /// <returns>A task that ends when veadotube is connected.</returns>
    /// <exception cref="VeadotubeException">veadotube is not running, or its WebSocket server is off.</exception>
    public async Task ConnectAsync(CancellationToken ct = default)
    {
        await _changing.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (IsConnected)
            {
                return;
            }

            await CloseAsync().ConfigureAwait(false);
            _session = await VeadotubeSession
                .OpenAsync(_options, _logger, OnUnknownMessage, ct)
                .ConfigureAwait(false);
            LogConnected(_logger, _options.Endpoint);
            _ = ReportEndAsync(_session);
        }
        finally
        {
            _ = _changing.Release();
        }
    }

    /// <summary>Closes the connection. <see cref="ConnectAsync"/> opens a new one.</summary>
    /// <param name="ct">Cancels the wait for a connecting that is under way.</param>
    /// <returns>A task that ends when the connection is closed.</returns>
    public async Task DisconnectAsync(CancellationToken ct = default)
    {
        await _changing.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await CloseAsync().ConfigureAwait(false);
        }
        finally
        {
            _ = _changing.Release();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _changing.WaitAsync().ConfigureAwait(false);
        try
        {
            _isDisposed = true;
            await CloseAsync().ConfigureAwait(false);
        }
        finally
        {
            _ = _changing.Release();
        }
    }

    /// <summary>Gets what the connected program is.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The program.</returns>
    public Task<VeadotubeInstance> GetInstanceAsync(CancellationToken ct = default) =>
        Session.GetInstanceAsync(ct);

    /// <summary>Gets the nodes that can be reached. veadotube mini always has two, with the id <see cref="MiniNodeId"/>.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The nodes.</returns>
    public Task<ImmutableArray<VeadotubeNodeInfo>> GetNodesAsync(CancellationToken ct = default) =>
        Session.GetNodesAsync(ct);

    /// <summary>Follows which nodes can be reached.</summary>
    /// <param name="changed">
    /// Gets the nodes whenever veadotube sends them, also as the answer to <see cref="GetNodesAsync"/>. The next message
    /// waits until it returns.
    /// </param>
    /// <param name="ct">Cancels the start.</param>
    /// <returns>Ends the following when it is disposed. The end of the connection ends it too.</returns>
    public Task<IAsyncDisposable> WatchNodesAsync(
        Action<ImmutableArray<VeadotubeNodeInfo>> changed,
        CancellationToken ct = default
    ) => Session.WatchNodesAsync(changed, ct);

    /// <summary>A node with a stack of states, such as the avatar of veadotube mini.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <returns>The node.</returns>
    public StatesNode States(string nodeId = MiniNodeId) => new(this, nodeId);

    /// <summary>A node with a value that is on or off, such as the push-to-talk of veadotube mini.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <returns>The node.</returns>
    public BooleanNode Boolean(string nodeId = MiniNodeId) => new(this, nodeId);

    /// <summary>A node with a number.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <returns>The node.</returns>
    public NumberNode Number(string nodeId) => new(this, nodeId);

    /// <summary>
    /// Sends a node something this client has no method for, such as a command of a newer veadotube. An answer without a
    /// type comes through <see cref="UnknownMessageReceived"/>.
    /// </summary>
    /// <typeparam name="TPayload">The type of the payload.</typeparam>
    /// <param name="nodeType">The kind of node, such as <see cref="VeadotubeNodeTypes.States"/>.</param>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="payload">What to send.</param>
    /// <param name="payloadType">How to write it, from a source-generated JSON context.</param>
    /// <param name="ct">Cancels the sending.</param>
    /// <returns>A task that ends when it is sent.</returns>
    public Task SendAsync<TPayload>(
        string nodeType,
        string nodeId,
        TPayload payload,
        JsonTypeInfo<TPayload> payloadType,
        CancellationToken ct = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeType);
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);
        ArgumentNullException.ThrowIfNull(payloadType);
        return Session.SendAsync(nodeType, nodeId, payload, payloadType, ct);
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Information,
        Message = "Connected to veadotube at {Endpoint}."
    )]
    private static partial void LogConnected(ILogger logger, Uri endpoint);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Error,
        Message = "A handler of the event {EventName} failed."
    )]
    private static partial void LogHandlerFailed(
        ILogger logger,
        string eventName,
        Exception exception
    );

    private async Task CloseAsync()
    {
        if (_session is { } session)
        {
            _session = null;
            await session.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task ReportEndAsync(VeadotubeSession session)
    {
        await session.Completion.ConfigureAwait(false);
        Raise(nameof(Disconnected), () => Disconnected?.Invoke(this, EventArgs.Empty));
    }

    private void OnUnknownMessage(string channel, ReadOnlyMemory<byte> content)
    {
        if (UnknownMessageReceived is { } handlers)
        {
            // The message's memory is used again for the next one.
            UnknownMessageReceivedEventArgs args = new(channel, content.ToArray());
            Raise(nameof(UnknownMessageReceived), () => handlers(this, args));
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031",
        Justification = "The application's handlers can throw anything, which must not end the connection."
    )]
    private void Raise(string eventName, Action raise)
    {
        try
        {
            raise();
        }
        catch (Exception ex)
        {
            LogHandlerFailed(_logger, eventName, ex);
        }
    }
}
