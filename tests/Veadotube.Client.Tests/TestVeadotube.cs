using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;

namespace Veadotube.Client.Tests;

/// <summary>A veadotube on this computer whose messages the test writes.</summary>
internal sealed class TestVeadotube : IDisposable
{
    private readonly HttpListener _listener = new();
    private WebSocket? _socket;

    private TestVeadotube(int port)
    {
        Endpoint = new Uri($"ws://127.0.0.1:{port}/");
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        _listener.Start();
    }

    public Uri Endpoint { get; }

    public string? ClientName { get; private set; }

    public static TestVeadotube Start()
    {
        using TcpListener free = new(IPAddress.Loopback, 0);
        free.Start();
        int port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        return new TestVeadotube(port);
    }

    public async Task<VeadotubeClient> ConnectAsync(TimeSpan requestTimeout, CancellationToken ct)
    {
        VeadotubeClient client = new(
            new VeadotubeClientOptions { Endpoint = Endpoint, RequestTimeout = requestTimeout }
        );
        Task connecting = client.ConnectAsync(ct);
        HttpListenerContext context = await _listener.GetContextAsync().WaitAsync(ct);
        ClientName = context.Request.QueryString["n"];
        _socket = (await context.AcceptWebSocketAsync(subProtocol: null)).WebSocket;
        await connecting;
        return client;
    }

    public async Task<string> ReceiveAsync(CancellationToken ct)
    {
        byte[] buffer = new byte[4096];
        WebSocketReceiveResult received = await _socket!.ReceiveAsync(buffer, ct);
        return Encoding.UTF8.GetString(buffer, 0, received.Count);
    }

    public Task SendAsync(string json, CancellationToken ct) =>
        _socket!.SendAsync(
            Encoding.UTF8.GetBytes(json),
            WebSocketMessageType.Text,
            endOfMessage: true,
            ct
        );

    public Task CloseAsync(CancellationToken ct) =>
        _socket!.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", ct);

    public void Dispose()
    {
        _socket?.Dispose();
        _listener.Close();
    }
}
