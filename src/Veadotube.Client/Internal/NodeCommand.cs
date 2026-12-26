namespace Veadotube.Client.Internal;

/// <summary>A command without a value.</summary>
/// <param name="Event">The command.</param>
/// <param name="Token">Tells which following a <c>listen</c> starts and an <c>unlisten</c> ends.</param>
internal sealed record NodeCommand(string Event, string? Token = null);
