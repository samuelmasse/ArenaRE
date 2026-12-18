namespace ArenaRE;

/// <summary>Result of rolling weapon or bare-hand melee damage with durability wear.</summary>
/// <param name="Damage">Final damage before skeleton halving and weapon enchantments.</param>
/// <param name="WeaponBroke">Whether the weapon broke during this strike.</param>
/// <param name="BrokenSlot">Inventory slot index that broke, or <c>-1</c> if unbroken.</param>
public readonly record struct CombatWeaponDamageResult(ushort Damage, bool WeaponBroke, int BrokenSlot);
