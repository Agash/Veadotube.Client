using System.Text.Json.Serialization;

namespace Veadotube.Client.Internal;

/// <summary>A message with the value of a node that is on or off.</summary>
/// <param name="Payload">The value.</param>
internal sealed record BooleanMessage(
    [property: JsonConverter(typeof(BooleanConverter))] bool? Payload = null
);
