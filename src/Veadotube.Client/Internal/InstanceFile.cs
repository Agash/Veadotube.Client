namespace Veadotube.Client.Internal;

/// <summary>What a program says about itself, in its file and through its server.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name.</param>
/// <param name="Version">Its version.</param>
/// <param name="Language">Its language.</param>
/// <param name="Server">Host and port of its server, or nothing while that is off.</param>
/// <param name="Time">When the file was written, in seconds of Unix time. The server leaves it out.</param>
internal sealed record InstanceFile(
    string Id,
    string? Name = null,
    string? Version = null,
    string? Language = null,
    string? Server = null,
    long Time = 0
)
{
    public VeadotubeInstance ToInstance() =>
        new(
            Id,
            Name ?? string.Empty,
            Version ?? string.Empty,
            Language ?? string.Empty,
            !string.IsNullOrWhiteSpace(Server)
            && Uri.TryCreate($"ws://{Server.Trim()}", UriKind.Absolute, out Uri? endpoint)
                ? endpoint
                : null
        );
}
