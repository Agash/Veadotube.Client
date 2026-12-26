using System.Text.Json.Serialization;

namespace Veadotube.Client.Internal;

/// <summary>A message with the number of a node.</summary>
/// <param name="Payload">The number.</param>
internal sealed record NumberMessage(
    [property: JsonConverter(typeof(NumberConverter))] VeadotubeNumber? Payload = null
);
