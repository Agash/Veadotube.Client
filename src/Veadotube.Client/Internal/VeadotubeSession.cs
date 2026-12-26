using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;

namespace Veadotube.Client.Internal;

/// <summary>One connection to veadotube and what is asked and followed through it.</summary>
internal sealed class VeadotubeSession : IAsyncDisposable
{
    private const string InstanceChannel = "instance";
    private const string NodesChannel = "nodes";

    // Both have one value for the whole program.
    private const string Whole = "";

    private readonly Action<string, ReadOnlyMemory<byte>> _onUnknown;
    private readonly string _token = Guid.NewGuid().ToString("N");
    private readonly Feed<string, VeadotubeInstance> _instance;
    private readonly Feed<string, ImmutableArray<VeadotubeNodeInfo>> _nodes;
    private volatile FrozenSet<(string Type, string Id)>? _known;
    private ChannelConnection? _connection;

    private VeadotubeSession(
        VeadotubeClientOptions options,
        ILogger logger,
        Action<string, ReadOnlyMemory<byte>> onUnknown
    )
    {
        _onUnknown = onUnknown;
        _instance = new(options, logger);
        _nodes = new(options, logger);
        Booleans = new(options, logger);
        Numbers = new(options, logger);
        CurrentStates = new(options, logger);
        StateLists = new(options, logger);
        Thumbnails = new(options, logger);
    }

    /// <summary>Gets a task that ends when the connection has ended and what waited for it has failed.</summary>
    public Task Completion { get; private set; } = Task.CompletedTask;

    /// <summary>Gets the values that are on or off, by node.</summary>
    public Feed<string, bool?> Booleans { get; }

    /// <summary>Gets the numbers, by node.</summary>
    public Feed<string, VeadotubeNumber?> Numbers { get; }

    /// <summary>Gets the ids of the states that show, by node.</summary>
    public Feed<string, string?> CurrentStates { get; }

    /// <summary>Gets the states there are, by node.</summary>
    public Feed<string, ImmutableArray<VeadotubeState>> StateLists { get; }

    /// <summary>Gets the pictures, by node and state.</summary>
    public Feed<(string Node, string State), VeadotubeThumbnail?> Thumbnails { get; }

    private ChannelConnection Connection =>
        _connection ?? throw new VeadotubeException("veadotube is not connected.");

    public static async Task<VeadotubeSession> OpenAsync(
        VeadotubeClientOptions options,
        ILogger logger,
        Action<string, ReadOnlyMemory<byte>> onUnknown,
        CancellationToken ct
    )
    {
        VeadotubeSession session = new(options, logger, onUnknown);
        ChannelConnection connection = await ChannelConnection
            .OpenAsync(options, logger, session.OnMessage, ct)
            .ConfigureAwait(false);
        session._connection = connection;
        session.Completion = session.EndAsync(connection);
        return session;
    }

    public Task<VeadotubeInstance> GetInstanceAsync(CancellationToken ct) =>
        _instance.AskAsync(Whole, () => SendAsync(InstanceChannel, new("info"), ct), ct);

    public Task<ImmutableArray<VeadotubeNodeInfo>> GetNodesAsync(CancellationToken ct) =>
        _nodes.AskAsync(Whole, () => SendAsync(NodesChannel, new("list"), ct), ct);

    public async Task<IAsyncDisposable> WatchNodesAsync(
        Action<ImmutableArray<VeadotubeNodeInfo>> changed,
        CancellationToken ct
    )
    {
        IAsyncDisposable following = await _nodes
            .FollowAsync(
                Whole,
                changed,
                (command, cancel) => SendAsync(NodesChannel, new(command, _token), cancel),
                ct
            )
            .ConfigureAwait(false);
        // Unlike a node, which sends its value to who starts to follow it, the list comes only when it changes.
        _ = await GetNodesAsync(ct).ConfigureAwait(false);
        return following;
    }

