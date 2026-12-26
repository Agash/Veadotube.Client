namespace Veadotube.Client;

/// <summary>The kinds of nodes that veadotube lets other programs reach.</summary>
public static class VeadotubeNodeTypes
{
    /// <summary>A node with a value that is on or off.</summary>
    public const string Boolean = "boolean";

    /// <summary>A node with a number.</summary>
    public const string Number = "number";

    /// <summary>A node with a stack of states.</summary>
    public const string States = "stateEvents";
}
