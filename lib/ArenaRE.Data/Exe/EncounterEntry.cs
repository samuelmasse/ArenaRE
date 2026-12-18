namespace ArenaRE;

/// <summary>One 3-byte encounter group descriptor unpacked from the executable.</summary>
public readonly record struct EncounterEntry(byte Count, byte CreatureType, byte Level);
