namespace Veadotube.Client;

/// <summary>A state of the avatar.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name. The same as the id since veadotube mini 2.1.</param>
/// <param name="ThumbnailHash">
/// Changes when its picture does. Null when it has no picture, and in veadotube mini 2.0a and older.
/// </param>
public sealed record VeadotubeState(string Id, string Name, string? ThumbnailHash = null);
