namespace Veadotube.Client.Internal;

/// <summary>A node in the list of them.</summary>
/// <param name="Type">Its kind.</param>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name.</param>
internal sealed record NodeEntry(string Type, string Id, string? Name = null);
