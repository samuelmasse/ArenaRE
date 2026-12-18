namespace ArenaRE;

/// <summary>Populated dungeon location record derived from travel coordinates and province metadata.</summary>
/// <param name="Name">Dungeon display name.</param>
/// <param name="TemplateMifName">Truncated 8-digit decimal seed plus .MIF suffix.</param>
/// <param name="DestPos">Province-local destination coordinates.</param>
/// <param name="MapRow">Converted global map row.</param>
/// <param name="Seed">Deterministic 32-bit location seed.</param>
/// <param name="ProvinceIndex">Zero-based province index (0..8).</param>
/// <param name="LocalId">Location ID byte.</param>
/// <param name="Climate">Resolved terrain climate index byte.</param>
public readonly record struct DungeonLocationRecord(
    string Name,
    string TemplateMifName,
    Vec2i DestPos,
    ushort MapRow,
    uint Seed,
    byte ProvinceIndex,
    byte LocalId,
    byte Climate);
