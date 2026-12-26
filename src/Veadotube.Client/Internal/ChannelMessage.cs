using System.Collections.Immutable;

namespace Veadotube.Client.Internal;

/// <summary>What every message of the two channels starts with.</summary>
/// <param name="Event">What it is.</param>
/// <param name="Type">The kind of node it comes from.</param>
/// <param name="Id">The id of the node, or of the program.</param>
/// <param name="Entries">The nodes, in a list of them.</param>
internal sealed record ChannelMessage(
    string? Event = null,
    string? Type = null,
    string? Id = null,
    ImmutableArray<NodeEntry>? Entries = null
);
