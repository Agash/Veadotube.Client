using System.Collections.Immutable;

namespace Veadotube.Client.Internal;

/// <summary>What a node with states says: its states, the current one or a picture.</summary>
/// <param name="Event">Which of them.</param>
/// <param name="States">The states, for <c>list</c>.</param>
/// <param name="State">The state's id, for <c>peek</c> and <c>thumb</c>.</param>
/// <param name="Hash">The hash of the picture.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
/// <param name="Png">The picture, which JSON has in Base64.</param>
internal sealed record StatePayload(
    string? Event = null,
    ImmutableArray<StateEntry>? States = null,
    string? State = null,
    string? Hash = null,
    int Width = 0,
    int Height = 0,
    ReadOnlyMemory<byte> Png = default
);
