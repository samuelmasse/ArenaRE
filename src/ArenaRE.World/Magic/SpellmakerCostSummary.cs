namespace ArenaRE;

/// <summary>Calculated Spellmaker SP casting cost and gold creation price.</summary>
/// <param name="BaseSpellCost">Stored 16-bit <see cref="SpellDefinition.Cost"/> word.</param>
/// <param name="CastingSpCost">Casting SP cost at the player's current level.</param>
/// <param name="GoldCreationPrice">Gold cost to inscribe the spell.</param>
/// <param name="RawEffectsTotal">Combined class-weighted sum of the 3 effect slots before target scaling.</param>
/// <param name="TargetMultiplier">Target range multiplier.</param>
/// <param name="SlotCosts">Raw per-slot effect costs for slots 0..2.</param>
public readonly record struct SpellmakerCostSummary(
    ushort BaseSpellCost,
    ushort CastingSpCost,
    uint GoldCreationPrice,
    ushort RawEffectsTotal,
    ushort TargetMultiplier,
    ushort[] SlotCosts);
