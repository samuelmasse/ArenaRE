namespace ArenaRE;

/// <summary>Resolved unarmed fist or gauntlet damage range.</summary>
/// <param name="MinDamage">Inclusive lower damage bound.</param>
/// <param name="MaxDamage">Exclusive upper damage bound for half-open RNG roll.</param>
/// <param name="GauntletSlot">Equipped gauntlet inventory slot index, or <c>-1</c> when bare-handed.</param>
public readonly record struct CombatFistDamageRange(byte MinDamage, byte MaxDamage, int GauntletSlot);