    /// <summary>Asks a node for a value.</summary>
    public async Task<TValue> AskAsync<TKey, TValue, TCommand>(
        Feed<TKey, TValue> feed,
        string nodeType,
        string nodeId,
        TKey key,
        TCommand command,
        JsonTypeInfo<TCommand> commandType,
        CancellationToken ct
    )
        where TKey : notnull
    {
        try
        {
            await EnsureNodeAsync(nodeType, nodeId, ct).ConfigureAwait(false);
            return await feed.AskAsync(
                    key,
                    () => WriteAsync(nodeType, nodeId, command, commandType, ct),
                    ct
                )
                .ConfigureAwait(false);
        }
        catch (VeadotubeException ex) when (ex.InnerException is TimeoutException)
        {
            // The node may have been removed since the nodes were listed.
            _known = null;
            throw;
        }
    }

    /// <summary>Asks a node for a value it may not have.</summary>
    public async Task<TValue?> AskOptionalAsync<TValue>(
        Feed<string, TValue?> feed,
        string nodeType,
        string nodeId,
        CancellationToken ct
    )
    {
        await EnsureNodeAsync(nodeType, nodeId, ct).ConfigureAwait(false);
        using var giveUp = CancellationTokenSource.CreateLinkedTokenSource(ct);
        Task<TValue?> value = AskAsync(
            feed,
            nodeType,
            nodeId,
            nodeId,
            new("get"),
            VeadotubeJsonContext.Default.NodeCommand,
            giveUp.Token
        );

        // A node without a value sends nothing, where the documentation promises an empty object. veadotube always tells
        // about itself, and in order: what has not come before that does not come. Asked twice, as some kinds of node
        // answer a message later than the instance does.
        for (int i = 0; i < 2 && !value.IsCompleted; i++)
        {
            _ = await GetInstanceAsync(ct).ConfigureAwait(false);
        }

        if (!value.IsCompleted)
        {
            await giveUp.CancelAsync().ConfigureAwait(false);
        }

        try
        {
            return await value.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Deliberately not logged: the node has no value.
            return default;
        }
    }

    /// <summary>Follows the value of a node.</summary>
    public Task<IAsyncDisposable> WatchAsync<TValue>(
        Feed<string, TValue> feed,
        string nodeType,
        string nodeId,
        Action<TValue> changed,
        CancellationToken ct
    ) =>
        feed.FollowAsync(
            nodeId,
            changed,
            (command, cancel) =>
                SendAsync(
                    nodeType,
                    nodeId,
                    new(command, _token),
                    VeadotubeJsonContext.Default.NodeCommand,
                    cancel
                ),
            ct
        );

