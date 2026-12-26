using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Veadotube.Client.Tests;

/// <summary>
/// veadotube's server on this machine, answering as its documentation shows. A test sets an answer for a message, which is
/// sent back word for word.
/// </summary>
internal sealed class FakeVeadotube : IAsyncDisposable
{
    public const string ListNodes = """nodes:{"event":"list"}""";

    private readonly WebApplication _app;
    private readonly Dictionary<string, string?> _answers = new(StringComparer.Ordinal)
    {
        [ListNodes] = """
            nodes: {"event":"list","entries":[
              {"type":"boolean","id":"mini","name":"push-to-talk"},
              {"type":"stateEvents","id":"mini","name":"avatar state"},
              {"type":"number","id":"score","name":"Score"}]}
            """,
        ["""instance:{"event":"info"}"""] = """
            instance: {"event":"info","name":"fake","id":"mini-1-1","version":"2.2","language":"en","server":"127.0.0.1:1"}
            """,
    };
    private readonly Channel<string> _messages = Channel.CreateUnbounded<string>();
    private readonly Channel<WebSocket> _sockets = Channel.CreateUnbounded<WebSocket>();
    private readonly CancellationTokenSource _stop = new();

    private FakeVeadotube()
    {
        WebApplicationBuilder builder = WebApplication.CreateEmptyBuilder(new());
        _ = builder.WebHost.UseKestrelCore().UseUrls("http://127.0.0.1:0");
        _app = builder.Build();
        _ = _app.UseWebSockets();
        _app.Run(ServeAsync);
    }

    public Uri Endpoint =>
        new(_app.Urls.Single().Replace("http:", "ws:", StringComparison.Ordinal));

    public string? ClientName { get; private set; }

    /// <summary>Gets or sets the answer to a command: whether it worked, and the text.</summary>
    public (bool Works, string Text) CommandAnswer { get; set; } = (true, string.Empty);

    /// <summary>Gets or sets a value indicating whether the result header is the wrong way round.</summary>
    public bool SwapsResults { get; set; }

    /// <summary>Gets the query of the last HTTP request.</summary>
    public string? Command { get; private set; }

    private WebSocket Socket
    {
        get => field ?? throw new InvalidOperationException("Not connected.");
        set;
    }

    public static async Task<FakeVeadotube> StartAsync(CancellationToken ct)
    {
        FakeVeadotube app = new();
        await app._app.StartAsync(ct);
        return app;
    }

    /// <summary>A node's message as veadotube sends it.</summary>
    public static string Payload(string type, string id, string payload) =>
        $$"""nodes: {"event":"payload","type":"{{type}}","id":"{{id}}","name":"a name","payload":{{payload}}}""";

    /// <summary>A node's message as the client sends it.</summary>
    public static string Sent(string type, string id, string payload) =>
        $$"""nodes:{"event":"payload","type":"{{type}}","id":"{{id}}","payload":{{payload}}}""";

    /// <summary>Sets the answer to a message; null for none.</summary>
    public FakeVeadotube Answers(string message, string? answer)
    {
        _answers[message] = answer;
        return this;
    }

    public async Task<VeadotubeClient> ConnectAsync(CancellationToken ct, TimeSpan? timeout = null)
    {
        VeadotubeClient client = new(
            new() { Endpoint = Endpoint, RequestTimeout = timeout ?? TimeSpan.FromSeconds(20) }
        );
        await client.ConnectAsync(ct);
        Socket = await _sockets.Reader.ReadAsync(ct);
        return client;
    }

    /// <summary>The next message of the client that does not list the nodes.</summary>
    public async Task<string> ReceiveAsync(CancellationToken ct)
    {
        string message;
        do
        {
            message = await _messages.Reader.ReadAsync(ct);
        } while (message == ListNodes);

        return message;
    }

    public Task SendAsync(string message, CancellationToken ct) =>
        Socket.SendAsync(
            Encoding.UTF8.GetBytes(message),
            WebSocketMessageType.Text,
            endOfMessage: true,
            ct
        );

    public Task CloseAsync(CancellationToken ct) =>
        Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", ct);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _app.DisposeAsync();
        _stop.Dispose();
    }

    private async Task ServeAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            Command = context.Request.QueryString.Value;
            (bool works, string text) = Command is "?cmd0=instance" ? (true, "{}") : CommandAnswer;
            context.Response.Headers["Veadotube-Command"] =
                works == SwapsResults ? "Error" : "Success";
            await context.Response.WriteAsync(text, _stop.Token);
            return;
        }

        ClientName = context.Request.Query["n"];
        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
        await _sockets.Writer.WriteAsync(socket, _stop.Token);
        try
        {
            await AnswerAsync(socket);
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException)
        {
            // The test ended the connection or is over.
        }
    }

    private async Task AnswerAsync(WebSocket socket)
    {
        byte[] buffer = new byte[4096];
        while (
            await socket.ReceiveAsync(buffer.AsMemory(), _stop.Token)
                is { MessageType: WebSocketMessageType.Text } received
        )
        {
            string message = Encoding.UTF8.GetString(buffer, 0, received.Count);
            if (_answers.GetValueOrDefault(message) is { } answer)
            {
                await socket.SendAsync(
                    Encoding.UTF8.GetBytes(answer),
                    WebSocketMessageType.Text,
                    endOfMessage: true,
                    _stop.Token
                );
            }

            await _messages.Writer.WriteAsync(message, _stop.Token);
        }
    }
}
