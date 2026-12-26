namespace Veadotube.Client.Internal;

/// <summary>A command for a node with states.</summary>
/// <param name="Event">The command.</param>
/// <param name="State">The state's id.</param>
internal sealed record StateCommand(string Event, string State);
