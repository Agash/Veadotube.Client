namespace Veadotube.Client;

/// <summary>Configuration for a <see cref="VeadotubeClient"/>.</summary>
public sealed class VeadotubeClientOptions
{
    /// <summary>
    /// WebSocket endpoint. Typically of the form <c>ws://&lt;host&gt;:&lt;port&gt;?n=&lt;client-name&gt;</c>.
    /// Discover the host/port via <see cref="Discovery.VeadotubeInstanceDiscovery"/> or set explicitly.
    /// </summary>
    public Uri Endpoint { get; set; } = new("ws://127.0.0.1:2424");

    /// <summary>The name veadotube shows for this client; it refuses a client without one. A name in <see cref="Endpoint"/> wins.</summary>
    public string ClientName { get; set; } = "Veadotube.Client";

    /// <summary>How long to wait for the response to a single request before timing out.</summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Buffer size for the receive loop (bytes). Increase for very large messages (e.g. thumbnails).</summary>
    public int ReceiveBufferSize { get; set; } = 64 * 1024;

    internal Uri NamedEndpoint
    {
        get
        {
            const string Name = VeadotubeApi.NameQueryParameter + "=";
            string query = Endpoint.Query.TrimStart('?');
            return query.Split('&').Any(static p => p.StartsWith(Name, StringComparison.Ordinal))
                ? Endpoint
                : new UriBuilder(Endpoint)
                {
                    Query =
                        (query.Length > 0 ? query + "&" : string.Empty)
                        + Name
                        + Uri.EscapeDataString(ClientName),
                }.Uri;
        }
    }
}
