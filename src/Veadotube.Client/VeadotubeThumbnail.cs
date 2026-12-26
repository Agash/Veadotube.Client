namespace Veadotube.Client;

/// <summary>The picture of a state.</summary>
/// <param name="StateId">The state's id.</param>
/// <param name="Hash">Changes when the picture does. Null in veadotube mini 2.0a and older.</param>
/// <param name="Width">Its width in pixels.</param>
/// <param name="Height">Its height in pixels.</param>
/// <param name="Png">The picture, as a PNG file.</param>
public sealed record VeadotubeThumbnail(
    string StateId,
    string? Hash,
    int Width,
    int Height,
    ReadOnlyMemory<byte> Png
);
