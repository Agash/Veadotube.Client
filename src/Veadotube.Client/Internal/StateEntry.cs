namespace Veadotube.Client.Internal;

/// <summary>A state in the list of them.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name.</param>
/// <param name="ThumbHash">The hash of its picture.</param>
internal sealed record StateEntry(string Id, string? Name = null, string? ThumbHash = null);
