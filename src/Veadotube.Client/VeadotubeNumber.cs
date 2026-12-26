using System.Runtime.InteropServices;

namespace Veadotube.Client;

/// <summary>The number of a node.</summary>
/// <param name="Value">The number.</param>
/// <param name="Range">The lowest and the highest number the node can have, or null when it has no range.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct VeadotubeNumber(double Value, NumberRange? Range = null);
