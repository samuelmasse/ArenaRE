namespace ArenaRE;

/// <summary>Snapshot of an outdoor actor retained in the spatial column list across a building entry transition.</summary>
public readonly record struct StaleColumnListActor(
    int Slot,
    Vec3i Position,
    int EncodedView,
    int AnimFrame,
    int CreatureTypeId,
    ushort ColorMask);
