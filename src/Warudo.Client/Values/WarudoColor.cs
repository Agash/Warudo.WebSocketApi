using System.Runtime.InteropServices;

namespace Warudo.Client.Values;

/// <summary>A color. Its parts go from 0 to 1, and beyond 1 for colors that glow.</summary>
/// <param name="R">Red.</param>
/// <param name="G">Green.</param>
/// <param name="B">Blue.</param>
/// <param name="A">Opacity.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct WarudoColor(float R, float G, float B, float A = 1);
