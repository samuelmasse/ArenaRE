namespace ArenaRE;

/// <summary>Tile coordinates, texture ID, corner table bank, and face orientation for a vertical wall face.</summary>
/// <param name="Col">Map tile column X.</param>
/// <param name="Row">Map tile row Y.</param>
/// <param name="TextureId">1-based level texture ID.</param>
/// <param name="TableSide">Side index into the wall corner offset table.</param>
/// <param name="OriginalSide">Cardinal side used for endpoint winding adjustment.</param>
/// <param name="FaceSide">Face orientation for backface culling and lighting, or -1 if double-sided.</param>
/// <param name="CornerBankOffset">Bank offset into the wall corner table (0 normal, 4 edge barrier, 8 diagonal).</param>
public readonly record struct WallFacePlacement(
    int Col,
    int Row,
    int TextureId,
    int TableSide,
    int OriginalSide,
    int FaceSide,
    int CornerBankOffset);
