namespace Veadotube.Client;

/// <summary>Where veadotube listens, and how long to wait for it.</summary>
public sealed class VeadotubeClientOptions
{
    /// <summary>
    /// Gets or sets the address of veadotube's WebSocket server. <see cref="VeadotubeInstances"/> finds the one of a
    /// veadotube on this computer.
    /// </summary>
    public Uri Endpoint { get; set; } = new("ws://127.0.0.1:2424");

    /// <summary>
    /// Gets or sets the name veadotube lists this program under. It refuses a client without a name. A name in
    /// <see cref="Endpoint"/> (<c>?n=</c>) goes first.
    /// </summary>
    public string ClientName { get; set; } = "Veadotube.Client";

    /// <summary>Gets or sets how long a request waits for its answer.</summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Gets or sets the clock the timeouts run on.</summary>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    internal Uri NamedEndpoint
    {
        get
        {
            const string Name = "n=";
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
