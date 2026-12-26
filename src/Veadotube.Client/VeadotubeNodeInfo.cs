namespace Veadotube.Client;

/// <summary>A node that veadotube lets other programs reach.</summary>
/// <param name="Type">Its kind, such as <see cref="VeadotubeNodeTypes.States"/>.</param>
/// <param name="Id">Its id, which is unique among the nodes of its kind.</param>
/// <param name="Name">The name veadotube shows for it.</param>
public sealed record VeadotubeNodeInfo(string Type, string Id, string Name);
