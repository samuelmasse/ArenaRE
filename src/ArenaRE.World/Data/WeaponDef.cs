namespace ArenaRE;

/// <summary>Static weapon definition.</summary>
/// <param name="Id">0-based weapon type ID (0..17).</param>
/// <param name="Name">Weapon display name.</param>
/// <param name="Hands">Number of hands required (1 or 2).</param>
/// <param name="WeightHalfKg">Weight in half-kilogram units.</param>
/// <param name="BasePrice">Base gold price.</param>
/// <param name="MinLevel">Minimum shop or loot level.</param>
/// <param name="Damage">Base minimum and maximum damage range.</param>
/// <param name="IsMissile">Whether the weapon fires ranged arrows.</param>
public readonly record struct WeaponDef(
    int Id,
    string Name,
    int Hands,
    int WeightHalfKg,
    int BasePrice,
    int MinLevel,
    DamageRange Damage,
    bool IsMissile);
