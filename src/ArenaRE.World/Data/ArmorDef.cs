namespace ArenaRE;

/// <summary>Static armor or shield piece definition.</summary>
/// <param name="Id">0-based armor or shield piece ID (0..6 armor, 7..10 shields).</param>
/// <param name="Name">Armor piece display name.</param>
/// <param name="BaseAc">Base armor rating.</param>
/// <param name="Prices">Base gold prices for leather, chain, and plate tiers.</param>
/// <param name="Weights">Weight in kilograms for leather, chain, and plate tiers.</param>
public readonly record struct ArmorDef(
    int Id,
    string Name,
    int BaseAc,
    ArmorMaterialValues Prices,
    ArmorMaterialValues Weights);
