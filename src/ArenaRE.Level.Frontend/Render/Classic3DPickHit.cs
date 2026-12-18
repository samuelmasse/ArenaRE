namespace ArenaRE;

/// <summary>Screen-space hit record captured during 3D rendering for viewport click picking.</summary>
/// <param name="Kind">Classification of the picked 3D element.</param>
/// <param name="BagIndex">Ent index into the owning level bag, or -1 if none.</param>
/// <param name="Tile">2D map tile coordinate of the picked face or flat.</param>
/// <param name="FlatIndex">0-based flat index for sprites, or -1 for walls and doors.</param>
/// <param name="WorldPos">3D world position in 128-unit tile coordinates.</param>
/// <param name="Depth">Eye-space depth key recorded during rendering.</param>
/// <param name="ScreenRect">Projected 320x147 screen bounding rectangle.</param>
/// <param name="IsOpaqueOccluder">Whether this face is an opaque wall or closed door occluding sprites behind it.</param>
public readonly record struct Classic3DPickHit(
    Classic3DPickKind Kind,
    int BagIndex,
    Vec2i Tile,
    int FlatIndex,
    Vec3i WorldPos,
    int Depth,
    Box2i ScreenRect,
    bool IsOpaqueOccluder);
