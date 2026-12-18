namespace ArenaRE;

/// <summary>Player saving-throw tier bytes, encumbrance, and status flags stored inside a DOS game-state block.</summary>
public readonly record struct DosSavePlayerTiers(
    byte TierA1,
    byte TierA2,
    byte TierA3,
    byte TierB,
    byte TierC,
    byte EncumbranceByte,
    ushort StatusFlags,
    ushort TimedSpellFlags);
