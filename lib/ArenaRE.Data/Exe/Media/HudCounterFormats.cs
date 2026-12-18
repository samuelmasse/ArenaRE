namespace ArenaRE;

/// <summary>HUD spell-charge counter format strings unpacked from the Arena executable.</summary>
public readonly record struct HudCounterFormats(
    string CreateWalls,
    string DestroyWalls,
    string CreateFloor,
    string DestroyFloor);
