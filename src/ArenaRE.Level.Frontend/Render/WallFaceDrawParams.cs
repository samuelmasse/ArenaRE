namespace ArenaRE;

/// <summary>Complete placement, geometry, and effect parameters for rasterizing one vertical wall face.</summary>
/// <param name="Placement">Tile, texture ID, and corner orientation.</param>
/// <param name="Geometry">Vertical world bounds and texture slicing.</param>
/// <param name="Effects">Door animation, chasm offset, depth write, and dissolve state.</param>
public readonly record struct WallFaceDrawParams(
    WallFacePlacement Placement,
    WallFaceGeometry Geometry,
    WallFaceEffects Effects);
