namespace ArenaRE;

/// <summary>Static material tier definition (Iron through Ebony).</summary>
/// <param name="Id">0-based material tier ID (0..7).</param>
/// <param name="Name">Material display name.</param>
/// <param name="AcBonus">Armor rating modifier.</param>
/// <param name="WeaponDmgBonus">Weapon damage and to-hit bonus.</param>
/// <param name="LootThreshold">Cumulative material roll threshold.</param>
/// <param name="PriceMul">Price multiplier.</param>
/// <param name="WearRate">Durability wear rate.</param>
public readonly record struct MaterialDef(
    int Id,
    string Name,
    int AcBonus,
    int WeaponDmgBonus,
    int LootThreshold,
    int PriceMul,
    int WearRate);
