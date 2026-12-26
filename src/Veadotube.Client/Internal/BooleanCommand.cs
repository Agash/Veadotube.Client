namespace Veadotube.Client.Internal;

/// <summary>A command for a node that is on or off.</summary>
/// <param name="Event">The command.</param>
/// <param name="Value">The value.</param>
internal sealed record BooleanCommand(string Event, bool Value);
