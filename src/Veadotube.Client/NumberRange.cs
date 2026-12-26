using System.Runtime.InteropServices;

namespace Veadotube.Client;

/// <summary>The lowest and the highest number that a node can have.</summary>
/// <param name="Min">The lowest number.</param>
/// <param name="Max">The highest number.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct NumberRange(double Min, double Max);