    /// <summary>Sends a node a command.</summary>
    public async Task SendAsync<TCommand>(
        string nodeType,
        string nodeId,
        TCommand command,
        JsonTypeInfo<TCommand> commandType,
        CancellationToken ct
    )
    {
        await EnsureNodeAsync(nodeType, nodeId, ct).ConfigureAwait(false);
        await WriteAsync(nodeType, nodeId, command, commandType, ct).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is { } connection)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
        }

        await Completion.ConfigureAwait(false);
    }

    private static byte[] Message(string channel, Action<Utf8JsonWriter> write)
    {
        ArrayBufferWriter<byte> message = new();
        message.Write(channel == NodesChannel ? "nodes:"u8 : "instance:"u8);
        using (Utf8JsonWriter writer = new(message))
        {
            write(writer);
        }

        return message.WrittenSpan.ToArray();
    }

    private static T Read<T>(ReadOnlyMemory<byte> content, JsonTypeInfo<T> type) =>
        JsonSerializer.Deserialize(content.Span, type)
        ?? throw new JsonException("The message is null.");

    private Task SendAsync(string channel, NodeCommand command, CancellationToken ct) =>
        Connection.SendAsync(
            Message(channel, writer =>
                JsonSerializer.Serialize(writer, command, VeadotubeJsonContext.Default.NodeCommand)
            ),
            ct
        );

    private Task WriteAsync<TCommand>(
        string nodeType,
        string nodeId,
        TCommand command,
        JsonTypeInfo<TCommand> commandType,
        CancellationToken ct
    ) => Connection.SendAsync(Message(NodesChannel, writer =>
            {
                writer.WriteStartObject();
                writer.WriteString("event"u8, "payload"u8);
                writer.WriteString("type"u8, nodeType);
                writer.WriteString("id"u8, nodeId);
                writer.WritePropertyName("payload"u8);
                JsonSerializer.Serialize(writer, command, commandType);
                writer.WriteEndObject();
            }), ct);

    // veadotube says nothing to a message for a node it does not have, so the node is looked up first.
    private async Task EnsureNodeAsync(string nodeType, string nodeId, CancellationToken ct)
    {
        if (_known?.Contains((nodeType, nodeId)) is true)
        {
            return;
        }

        ImmutableArray<VeadotubeNodeInfo> nodes = await GetNodesAsync(ct).ConfigureAwait(false);
        ImmutableArray<string> ids =
        [
            .. nodes
                .Where(node => string.Equals(node.Type, nodeType, StringComparison.Ordinal))
                .Select(static node => node.Id),
        ];
        if (!ids.Contains(nodeId, StringComparer.Ordinal))
        {
            throw new VeadotubeNodeNotFoundException(nodeType, nodeId, ids);
        }
    }

    private async Task EndAsync(ChannelConnection connection)
    {
        await connection.Completion.ConfigureAwait(false);
        _instance.End();
        _nodes.End();
        Booleans.End();
        Numbers.End();
        CurrentStates.End();
        StateLists.End();
        Thumbnails.End();
    }

    private void OnMessage(string channel, ReadOnlyMemory<byte> content)
    {
        bool isKnown = channel switch
        {
            InstanceChannel => OnInstanceMessage(content),
            NodesChannel => OnNodesMessage(content),
            _ => false,
        };
        if (!isKnown)
        {
            _onUnknown(channel, content);
        }
    }

    private bool OnInstanceMessage(ReadOnlyMemory<byte> content)
    {
        if (Read(content, VeadotubeJsonContext.Default.ChannelMessage).Event is not "info")
        {
            return false;
        }

        _instance.Take(
            Whole,
            Read(content, VeadotubeJsonContext.Default.InstanceFile).ToInstance()
        );
        return true;
    }

    private bool OnNodesMessage(ReadOnlyMemory<byte> content)
    {
        ChannelMessage message = Read(content, VeadotubeJsonContext.Default.ChannelMessage);
        switch (message)
        {
            case { Event: "list" }:
                ImmutableArray<VeadotubeNodeInfo> nodes =
                [
                    .. (message.Entries ?? []).Select(static entry => new VeadotubeNodeInfo(
                        entry.Type,
                        entry.Id,
                        entry.Name ?? entry.Id
                    )),
                ];
                _known = nodes.Select(static node => (node.Type, node.Id)).ToFrozenSet();
                _nodes.Take(Whole, nodes);
                return true;
            case { Event: "payload", Type: VeadotubeNodeTypes.Boolean, Id: { } id }:
                Booleans.Take(
                    id,
                    Read(content, VeadotubeJsonContext.Default.BooleanMessage).Payload
                );
                return true;
            case { Event: "payload", Type: VeadotubeNodeTypes.Number, Id: { } id }:
                Numbers.Take(id, Read(content, VeadotubeJsonContext.Default.NumberMessage).Payload);
                return true;
            case { Event: "payload", Type: VeadotubeNodeTypes.States, Id: { } id }:
                return OnStates(id, Read(content, VeadotubeJsonContext.Default.StateMessage));
            default:
                return false;
        }
    }

    private bool OnStates(string nodeId, StateMessage message)
    {
        switch (message.Payload)
        {
            case { Event: "peek" } peek:
                CurrentStates.Take(nodeId, string.IsNullOrEmpty(peek.State) ? null : peek.State);
                return true;
            case { Event: "list" } list:
                StateLists.Take(
                    nodeId,
                    [
                        .. (list.States ?? []).Select(static state => new VeadotubeState(
                            state.Id,
                            string.IsNullOrEmpty(state.Name) ? state.Id : state.Name,
                            string.IsNullOrEmpty(state.ThumbHash) ? null : state.ThumbHash
                        )),
                    ]
                );
                return true;
            case { Event: "thumb", State: { } state } thumb:
                Thumbnails.Take(
                    (nodeId, state),
                    thumb.Png.IsEmpty
                        ? null
                        : new(state, thumb.Hash, thumb.Width, thumb.Height, thumb.Png)
                );
                return true;
            default:
                return false;
        }
    }
}
