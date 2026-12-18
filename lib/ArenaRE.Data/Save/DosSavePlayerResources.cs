namespace ArenaRE;

/// <summary>Player gold, inventory records, known spells, active effects, and failed lockpick squares in a DOS save.</summary>
public readonly record struct DosSavePlayerResources(
    ushort BreathOrShield,
    uint Gold,
    ushort BlessingBonus,
    byte[][] RawInventorySlots,
    byte[] KnownSpellIds,
    byte[][] RawActiveEffects,
    ushort[] PickFailedPackedSquares);
