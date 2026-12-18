namespace ArenaRE;

/// <summary>Result of testing weapon material against a Golem or high-tier creature.</summary>
/// <param name="CanHurt">Whether the weapon satisfies the creature's material and enchantment requirements.</param>
/// <param name="Detail">Creature tier, required material tier, or <c>-1</c> when the check does not apply.</param>
public readonly record struct CombatMaterialCheckResult(bool CanHurt, int Detail);
