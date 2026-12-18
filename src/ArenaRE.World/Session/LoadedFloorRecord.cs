namespace ArenaRE;

/// <summary>Snapshot of the most recently loaded level floor for stair arrival continuity across scope transitions.</summary>
/// <param name="AreaKind">Loaded area kind.</param>
/// <param name="MifName">Canonical .MIF template name.</param>
/// <param name="ProvinceIndex">Tamriel province index.</param>
/// <param name="LocationId">Packed location ID.</param>
/// <param name="Seed">Level seed.</param>
/// <param name="FloorIndex">Zero-based loaded floor index.</param>
/// <param name="ExitTile">Player tile coordinate recorded when leaving the floor, if available.</param>
public readonly record struct LoadedFloorRecord(
    ArenaAreaKind AreaKind,
    string MifName,
    int ProvinceIndex,
    int LocationId,
    uint Seed,
    int FloorIndex,
    Vec2i? ExitTile);
