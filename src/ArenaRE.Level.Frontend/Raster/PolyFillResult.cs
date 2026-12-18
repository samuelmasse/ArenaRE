namespace ArenaRE;

/// <summary>Result of 2D convex polygon scanline rasterization.</summary>
/// <param name="Succeeded">Whether edge and span divisions completed without overflow.</param>
/// <param name="DrawnScanlines">Total scanlines emitted inside the active clip rectangle.</param>
public readonly record struct PolyFillResult(bool Succeeded, int DrawnScanlines);
