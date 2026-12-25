namespace Veadotube.Client.Errors;

/// <summary>Raised when veadotube has no node with the id and type a request is for.</summary>
/// <param name="nodeType">The type of node asked for.</param>
/// <param name="nodeId">The id asked for.</param>
/// <param name="availableIds">The ids veadotube has for that type.</param>
public sealed class VeadotubeNodeNotFoundException(
    string nodeType,
    string nodeId,
    IReadOnlyList<string> availableIds
)
    : VeadotubeException(
        $"veadotube has no '{nodeType}' node with the id '{nodeId}'. "
            + (
                availableIds.Count == 0
                    ? "It has none of that type."
                    : $"It has: {string.Join(", ", availableIds)}."
            )
    )
{
    /// <summary>The type of node asked for.</summary>
    public string NodeType { get; } = nodeType;

    /// <summary>The id asked for.</summary>
    public string NodeId { get; } = nodeId;

    /// <summary>The ids veadotube has for that type.</summary>
    public IReadOnlyList<string> AvailableIds { get; } = availableIds;
}
