using System.Text.Json.Serialization;

namespace Veadotube.Client.Internal;

/// <summary>A command for a node with a number.</summary>
/// <param name="Event">The command.</param>
/// <param name="Value">The number.</param>
internal sealed record NumberCommand(
    string Event,
    [property: JsonConverter(typeof(NumberConverter))] VeadotubeNumber? Value
);
