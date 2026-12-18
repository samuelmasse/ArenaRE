namespace ArenaRE;

/// <summary>Single settlement or dungeon entry inside a province record.</summary>
public readonly record struct CityLocationRecord(string Name, Vec2i Position, byte Flags);
