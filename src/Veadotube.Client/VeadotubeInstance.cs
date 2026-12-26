using System.Globalization;

namespace Veadotube.Client;

/// <summary>A running veadotube.</summary>
/// <param name="Id">Its id: the program, the time of its start and its process, such as <c>mini-08dd3cd72f015bb9-000681a2</c>.</param>
/// <param name="Name">Its name, such as <c>veadotube mini</c>.</param>
/// <param name="Version">Its version.</param>
/// <param name="Language">The language it is set to.</param>
/// <param name="Endpoint">
/// The address of its WebSocket server, for <see cref="VeadotubeClientOptions.Endpoint"/>. Null while the server is off in
/// its settings.
/// </param>
public sealed record VeadotubeInstance(
    string Id,
    string Name,
    string Version,
    string Language,
    Uri? Endpoint
)
{
    /// <summary>The <see cref="Program"/> of veadotube mini.</summary>
    public const string Mini = "mini";

    /// <summary>The <see cref="Program"/> of veadotube.</summary>
    public const string Veado = "veado";

    /// <summary>Gets which program it is: <see cref="Mini"/> or <see cref="Veado"/>.</summary>
    public string Program => Segment(0);

    /// <summary>Gets the id of its process, or null when its id has none.</summary>
    public int? ProcessId =>
        int.TryParse(
            Segment(2),
            NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture,
            out int process
        )
            ? process
            : null;

    /// <summary>Gets the time of its start, as sixteen hexadecimal digits.</summary>
    internal string Started => Segment(1);

    private string Segment(int index) => Id.Split('-').ElementAtOrDefault(index) ?? string.Empty;
}
