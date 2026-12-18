namespace ArenaRE;

/// <summary>Result of picking an affordable spell for a humanoid caster.</summary>
/// <param name="IsEligible">Whether the caster can afford and selected a spell.</param>
/// <param name="SpellId">Selected spell index from the spell catalog.</param>
/// <param name="SpellCost">Level-divided SP cost deducted on cast.</param>
public readonly record struct PickedNpcSpell(bool IsEligible, int SpellId, int SpellCost);
