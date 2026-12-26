namespace Veadotube.Client.Internal;

/// <summary>A message from a node with states.</summary>
/// <param name="Payload">What it says.</param>
internal sealed record StateMessage(StatePayload? Payload = null);
