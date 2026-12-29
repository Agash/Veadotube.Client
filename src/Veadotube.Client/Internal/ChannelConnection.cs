using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Veadotube.Client.Internal;

/// <summary>One connection to veadotube, from its opening to its end: carries messages of several channels.</summary>
internal sealed partial class ChannelConnection : IAsyncDisposable
{
    private const int ReadSize = 4096;

    private static readonly TimeSpan _closeTimeout = TimeSpan.FromSeconds(2);

    private readonly ClientWebSocket _socket;
    private readonly VeadotubeClientOptions _options;
    private readonly ILogger _logger;
    private readonly Action<string, ReadOnlyMemory<byte>> _onMessage;

    [SuppressMessage(
        "Usage",
        "CA2213",
        Justification = "Holds nothing to free while its wait handle is unused, and a send may still release it."
    )]
    private readonly SemaphoreSlim _sending = new(1, 1);
    private readonly CancellationTokenSource _stop = new();

    private ChannelConnection(
        ClientWebSocket socket,
        VeadotubeClientOptions options,
        ILogger logger,
        Action<string, ReadOnlyMemory<byte>> onMessage
    )
    {
        _socket = socket;
        _options = options;
        _logger = logger;
        _onMessage = onMessage;
        Completion = Task.Run(ReceiveAsync, CancellationToken.None);
    }

    /// <summary>Gets a task that ends when the connection does, whichever side ended it. It never fails.</summary>
    public Task Completion { get; }

    public static async Task<ChannelConnection> OpenAsync(
        VeadotubeClientOptions options,
        ILogger logger,
        Action<string, ReadOnlyMemory<byte>> onMessage,
        CancellationToken ct
    )
    {
        ClientWebSocket socket = new();
        try
        {
            await socket.ConnectAsync(options.NamedEndpoint, ct).ConfigureAwait(false);
            return new(socket, options, logger, onMessage);
        }
        catch (WebSocketException ex)
        {
            socket.Dispose();
            throw new VeadotubeException(
                $"Could not connect to veadotube at {options.Endpoint.AbsoluteUri}. Is its WebSocket server on?",
                ex
            );
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Sends a message, which starts with the name of its channel and a colon.</summary>
    public async Task SendAsync(ReadOnlyMemory<byte> message, CancellationToken ct)
    {
        await _sending.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // Canceling a send that has begun would end the whole connection, so only the wait before it is canceled.
            await _socket
                .SendAsync(message, WebSocketMessageType.Text, endOfMessage: true, _stop.Token)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
            when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            throw Closed(ex);
        }
        finally
        {
            _ = _sending.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await CloseOutputAsync().ConfigureAwait(false);
        await _stop.CancelAsync().ConfigureAwait(false);
        await Completion.ConfigureAwait(false);
        _socket.Dispose();
        _stop.Dispose();
    }

    private static VeadotubeException Closed(Exception cause) =>
        new("The connection to veadotube is closed.", cause);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "The connection to veadotube was lost."
    )]
    private static partial void LogConnectionLost(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "veadotube sent a message that cannot be read. It is ignored."
    )]
    private static partial void LogUnreadable(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Debug,
        Message = "The connection to veadotube ended without a proper close."
    )]
    private static partial void LogCloseFailed(ILogger logger, Exception exception);

    private async Task CloseOutputAsync()
    {
        // Only this side's half of the close: an application that never answers must not hold the caller
        // (RFC 6455 section 7.1.1 lets a client end the connection once it has sent its Close frame).
        if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            using CancellationTokenSource timeout = new(_closeTimeout, _options.TimeProvider);
            try
            {
                await _socket
                    .CloseOutputAsync(
                        WebSocketCloseStatus.NormalClosure,
                        statusDescription: null,
                        timeout.Token
                    )
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
            {
                LogCloseFailed(_logger, ex);
            }
        }
    }

    private async Task ReceiveAsync()
    {
        // One buffer for all messages. A stream per message (WebSocketStream) would be no faster: the kind of a message
        // is read before its content, so all of it has to be in memory.
        ArrayBufferWriter<byte> message = new();
        try
        {
            while (
                await _socket
                    .ReceiveAsync(message.GetMemory(ReadSize), _stop.Token)
                    .ConfigureAwait(false)
                    is { MessageType: not WebSocketMessageType.Close } part
            )
            {
                message.Advance(part.Count);
                if (part.EndOfMessage)
                {
                    Dispatch(message.WrittenMemory);
                    message.ResetWrittenCount();
                }
            }

            await CloseOutputAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Deliberately not logged: the client was closed.
        }
        catch (WebSocketException ex)
        {
            LogConnectionLost(_logger, ex);
        }
    }

    // A message is the channel, a colon and the content. It can end with zeros.
    private void Dispatch(ReadOnlyMemory<byte> message)
    {
        int colon = message.Span.IndexOf((byte)':');
        if (colon <= 0)
        {
            return;
        }

        string channel = Encoding.UTF8.GetString(message.Span[..colon]).Trim();
        ReadOnlyMemory<byte> content = message[(colon + 1)..];
        int end = content.Span.IndexOf((byte)0);
        try
        {
            _onMessage(channel, end < 0 ? content : content[..end]);
        }
        catch (JsonException ex)
        {
            LogUnreadable(_logger, ex);
        }
    }
}
