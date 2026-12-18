namespace ArenaRE;

/// <summary>Result of clipping, optionally subdividing, and filling a 3D polygon.</summary>
/// <param name="Culled">Whether the polygon was rejected before clipping or subdivision.</param>
/// <param name="Subdivided">Whether a 4-vertex quad was subdivided into four 8-vertex sub-polygons.</param>
/// <param name="SubCalls">Number of clip-and-project passes executed.</param>
/// <param name="DrawnPolygons">Number of clipped polygons that reached the 2D rasterizer.</param>
/// <param name="DivisionFaulted">Whether a clip or projection division overflowed.</param>
public readonly record struct DeferredPolyResult(
    bool Culled,
    bool Subdivided,
    int SubCalls,
    int DrawnPolygons,
    bool DivisionFaulted);
