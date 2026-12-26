using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Veadotube.Client;

/// <summary>veadotube has no node with the id and of the kind that a request is for.</summary>
/// <param name="nodeType">The kind of node asked for.</param>
/// <param name="nodeId">The id asked for.</param>
/// <param name="availableIds">The ids veadotube has of that kind.</param>
[SuppressMessage(
    "Design",
    "CA1032",
    Justification = "Only the client throws it, and always with what it looked for."
)]
public sealed class VeadotubeNodeNotFoundException(
    string nodeType,
    string nodeId,
    ImmutableArray<string> availableIds
)
    : VeadotubeException(
        $"veadotube has no '{nodeType}' node with the id '{nodeId}'. "
            + (
                availableIds.IsEmpty
                    ? "It has none of that kind."
                    : $"It has: {string.Join(", ", availableIds)}."
            )
    )
{
    /// <summary>Gets the kind of node asked for.</summary>
    public string NodeType { get; } = nodeType;

    /// <summary>Gets the id asked for.</summary>
    public string NodeId { get; } = nodeId;

    /// <summary>Gets the ids veadotube has of that kind.</summary>
    public ImmutableArray<string> AvailableIds { get; } = availableIds;
}
