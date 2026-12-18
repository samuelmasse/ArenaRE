namespace ArenaRE;

/// <summary>One cumulative threshold entry in the city-block random fill table.</summary>
public readonly record struct CityBlockFillEntry(ushort Threshold, byte BlockType);
