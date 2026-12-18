namespace ArenaRE;

/// <summary>2D rotated 16-bit fixed-point coordinate pair for sky and horizon transforms.</summary>
/// <param name="First">First rotated component.</param>
/// <param name="Second">Second rotated component.</param>
public readonly record struct SkyRotatePair(ushort First, ushort Second);
